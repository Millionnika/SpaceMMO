using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    // One simulation per connected sector, independent of the local view.
    internal sealed class SectorInstance
    {
        public SectorDefinition Layout;
        public SectorPatrols Patrols;
        public SpaceBody[] Bodies;
        public MobDefinition First;
        public float SensorRange;
        public SpawnLayout Spawns;
        public DefenseConfig StartingDefense;
    }

    internal sealed partial class SectorRegistry : IDisposable
    {
        private readonly Dictionary<SectorDefinition,SectorInstance> worlds = new();
        private readonly Dictionary<int,SectorDefinition> catalog = new();
        private readonly Dictionary<SectorDefinition,int> keys = new();
        public Func<SectorDefinition,SectorInstance> Create;

        private readonly int originalCount;
        public int ContactCount(SectorDefinition layout) => SpawnLayout.ContactCount(layout.spawns, originalCount);

        public SectorRegistry(SectorDefinition root, int originalCount)
        {
            this.originalCount = originalCount;
            Register(root);
        }

        public int Key(SectorDefinition sector) => keys[sector];

        private void Register(SectorDefinition sector)
        {
            if (string.IsNullOrWhiteSpace(sector.PersistentId))
                throw new InvalidOperationException($"Нет постоянного ID сектора: {sector.name}");
            int id = Animator.StringToHash(sector.PersistentId);
            if (catalog.TryGetValue(id,out var existing))
            {
                if (existing != sector) throw new InvalidOperationException($"Повтор ID секторов {sector.name} и {existing.name}. Создавайте копию через Секторы → Сохранить копию.");
                return;
            }
            catalog.Add(id,sector);
            keys.Add(sector,id);
            foreach (var point in sector.points)
                if (point.IsGate && point.destinationSector) Register(point.destinationSector);
        }

        public SectorDefinition Find(int id) => catalog.GetValueOrDefault(id);

        internal SectorDefinition FindSaved(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var sector = Find(Animator.StringToHash(id));
            return sector && sector.PersistentId == id ? sector : null;
        }

        public SectorInstance Get(SectorDefinition layout)
        {
            if (worlds.TryGetValue(layout,out var existing)) return existing;
            if (!keys.ContainsKey(layout) || layout.Problem()!=null || layout.spawns.Problem(layout.size)!=null)
                return null;
            var instance = Create(layout);
            worlds.Add(layout,instance);
            return instance;
        }

        internal void StartSimulation()
        {
            foreach (var layout in catalog.Values)
                if (Get(layout) == null)
                    Debug.LogError($"Сектор {layout.name} не запущен. {layout.Problem() ?? layout.spawns.Problem(layout.size)}", layout);
        }

        internal void TickIdle(float dt)
        {
            foreach (var instance in worlds.Values) instance.Patrols.TickIdle(dt);
        }

        public void Dispose()
        {
            FinishWrite();
            foreach (var world in worlds.Values)
            {
                world.Spawns.Dispose();
                if (world.StartingDefense) UnityEngine.Object.Destroy(world.StartingDefense);
            }
            worlds.Clear();
        }
    }
}
