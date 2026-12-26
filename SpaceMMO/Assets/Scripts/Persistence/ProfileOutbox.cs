using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace SpaceMMO
{
    // One writer per pilot. The filename orders operations, the body includes the
    // idempotency key understood by /internal/save. Never regenerate it on retry.
    internal sealed class ProfileOutbox
    {
        private sealed class Writer
        {
            public Task Job = Task.CompletedTask;
            public long MinimumRevision;
            public bool Conflict;
            public DateTime RetryAfter;
            public int Failures;
        }

        private readonly Dictionary<Guid, Writer> writers = new();
        private readonly string root;
        private readonly Func<string, Task<bool>> send;
        private readonly Action<string> report;
        private readonly object gate = new();

        public ProfileOutbox(string folder, Func<string, Task<bool>> send, Action<string> report)
        {
            root = folder;
            this.send = send;
            this.report = report;
            Directory.CreateDirectory(root);
            foreach (string dir in Directory.GetDirectories(root))
                if (Guid.TryParseExact(Path.GetFileName(dir), "N", out var id))
                {
                    // A crash before atomic rename may leave an incomplete, uncommitted file.
                    foreach (string temp in Directory.GetFiles(dir, "*.json.tmp"))
                    {
                        string archive = Path.Combine(root, "incomplete-" + id.ToString("N") + "-" + Guid.NewGuid().ToString("N"));
                        File.Move(temp, archive);
                        report("Uncommitted profile file preserved at " + archive);
                    }
                    lock (gate) Start(id, writers[id] = new Writer());
                }
        }

        private string Folder(Guid id) => Path.Combine(root, id.ToString("N"));

        public bool ShouldDisconnect(Guid id)
        {
            lock (gate) return writers.TryGetValue(id, out var w) && (w.Conflict || w.Failures >= 3);
        }

        public bool Conflicted(Guid id)
        {
            lock (gate) return writers.TryGetValue(id, out var w) && w.Conflict;
        }

        // Called only after checking that no active ship still owns this profile.
        public bool CanJoin(Guid id, long revision)
        {
            lock (gate)
            {
                if (!writers.TryGetValue(id, out var w)) return true;
                if (!w.Job.IsCompleted || revision < w.MinimumRevision) return false;
                if (w.RetryAfter != default)
                {
                    if (DateTime.UtcNow >= w.RetryAfter) Start(id, w);
                    return false;
                }
                writers.Remove(id);
                return true;
            }
        }

        public void Enqueue(Guid id, long revision, string body)
        {
            lock (gate)
            {
                if (!writers.TryGetValue(id, out var w)) writers.Add(id, w = new Writer());
                if (w.Conflict) throw new IOException("Profile revision conflict");
                string folder = Folder(id);
                Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, revision.ToString("D20", System.Globalization.CultureInfo.InvariantCulture) + ".json");
                using (var stream = new FileStream(file + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(body);
                    writer.Flush();
                    stream.Flush(true);
                }
                File.Move(file + ".tmp", file);
                if (w.Job.IsCompleted && w.RetryAfter == default) Start(id, w);
            }
        }

        public void RetryDue()
        {
            lock (gate)
                foreach (var pair in writers)
                    if (pair.Value.Failures < 3 && pair.Value.RetryAfter != default && DateTime.UtcNow >= pair.Value.RetryAfter && pair.Value.Job.IsCompleted)
                        Start(pair.Key, pair.Value);
        }

        private void Start(Guid id, Writer w)
        {
            w.RetryAfter = default;
            w.Job = Task.Run(() => Process(id, w));
        }

        private async Task Process(Guid id, Writer w)
        {
            string folder = Folder(id);
            try
            {
                while (true)
                {
                    string[] files;
                    lock (gate)
                    {
                        files = Directory.GetFiles(folder, "*.json");
                        if (files.Length == 0)
                        {
                            Directory.Delete(folder);
                            w.Job = Task.CompletedTask;
                            return;
                        }
                    }
                    Array.Sort(files, StringComparer.Ordinal);
                    foreach (string path in files)
                    {
                        long revision = long.Parse(Path.GetFileNameWithoutExtension(path), System.Globalization.CultureInfo.InvariantCulture);
                        string body = File.ReadAllText(path);
                        bool accepted;
                        for (int attempt = 1; ; attempt++)
                        {
                            try { accepted = await send(body).ConfigureAwait(false); break; }
                            catch (Exception) when (attempt < 3)
                            {
                                await Task.Delay(1000 * attempt).ConfigureAwait(false);
                            }
                        }
                        lock (gate)
                        {
                            if (!accepted)
                            {
                                // Do not apply later snapshots on top of a divergent database profile.
                                string archive = Path.Combine(root, "conflict-" + id.ToString("N") + "-" + Guid.NewGuid().ToString("N"));
                                Directory.Move(folder, archive);
                                w.Conflict = true;
                                report("Profile conflict. Database preserved. Review " + archive);
                                return;
                            }
                            w.Failures = 0;
                            w.MinimumRevision = revision + 1;
                            File.Delete(path);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                bool paused;
                lock (gate)
                {
                    w.RetryAfter = DateTime.UtcNow.AddSeconds(30);
                    paused = ++w.Failures >= 3;
                }
                report("Profile save pending on disk. " + (paused ? "Retry on login/restart. " : "Retry in 30 seconds. ") + e.Message);
            }
        }

        public void Drain()
        {
            Task all;
            lock (gate) all = Task.WhenAll(new List<Writer>(writers.Values).ConvertAll(w => w.Job));
            bool complete = all.Wait(10000);
            lock (gate)
                if (!complete || new List<Writer>(writers.Values).Exists(w => w.RetryAfter != default))
                    report("Pending profile operations will resume on restart.");
        }
    }
}
