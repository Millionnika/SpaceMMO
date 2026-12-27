using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpaceMMO
{
    // One wallet per pilot, one hold and loadout per hull. Only stable catalog IDs go to disk.
    [Serializable]
    internal sealed class PilotProfile
    {
        [Serializable]
        internal sealed class Hold
        {
            public string hull;
            public string sectorName;
            public float x, z, heading;
            public string[] items = new string[CargoConfig.MaxSlots];
            public int[] counts = new int[CargoConfig.MaxSlots];
            public string[] guns;
            public byte speed, shield;
            public bool engine, booster;
        }

        public int version = 1;
        public string lastHull;
        public int credits, experience, gold;
        public List<Hold> ships = new();
        [NonSerialized] public Guid Key;
        private string path;
        private bool database;
        private long revision;

        internal static PilotProfile FromServer(PilotService.Record record, Goods goods)
        {
            var data = string.IsNullOrEmpty(record.profile)
                ? new PilotProfile { credits = goods.Config.initialCredits, ships = new() { new Hold { hull = goods.Hulls[0].id } } }
                : JsonUtility.FromJson<PilotProfile>(record.profile);
            if (data == null || data.version != 1 || data.ships == null || data.ships.Count == 0)
                throw new InvalidDataException("Invalid server profile");
            data.Key = Guid.Parse(record.id);
            data.database = true;
            data.revision = record.revision;
            return data;
        }
        private Hold active;
        private float nextLocationSave;

        private static string PathFor(Guid key) =>
            Path.Combine(Application.persistentDataPath, "Profiles", key.ToString("N") + ".json");

        public static bool HasSavedFile(Guid key) => File.Exists(PathFor(key));

        public static Guid LocalKey()
        {
            string[] args = Environment.GetCommandLineArgs();
#if DEVELOPMENT_BUILD
            if (Application.isBatchMode && Array.IndexOf(args,"-spaceRouteTest") >= 0) return Guid.NewGuid();
#endif
            int index = Array.IndexOf(args, "-spaceProfile");
            if (index >= 0 && index + 1 < args.Length && Guid.TryParse(args[index+1], out var test)) return test;
            if (Application.isBatchMode && Array.IndexOf(args, "-spaceProbe") >= 0) return Guid.NewGuid();
            const string name = "SpaceMMO.Profile";
            if (Guid.TryParse(PlayerPrefs.GetString(name), out var key)) return key;
            key = Guid.NewGuid();
            PlayerPrefs.SetString(name, key.ToString("N"));
            PlayerPrefs.Save();
            return key;
        }

        public static PilotProfile Load(Guid key, Goods goods, bool server = false)
        {
            var folder = Path.Combine(Application.persistentDataPath, "Profiles");
            if (server) folder = Path.Combine(folder,"Server");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, key.ToString("N") + ".json");
            // Import the previous shared profile once. A local client must never overwrite server progress.
            string input = server && !File.Exists(file) ? PathFor(key) : file;
            var data = File.Exists(input) ? JsonUtility.FromJson<PilotProfile>(File.ReadAllText(input)) :
                new PilotProfile { credits = goods.Config.initialCredits,
                    ships = new List<Hold> { new Hold { hull = goods.Hulls[0].id } } };
            if (data == null || data.version != 1 || data.ships == null || data.ships.Count == 0)
                throw new InvalidDataException("Invalid SpaceMMO profile");
            data.Key = key;
            data.path = file;
            return data;
        }

        public bool Owns(HullDefinition hull) => ships.Exists(x => x.hull == hull.id);

        public Hold Restore(FlightAuthority actor)
        {
            var cargo = actor.Cargo;
            var goods = cargo.Goods;
            cargo.Initialize(goods, actor.HullIndex, actor.Combat.SlotCount);
            cargo.Credits = credits;
            cargo.Experience = experience;
            cargo.Gold = gold;
            cargo.Used = cargo.Missed = 0;
            cargo.Result = Receipt.None;
            Array.Clear(cargo.Items, 0, cargo.Items.Length);
            Array.Clear(cargo.Slots, 0, cargo.Slots.Length);
            for (int i = 0; i < cargo.Owned.Length; i++) cargo.Owned[i] = Owns(goods.Hulls[i]);
            string requestedHull = goods.Hulls[actor.HullIndex].id;
            lastHull = requestedHull;
            active = ships.Find(x => x != null && x.hull == requestedHull);
            if (active == null)
            {
                // Adopt the selected starter hull when an old profile contains a stale catalog ID.
                active = new Hold { hull = requestedHull };
                ships.Add(active);
            }
            if (active.guns != null && active.guns.Length > 0)
            {
                for (int i = 0; i < cargo.Weapons.Length; i++)
                {
                    string id = i < active.guns.Length ? active.guns[i] : null;
                    ushort code = goods.Code(id);
                    if (code == 0 && !string.IsNullOrEmpty(id)) throw new InvalidDataException("Missing weapon " + id);
                    cargo.Weapons[i] = code;
                }
                for (int i = 0; i < actor.Yard.slots; i++)
                {
                    if (active.counts[i] <= 0) continue;
                    ushort code = goods.Code(active.items[i]);
                    if (code == 0) throw new InvalidDataException("Missing item " + active.items[i]);
                    cargo.Items[i] = code;
                    cargo.Slots[i] = checked((byte)active.counts[i]);
                    cargo.Used += cargo.Slots[i];
                }
                // A balance update can remove occupied hardpoints. Retry overflow on the next login.
                for (int i = cargo.Weapons.Length; i < active.guns.Length; i++)
                {
                    ushort code = goods.Code(active.guns[i]);
                    if (code != 0 && cargo.Add(code, 1) == 0) active.guns[i] = null;
                }
            }
            else
            {
                // Выдаём новичку стартовые модули в трюм (ускоритель, генераторы скорости и щита), чтобы их можно было сразу экипировать.
                cargo.Add(goods.Code("booster"), 1);
                cargo.Add(goods.Code("speed-gen"), 1);
                cargo.Add(goods.Code("shield-gen"), 1);
            }
            cargo.Dirty = false;
            cargo.Revision++;
            return active;
        }

        internal void RestoreLocation(FlightAuthority actor, SectorRegistry registry)
        {
            if (string.IsNullOrEmpty(active?.sectorName)) return;
            var layout = registry.FindSaved(active.sectorName);
            if (!layout || !float.IsFinite(active.x+active.z+active.heading) ||
                Math.Abs(active.x)>layout.size.x*.5f || Math.Abs(active.z)>layout.size.y*.5f) return;
            var instance = registry.Get(layout);
            if (instance != null) actor.Relocate(instance,new UnityEngine.Vector2(active.x,active.z),active.heading);
        }

        public void Flush(FlightAuthority actor) => Flush(actor, false);

        public void Flush(FlightAuthority actor, bool force)
        {
            var cargo = actor?.Cargo;
            if (cargo == null || active == null) return;
            var position = actor.Ship.Position;
            if (!force && !cargo.Dirty && active.sectorName == actor.Layout.PersistentId &&
                (UnityEngine.Time.unscaledTime < nextLocationSave ||
                 (active.x == position.x && active.z == position.y && active.heading == actor.Ship.Heading))) return;
            active.sectorName = actor.Layout.PersistentId;
            active.x = position.x;
            active.z = position.y;
            active.heading = actor.Ship.Heading;
            lastHull = cargo.Goods.Hulls[actor.HullIndex].id;
            credits = cargo.Credits;
            experience = cargo.Experience;
            gold = cargo.Gold;
            for (int i = 0; i < cargo.Owned.Length; i++)
            {
                var h = cargo.Goods.Hulls[i];
                if (cargo.Owned[i] && !Owns(h)) ships.Add(new Hold { hull = h.id });
            }
            active.speed = actor.SpeedFitted;
            active.shield = actor.ShieldFitted;
            active.engine = actor.Engine == ModuleState.Installed;
            active.booster = actor.Booster == ModuleState.Installed;
            if (active.guns == null || active.guns.Length < cargo.Weapons.Length)
                active.guns = new string[cargo.Weapons.Length];
            for (int i = 0; i < cargo.Weapons.Length; i++) active.guns[i] = cargo.Goods[cargo.Weapons[i]]?.id;
            for (int i = 0; i < cargo.Slots.Length; i++)
            {
                active.items[i] = cargo.Goods[cargo.Items[i]]?.id;
                active.counts[i] = cargo.Slots[i];
            }
            try
            {
                if (database)
                {
                    if (PilotService.Conflicted(Key)) return;
                    PilotService.Queue(Key, revision, JsonUtility.ToJson(this));
                    revision++;
                }
                else
                {
                    string temp = path + ".tmp";
                    File.WriteAllText(temp, JsonUtility.ToJson(this, true));
                    if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                    else File.Move(temp, path);
                }
                nextLocationSave = UnityEngine.Time.unscaledTime + 15f;
                cargo.Dirty = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError("SpaceMMO: save failed. " + e.Message);
            }
        }
    }
}
