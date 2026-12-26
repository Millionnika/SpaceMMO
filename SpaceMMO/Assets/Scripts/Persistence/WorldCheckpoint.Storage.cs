using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed partial class SectorRegistry
    {
        private const string ChecksumField = ",\"checksum\":\"";

        private static string Checksum(string json)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(json)));
        }

        private static void WriteWorld(string path, World data)
        {
            string json = JsonUtility.ToJson(data);
            string encoded = json.Substring(0, json.Length - 1) + ChecksumField + Checksum(json) + "\"}";
            string tmp = path + ".tmp";
            WriteDurable(tmp, Encoding.UTF8.GetBytes(encoded));
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
            else File.Move(tmp, path);
        }

        private static void WriteDurable(string path, byte[] bytes)
        {
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }

        private static World ReadCandidate(string path, out bool exists)
        {
            exists = true;
            string json;
            try { json = File.ReadAllText(path).Trim(); }
            catch (FileNotFoundException) { exists = false; return null; }

            try
            {
                if (!json.EndsWith("}", StringComparison.Ordinal)) throw new InvalidDataException("Incomplete JSON");
                int index = json.LastIndexOf(ChecksumField, StringComparison.Ordinal);
                if (index >= 0)
                {
                    string body = json.Substring(0, index) + "}";
                    if (json.Substring(index) != ChecksumField + Checksum(body) + "\"}")
                        throw new InvalidDataException("Checksum mismatch");
                    json = body;
                }
                var data = JsonUtility.FromJson<World>(json);
                if (data == null || data.version != 1 || data.sectors == null || data.sectors.Length == 0 ||
                    data.revision < 0 || (index < 0 && data.revision != 0))
                    throw new InvalidDataException("Invalid world header");

                var ids = new HashSet<string>();
                foreach (var state in data.sectors)
                    if (state == null || string.IsNullOrEmpty(state.sector) || !ids.Add(state.sector) ||
                        state.slots == null || state.groups == null || !double.IsFinite(state.clock) || state.clock < 0)
                        throw new InvalidDataException("Invalid sector record");
                return data;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidDataException)
            {
                Debug.LogWarning($"SpaceMMO: invalid world file {path}: {e.Message}");
                return null;
            }
        }

        private static World RecoverWorld(string path)
        {
            var main = ReadCandidate(path, out bool hasMain);
            var temp = ReadCandidate(path + ".tmp", out bool hasTemp);
            if (main != null && (temp == null || temp.revision <= main.revision)) return main;

            var backup = main == null ? ReadCandidate(path + ".bak", out _) : null;
            bool useTemp = temp != null && temp.revision > ((main ?? backup)?.revision ?? 0);
            var chosen = useTemp ? temp : backup;
            if (chosen == null)
            {
                if (!hasMain && !hasTemp && !File.Exists(path + ".bak")) return null;
                throw new InvalidDataException($"No intact world snapshot for {path}. Files kept for recovery.");
            }

            string source = path + (useTemp ? ".tmp" : ".bak");
            string staging = path + ".recover";
            WriteDurable(staging, File.ReadAllBytes(source));
            string archive = path + ".bak";
            if (hasMain && main == null)
            {
                archive = path + ".corrupt";
                if (File.Exists(archive)) archive += "." + Guid.NewGuid().ToString("N");
            }
            if (hasMain) File.Replace(staging, path, archive);
            else File.Move(staging, path);
            if (useTemp) File.Delete(source);
            Debug.LogWarning($"SpaceMMO: recovered world from {source}, revision {chosen.revision}." +
                (hasMain && main == null ? $" Damaged file saved as {archive}" : ""));
            return chosen;
        }
    }
}
