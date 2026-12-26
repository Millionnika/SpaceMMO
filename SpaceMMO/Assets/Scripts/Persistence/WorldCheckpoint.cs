using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed partial class SectorPatrols
    {
        [Serializable] internal sealed class Checkpoint
        {
            public string sector;
            public double clock;
            public Slot[] slots;
            public Group[] groups;
        }

        [Serializable] internal struct Slot
        {
            public string type;
            public Vector2 position;
            public float heading, altitude, respawn, arrival, delay, recharge;
            public int armor, shield;
        }

        [Serializable] internal struct Group
        {
            public Vector2 center, destination;
            public int count, waypoint, direction, live, routeLength;
            public float next, until;
            public bool waiting, periodic;
        }

        internal sealed partial class Wave
        {
            internal Group Save() => new Group
            {
                center = Config.center, count = Config.Count, routeLength = Config.route.Count,
                periodic = Config.periodic, next = next, until = until, live = live,
                waypoint = waypoint, direction = direction, waiting = waiting, destination = destination
            };

            internal bool Matches(Group g) => g.center == Config.center && g.count == Config.Count &&
                g.routeLength == Config.route.Count && g.periodic == Config.periodic &&
                g.live >= 0 && g.live <= g.count && g.waypoint >= -1 && g.waypoint < Mathf.Max(1, g.routeLength);

            internal void Load(Group g)
            {
                next = g.next;
                until = g.until;
                live = g.live;
                waypoint = g.waypoint;
                direction = g.direction;
                waiting = g.waiting;
                destination = g.destination;
                attacker = 0;
            }
        }

        internal Checkpoint Save(string name)
        {
            var data = new Checkpoint { sector = name, clock = elapsed, slots = new Slot[mobs.Length], groups = new Group[waves.Count] };
            for (int i = 0; i < waves.Count; i++) data.groups[i] = waves[i].Save();
            for (int i = 0; i < mobs.Length; i++)
            {
                var m = mobs[i];
                var hp = m.Defense.Capture();
                data.slots[i] = new Slot
                {
                    type = m.Definition ? m.Definition.id : "", position = m.Orbit.Position,
                    heading = m.Orbit.Heading, altitude = m.Orbit.Altitude,
                    shield = hp.shield, armor = hp.armor, delay = hp.wait, recharge = hp.progress,
                    respawn = float.IsFinite(m.RespawnAt) ? m.RespawnAt : -1f, arrival = m.ArrivalAt
                };
            }
            return data;
        }

        internal bool Load(Checkpoint data)
        {
            if (data.slots?.Length != mobs.Length || data.groups?.Length != waves.Count ||
                !double.IsFinite(data.clock) || data.clock < 0) return false;
            for (int i = 0; i < waves.Count; i++)
                if (!waves[i].Matches(data.groups[i])) return false;
            for (int i = 0; i < mobs.Length; i++)
            {
                var m = mobs[i];
                if (data.slots[i].type != (m.Definition ? m.Definition.id : "")) return false;
            }
            elapsed = data.clock;
            living.Clear();
            for (int i = 0; i < waves.Count; i++) waves[i].Load(data.groups[i]);
            for (int i = 0; i < mobs.Length; i++)
            {
                var m = mobs[i];
                var slot = data.slots[i];
                m.Orbit.Resume(slot.position, slot.heading, slot.altitude);
                if (slot.armor > 0)
                {
                    m.Respawn(ids.Allocate());
                    living.Add(m.Id, m);
                }
                m.Defense.Resume((slot.shield, slot.armor, slot.delay, slot.recharge));
                m.RespawnAt = slot.respawn < 0 ? float.PositiveInfinity : slot.respawn;
                m.ArrivalAt = slot.arrival;
            }
            return true;
        }
    }

    internal sealed partial class SectorRegistry
    {
        [Serializable] private sealed class World
        {
            public int version = 1;
            public long revision;
            public SectorPatrols.Checkpoint[] sectors;
        }

        private string file;
        private float nextCheckpoint;
        private Task pendingWrite;
        private long revision;
        private bool timedOut;
        private string pendingDescription;
        private const int ShutdownSeconds = 15;
        private const float CheckpointInterval = 10f;

        internal void OpenWorld(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var data = RecoverWorld(path);
            if (data != null)
            {
                revision = data.revision;
                foreach (var state in data.sectors)
                {
                    var layout = FindSaved(state.sector);
                    if (!layout || !worlds.TryGetValue(layout, out var instance)) continue;
                    if (!instance.Patrols.Load(state))
                    {
                        Debug.LogWarning($"SpaceMMO: spawn layout changed, restarting {state.sector}");
                        continue;
                    }
                    instance.Patrols.Capture(0);
                    Debug.Log($"SpaceMMO: restored {state.sector} t={instance.Patrols.Time:F2}");
                }
            }
            file = path;
            nextCheckpoint = Time.unscaledTime + CheckpointInterval;
        }

        internal void SaveWorld(bool force)
        {
            if (file == null || timedOut) return;
            if (!force && (pendingWrite != null && !pendingWrite.IsCompleted)) return;
            if (!force && pendingWrite == null && Time.unscaledTime < nextCheckpoint) return;

            // Both the in-flight and final snapshots share one shutdown budget.
            var budget = force ? System.Diagnostics.Stopwatch.StartNew() : null;
            if (!FinishWrite(budget, force)) return;
            if (!force && Time.unscaledTime < nextCheckpoint) return;
            nextCheckpoint = Time.unscaledTime + CheckpointInterval;
            var data = new World { revision = ++revision, sectors = new SectorPatrols.Checkpoint[worlds.Count] };
            int i = 0;
            foreach (var pair in worlds) data.sectors[i++] = pair.Value.Patrols.Save(pair.Key.PersistentId);

            pendingDescription = $"{(force ? "final" : "automatic")} revision {revision}, " +
                string.Join(", ", Array.ConvertAll(data.sectors, x => $"{x.sector} t={x.clock:F2}"));
            pendingWrite = QueueWrite(file, data);
            if (force) FinishWrite(budget);
        }

        private bool FinishWrite(System.Diagnostics.Stopwatch budget = null, bool finalQueuedNext = false)
        {
            if (pendingWrite == null) return true;
            try
            {
                int remaining = Math.Max(0, ShutdownSeconds * 1000 - (int)(budget?.ElapsedMilliseconds ?? 0));
                if (!pendingWrite.IsCompleted && !pendingWrite.Wait(remaining))
                {
                    timedOut = true;
                    Debug.LogError($"SpaceMMO: world save timeout after {ShutdownSeconds}s: {file}, " +
                        $"{pendingDescription} not confirmed. " +
                        (finalQueuedNext ? "Final snapshot not started." : "Check .tmp on restart."));
                    return false;
                }
                pendingWrite.GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                Debug.LogError($"SpaceMMO: world save failed {file}, {pendingDescription}: {e.GetBaseException().Message}");
            }
            finally { pendingWrite = null; }
            return true;
        }

        private static Task QueueWrite(string path, World data) =>
            Task.Run(() => WriteWorld(path, data));
    }
}
