using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    [Serializable]
    public sealed class SpawnPlan
    {
        public bool keepPatrols = true;
        public List<SpawnGroup> groups = new();

        public string Problem(Vector2 size)
        {
            bool Outside(Vector2 p) => Mathf.Abs(p.x) > size.x / 2 || Mathf.Abs(p.y) > size.y / 2;
            int total = 0;
            foreach (var g in groups)
            {
                if (string.IsNullOrWhiteSpace(g.title)) return "Введите название группы";
                string error = g.title + " — ";
                if (g.periodic && (g.intervalMinutes <= 0 || g.chance < 0 || g.chance > 100)) return error + "проверьте интервал и шанс";
                if (g.leader >= g.Count) return error + "проверьте лидера";
                if (Outside(g.center) || g.route.Exists(p => Outside(p.point))) return error + "точка вне сектора";
                if (g.motion == SpawnMotion.Route && g.route.Count == 0) return error + "добавьте точку маршрута";
                if (g.members.Count == 0) return error + "добавьте моба";
                foreach (var row in g.members)
                {
                    if (!row.mob || !row.mob.prefab) return error + "выберите моба с моделью";
                    if (row.count < 1 || row.count > 128) return error + "количество от 1 до 128";
                    total += row.count;
                    if (total > 128) return "Для прототипа доступно до 128 новых мобов на сектор";
                }
                if (g.effect == Arrival.Custom && (!g.visual || !g.visual.prefab)) return error + "выберите эффект с префабом";
            }
            return null;
        }
    }

    public enum SpawnMotion { Hold, Wander, Route }
    public enum RouteMode { Loop, PingPong, Random }
    public enum Formation { Loose, Wedge, Line, Circle }
    public enum Arrival { None, Portal, Flash, Warp, Custom }

    [Serializable]
    public sealed class SpawnMember
    {
        public MobDefinition mob;
        public int count = 1;
    }

    [Serializable]
    public sealed class SpawnWaypoint
    {
        public Vector2 point;
        public float wait;
    }

    [Serializable]
    public sealed class SpawnGroup
    {
        public string title = "Новая группа";
        public Vector2 center;
        public float radius = 4, delay = 120, chance = 10, intervalMinutes = 30;
        public bool together, periodic;
        public List<SpawnMember> members = new() { new SpawnMember() };
        public int leader = -1;
        public Formation formation;
        public float spacing = 5, wander = 12, leash = 50;
        public SpawnMotion motion;
        public RouteMode mode;
        public List<SpawnWaypoint> route = new();
        public Arrival effect;
        public SpawnEffectDefinition visual;
        public float duration = 2;
        public float LeadTime => effect == Arrival.None ? 0 : duration;
        public int Count
        {
            get
            {
                int count = 0;
                foreach (var m in members) count += m.count;
                return count;
            }
        }
    }

    // Existing radar and presentation buffers store pairs. Only the final slot can be padding.
    internal sealed class SpawnLayout
    {
        public readonly int Legacy;
        public readonly MobDefinition[] Cards;
        public readonly SpawnGroup[] Groups;
        public readonly DefenseConfig[] Stats;
        public readonly Vector2[] Centers;
        internal static int ContactCount(SpawnPlan plan, int originalCount)
        {
            int n = plan.keepPatrols ? originalCount * 2 : 0;
            foreach (var group in plan.groups) n += group.Count;
            return Mathf.Max(2, (n + 1) / 2 * 2);
        }

        public SpawnLayout(SpawnPlan plan, Vector2[] original)
        {
            Legacy = plan.keepPatrols ? original.Length * 2 : 0;
            int slots = ContactCount(plan,original.Length);
            Cards = new MobDefinition[slots];
            Groups = new SpawnGroup[slots];
            Stats = new DefenseConfig[slots];
            Centers = new Vector2[slots / 2];
            Array.Copy(original, Centers, Legacy / 2);
            int i = Legacy;
            foreach (var group in plan.groups)
            foreach (var row in group.members)
            {
                var m = row.mob;
                var stats = ScriptableObject.CreateInstance<DefenseConfig>();
                stats.armor = m.armor;
                stats.shield = m.shield;
                stats.rechargeDelay = m.rechargeDelay;
                stats.rechargePerSecond = m.rechargePerSecond;
                for (int j = 0; j < row.count; j++, i++)
                {
                    Cards[i] = m;
                    Stats[i] = stats;
                    Groups[i] = group;
                    Centers[i / 2] = group.center;
                }
            }
        }

        public void Dispose()
        {
            for (int i = Legacy; i < Stats.Length; i++)
                if (Stats[i] && (i == 0 || Stats[i] != Stats[i-1])) UnityEngine.Object.Destroy(Stats[i]);
        }
    }
}
