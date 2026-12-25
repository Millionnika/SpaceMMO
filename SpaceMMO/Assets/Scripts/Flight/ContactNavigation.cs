using System.Collections.Generic;
using UnityEngine;

namespace SpaceMMO
{
    internal enum NavigationTarget { None, Mob, Player, Structure }

    internal sealed partial class FlightAuthority
    {
        private NavigationTarget navigation;
        private uint navigationId;
        private FlightAuthority followedShip;
        private IReadOnlyList<FlightAuthority> fleetMembers;

        internal void Navigate(ulong player, NavigationTarget kind, uint id, bool orbit,
            IReadOnlyList<FlightAuthority> ships)
        {
            if (player == NoPilot || player != Pilot || Docked) return;
            FlightAuthority other = null;
            switch (kind)
            {
                case NavigationTarget.Structure:
                    if (!layout || id >= layout.points.Count || !layout.points[(int)id].IsStructure) return;
                    break;
                case NavigationTarget.Player:
                    foreach (var actor in ships)
                        if (actor.ShipId == id && actor != this && actor.Layout == layout)
                        {
                            other = actor;
                            break;
                        }
                    if (other == null || !InOverview(other.Ship.Position)) return;
                    break;
                case NavigationTarget.Mob:
                    if (!sector.TryGetLiving(id, out var mob) || !InOverview(mob.Orbit.Position)) return;
                    break;
                default: return;
            }
            Ship.PauseRoute();
            brakingAfterTargetLoss = false;
            OrbitActive = orbit;
            navigation = kind;
            navigationId = id;
            followedShip = other;
            fleetMembers = ships;
        }

        private bool InOverview(Vector2 point) => (point - Ship.Position).sqrMagnitude <= SensorRange * SensorRange;

        private Vector2 NavigateToContact()
        {
            Vector2 point;
            float clearance = 3f;
            if (navigation == NavigationTarget.Structure)
            {
                var item = layout.points[(int)navigationId];
                point = item.position;
                float radius = item.definition ? item.definition.radius : 0f;
                float reach = item.IsGate ? Mathf.Max(1f, item.definition.selectionRadius) : item.dock;
                clearance = Mathf.Min(reach * .8f, Mathf.Max(2f, radius + 1.5f));
                if (OrbitActive) clearance = Mathf.Max(radius + 3f, reach);
            }
            else if (navigation == NavigationTarget.Mob && sector.TryGetLiving(navigationId, out var mob)
                && InOverview(mob.Orbit.Position))
                point = mob.Orbit.Position;
            else if (followedShip != null && followedShip.ShipId == navigationId && followedShip.Layout == layout
                && InOverview(followedShip.Ship.Position) && StillConnected())
                point = followedShip.Ship.Position;
            else
            {
                OrbitActive = false;
                return Vector2.zero;
            }

            Vector2 delta = point - Ship.Position;
            float distance = delta.magnitude;
            Vector2 inward = distance > .001f ? delta / distance : Vector2.up;
            if (!OrbitActive)
            {
                float remaining = distance - clearance;
                if (remaining <= .2f)
                {
                    if (navigation == NavigationTarget.Structure) OrbitActive = false;
                    return Vector2.zero;
                }
                return inward * Mathf.Min(Ship.MaxSpeed, remaining * 1.4f);
            }

            float radiusGoal = Mathf.Max(clearance, OrbitDistance);
            if (distance > radiusGoal * 1.4f) return inward * Ship.MaxSpeed;
            Vector2 tangent = new Vector2(-inward.y, inward.x);
            return (tangent + inward * ((distance - radiusGoal) * 3f / radiusGoal)).normalized
                * Mathf.Min(Ship.MaxSpeed, radiusGoal * .65f);
        }

        private bool StillConnected()
        {
            for (int i = 0; i < fleetMembers.Count; i++)
                if (fleetMembers[i] == followedShip) return true;
            return false;
        }
    }
}
