using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    internal sealed class SectorFleet
    {
        internal sealed class Member
        {
            public FlightAuthority Ship;
            public uint Player;
            public byte Hull;
            public Vector2 Position;
            public float Heading;
            public Member Partner;
            public bool ReceivedCrew;
            public float NextInitialSnapshot;
        }

        public readonly List<FlightAuthority> Ships = new();
        public readonly Dictionary<ulong, Member> Clients = new();
        public Member Host { get; private set; }
        internal Func<byte, int, FlightAuthority> create;
        private readonly FlightAuthority world;
        private readonly int maxShips;
        private int spawnIndex;
        private readonly Dictionary<SectorPatrols, List<FlightAuthority>> bySector = new();

        // Группируем корабли, а не подключения. У экипажа одна симуляция на всех.
        internal void Step(float dt)
        {
            foreach (var group in bySector.Values) group.Clear();
            foreach (var ship in Ships)
            {
                if (!bySector.TryGetValue(ship.Sector, out var group))
                {
                    group = new List<FlightAuthority>();
                    bySector.Add(ship.Sector, group);
                }
                group.Add(ship);
            }

            // Патрули пустых секторов обновляет SectorRegistry.
            foreach (var group in bySector.Values)
                if (group.Count > 0) group[0].StepFleet(dt, group);
        }

        internal SectorFleet(FlightAuthority world, Func<byte,int,FlightAuthority> create, int maxShips)
        {
            this.world = world;
            this.create = create;
            this.maxShips = maxShips;
        }

        public void AddHost(byte hull)
        {
            Host = new Member { Ship = world, Player = world.HostPlayerId, Hull = hull };
            Ships.Add(world);
        }

        public bool Connect(ulong connection, byte hull, bool crew)
        {
            if (Clients.ContainsKey(connection)) return false;
            var member = new Member { Hull = hull };
            if (crew)
            {
                Member owner = Host;
                if (owner == null)
                    foreach (var candidate in Clients.Values)
                        if (candidate.Hull == hull && candidate.Partner == null)
                        {
                            owner = candidate;
                            break;
                        }
                if (owner == null || owner.Hull != hull || owner.Partner != null) return false;
                member.Ship = owner.Ship;
                member.Player = world.CreatePlayerId();
                owner.Partner = member;
                member.Partner = owner;
            }
            else
            {
                if (Ships.Count >= maxShips) return false;
                member.Ship = create(hull, spawnIndex);
                spawnIndex = (spawnIndex + 1) % maxShips;
                member.Player = member.Ship.HostPlayerId;
                Ships.Add(member.Ship);
            }
            Clients.Add(connection, member);
            return true;
        }

        public void Disconnect(ulong connection)
        {
            if (!Clients.Remove(connection, out var member)) return;
            member.Ship.Release(member.Player);
            if (member.Partner != null)
            {
                member.Partner.Partner = null;
                return;
            }
            Ships.Remove(member.Ship);
            Release(member.Ship);
        }

        private void Release(FlightAuthority ship)
        {
            ship.Profile?.Flush(ship,true);
            if (ship == world) return;
            UnityEngine.Object.Destroy(ship.Yard);
            UnityEngine.Object.Destroy(ship.Combat.Definition);
        }

        public void Clear()
        {
            foreach (var member in Clients.Values) member.Ship.Release(member.Player);
            foreach (var ship in Ships) Release(ship);
            bySector.Clear();
            Ships.Clear();
            Clients.Clear();
            Host = null;
            spawnIndex = 0;
        }
    }
}
