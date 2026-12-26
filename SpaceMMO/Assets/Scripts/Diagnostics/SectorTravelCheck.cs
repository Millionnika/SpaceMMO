#if DEVELOPMENT_BUILD
using System;
using System.Collections;
using UnityEngine;

namespace SpaceMMO
{
    // Development player only. Runs on the persistent network object across scene loads.
    internal static class SectorTravelCheck
    {
        private static readonly string[] Route = { "Aster", "Erior", "Amber", "Aster", "Amber", "Erior", "Aster" };

        private static string Manifest(FlightSnapshot s) =>
            $"{s.ShipId}/{s.HostPlayerId}/{s.Pilot}/{s.Captain}/{s.Gunner}/{s.Credits}/{s.Gold}/{s.Experience}/{s.CargoUsed}" +
            $" items={string.Join(",",s.Items)} stacks={string.Join(",",s.CargoSlots)} guns={string.Join(",",s.Weapons)}" +
            $" owned={string.Join(",",s.Owned)} modules={s.Engine}/{s.Booster}/{s.SpeedFitted}/{s.ShieldFitted}";

        internal static IEnumerator Run(PrototypeNetwork network, SectorFleet fleet, bool host, bool crew)
        {
            float deadline = Time.realtimeSinceStartup + 70;
            var tick = new WaitForSecondsRealtime(.1f);
            var ship = network.LocalShip;
            if (host)
            {
                network.LocalPosition = ship.CaptainConsole;
                network.RequestCaptain();
                var cargo = ship.Cargo;
                cargo.Gold = 13;
                int before = cargo.Used;
                if (cargo.Add(cargo.Goods.Code("scrap"),17) != 0 || cargo.Weapons.Length == 0 ||
                    cargo.Add(cargo.Weapons[0],1) != 0 || cargo.Used != before + 18)
                {
                    Debug.LogError("ROUTE FAIL test cargo");
                    Application.Quit(1);
                    yield break;
                }
                cargo.Changed();
            }
            int index = 0;
            string initial = null;
            float nextJump = 0;
            float started = Time.realtimeSinceStartup;
            while (network.SessionActive && Time.realtimeSinceStartup < deadline)
            {
                yield return tick;
                if (!network.Synced || !network.SessionActive) continue;
                var state = network.Snapshot;
                if (crew && !network.HasLocalGun)
                {
                    if (initial != null) break;
                    network.LocalPosition = ship.GunConsole;
                    network.RequestGun();
                    continue;
                }
                if (!host && !crew)
                {
                    if (network.CurrentSector.PersistentId != Route[0]) break;
                    initial ??= Manifest(state);
                    if (initial != Manifest(state)) break;
                    continue;
                }
                if (host && (fleet.Clients.Count != 2 || !network.HasOther))
                {
                    if (initial != null) break;
                    continue;
                }
                if (host && (fleet.Ships.Count != 2 || fleet.Ships[0] != ship ||
                    fleet.Ships[1].ShipId == ship.ShipId || fleet.Ships[1].Layout.PersistentId != Route[0] ||
                    fleet.Host.Partner.Ship != ship)) break;
                if (initial == null)
                {
                    if (!network.HasOther || state.Gunner == FlightAuthority.NoPilot || state.Captain != state.Pilot ||
                        state.Pilot == FlightAuthority.NoPilot || state.CargoUsed < 18 || state.Gold != 13) continue;
                    initial = Manifest(state);
                    Debug.Log("ROUTE manifest " + initial);
                    nextJump = Time.realtimeSinceStartup + 2;
                }
                if (!network.HasOther || initial != Manifest(state)) break;
                if (network.CurrentSector.PersistentId == Route[index])
                {
                    Debug.Log($"ROUTE step={index} sector={Route[index]} id={state.ShipId} pos={state.Position} contacts={state.Contacts.Mobs.Length}");
                    index++;
                    if (index == Route.Length)
                    {
                        Debug.Log("ROUTE PASS 6");
                        yield return new WaitForSecondsRealtime(host ? 3 : 1);
                        network.StopSession();
                        yield return new WaitForSecondsRealtime(.5f);
                        Application.Quit();
                        yield break;
                    }
                }
                if (!host || Time.realtimeSinceStartup < nextJump) continue;
                var gate = ship.Layout.points.Find(p => p.IsGate && p.destinationSector && p.destinationSector.PersistentId == Route[index]);
                if (gate == null || !ship.Layout.TryGetArrival(gate,out var arrival,out _)) break;
                ship.Ship.StopAt(gate.position,0);
                network.RequestJump();
                if (ship.Layout != gate.destinationSector || ship.Ship.Position != arrival) break;
                nextJump = Time.realtimeSinceStartup + 2;
            }
            if (!host && !crew && initial != null && !network.SessionActive && Time.realtimeSinceStartup-started>12)
            {
                Debug.Log("ROUTE observer stayed in Aster");
                Application.Quit();
                yield break;
            }
            Debug.LogError($"ROUTE FAIL step={index} sector={network.CurrentSector.PersistentId} state={Manifest(network.Snapshot)}");
            Application.Quit(1);
        }
    }
}
#endif
