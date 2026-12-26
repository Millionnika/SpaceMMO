using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    public enum SectorKind { Station, Sanctuary, Entry, Object }

    [Serializable]
    public sealed class SectorPoint
    {
        public SectorKind kind;
        public string title;
        public Vector2 position;
        public float radius = 19, dock = 15, heading;
        public GameObject model;
        public SpaceObjectDefinition definition;
        public bool IsDock => kind == SectorKind.Station || (kind == SectorKind.Object && definition && definition.CanDock);
        public bool IsSafe => kind == SectorKind.Sanctuary || kind == SectorKind.Station ||
            (kind == SectorKind.Object && definition && definition.Protected);
        public string Title => kind == SectorKind.Object && definition && !overrideName ? definition.displayName : title;
        public bool overrideName;
        public bool overrideElevation;
        public float elevation;
        public string category = "Декорация";
        public bool interactable;
        [HideInInspector] public string gateId, destinationGateId;
        public bool IsStructure => IsDock || IsGate;
        public bool IsGate => kind == SectorKind.Object && definition && definition.type == SpaceObjectType.Gate;
        public SectorDefinition destinationSector;
        [Min(0)] public int destinationEntry;
        public bool Contains(Vector2 p, float distance) => (position - p).sqrMagnitude <= distance * distance;
    }

    [CreateAssetMenu(menuName = "SpaceMMO/Sector")]
    public sealed class SectorDefinition : ScriptableObject
    {
        // Existing sectors retain their original save keys and network hashes.
        [SerializeField, HideInInspector] private string persistentId = System.Guid.NewGuid().ToString("N");
        public string PersistentId => persistentId;
#if UNITY_EDITOR
        public void AssignNewId() => persistentId = System.Guid.NewGuid().ToString("N");
#endif
        public string title = "Астер";
        [TextArea] public string description;
        public Vector2 size = new(420,270);
        public Color background = new Color32(5,7,14,255);
        public Material skybox;
        public Color sunlight = Color.white;
        [Min(0)] public float intensity = 1.4f;
        public Vector2 sunAngles = new(46,-35);
        [HideInInspector] public SpawnPlan spawns = new();
        public List<SectorPoint> points = new()
        {
            new SectorPoint { title = "Астер", position = new Vector2(28,25) },
            new SectorPoint { title = "Старт", kind = SectorKind.Entry }
        };

        public string Problem()
        {
            if (intensity < 0 || !float.IsFinite(intensity + sunAngles.sqrMagnitude)) return "Проверьте параметры света.";
            if (string.IsNullOrWhiteSpace(title)) return "Укажите название сектора.";
            if (!(size.x >= 40 && size.y >= 40) || !float.IsFinite(size.sqrMagnitude)) return "Минимальный размер 4 × 4 км.";
            int entries = 0;
            for (int j = 0; j < points.Count; j++)
            {
                var p = points[j];
                if (p == null || string.IsNullOrWhiteSpace(p.title)) return "Укажите название каждого объекта.";
                if (p.kind == SectorKind.Object && !p.model && (!p.definition || (!p.IsDock && !p.definition.prefab))) return "Выберите карточку космического объекта.";
                float def = p.definition && !p.definition.backdrop ? p.definition.radius : 0;
                float r = Mathf.Max(p.IsSafe ? p.radius : 0, def);
                if (!float.IsFinite(p.position.sqrMagnitude + r + p.heading + p.dock) ||
                    Mathf.Abs(p.position.x)+r > size.x*.5f || Mathf.Abs(p.position.y)+r > size.y*.5f)
                    return $"«{p.title}» выходит за границы карты. Переместите объект или увеличьте сектор.";
                if (p.kind == SectorKind.Entry) entries++;
                else if ((p.IsSafe || p.IsDock) && p.radius <= 0) return $"«{p.title}» — радиус должен быть положительным.";
                if (def > 0 && !float.IsFinite(def)) return $"«{p.title}» — проверьте радиус в карточке объекта.";
                if (!p.IsDock) continue;
                if (p.dock < 1 || p.dock > r) return $"«{p.title}» — док должен помещаться в безопасной зоне.";
                for (int i = 0; i < j; i++)
                {
                    var other = points[i];
                    if (other.IsDock && other.Contains(p.position, p.dock + other.dock))
                        return "Области стыковки пересекаются.";
                }

            }

            return entries == 0 ? "Добавьте точку входа." : null;
        }

        public SectorPoint FindGate(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            SectorPoint found = null;
            foreach (var point in points)
            {
                if (!point.IsGate || point.gateId != id) continue;
                if (found != null) return null;
                found = point;
            }
            return found;
        }

        public bool IsValidEntry(int index) =>
            index >= 0 && index < points.FindAll(point => point.kind == SectorKind.Entry).Count;

        public bool TryGetArrival(SectorPoint gate, out Vector2 position, out float heading)
        {
            position = default;
            heading = 0;
            var target = gate.destinationSector;
            if (!target || target.Problem() != null || target.spawns.Problem(target.size) != null)
                return false;

            SectorPoint reciprocal = target.FindGate(gate.destinationGateId);
            if (string.IsNullOrEmpty(gate.destinationGateId))
            foreach (var point in target.points)
            {
                if (point.destinationSector != this || !point.IsGate ||
                    (!string.IsNullOrEmpty(point.destinationGateId) && point.destinationGateId != gate.gateId))
                    continue;
                if (reciprocal != null)
                {
                    reciprocal = null;
                    break;
                }
                reciprocal = point;
            }

            if (reciprocal != null)
            {
                var towardCenter = -reciprocal.position.normalized;
                if (towardCenter == Vector2.zero) towardCenter = Vector2.up;
                float clearance = Mathf.Max(3f, reciprocal.definition.radius + 2f);
                position = reciprocal.position + towardCenter * clearance;
                heading = Mathf.Atan2(towardCenter.x, towardCenter.y) * Mathf.Rad2Deg;
                return true;
            }

            if (!target.IsValidEntry(gate.destinationEntry)) return false;
            heading = target.Entry(gate.destinationEntry, out position).heading;
            return true;
        }

        public SectorPoint GateAt(Vector2 position)
        {
            foreach (var point in points)
                if (point.IsGate &&
                    point.destinationSector && point.Contains(position, Mathf.Max(1f, point.definition.selectionRadius)))
                    return point;
            return null;
        }

        public SectorPoint StationAt(Vector2 position)
        {
            foreach (var p in points)
                if (p.IsDock && p.Contains(position,p.dock)) return p;
            return null;
        }

        public bool Safe(Vector2 position)
        {
            foreach (var p in points)
                if (p.IsSafe && p.Contains(position,p.radius)) return true;
            return false;
        }

        public SectorPoint Entry(int ordinal, out Vector2 position)
        {
            int count = 0;
            foreach (var p in points) if (p.kind == SectorKind.Entry) count++;
            int index = ordinal % count;
            foreach (var p in points)
            {
                if (p.kind != SectorKind.Entry || index-- != 0) continue;
                int offset = ordinal / count;
                float side = (offset+1)/2 * (offset%2 == 0 ? 3f : -3f);
                position = Vector2.Max(-size*.5f,Vector2.Min(size*.5f,p.position + Vector2.right * side));
                return p;
            }
            throw new InvalidOperationException("Missing sector entry");
        }
    }
}
