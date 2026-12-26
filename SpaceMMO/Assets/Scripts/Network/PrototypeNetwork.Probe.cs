using UnityEngine;

namespace SpaceMMO
{
    public sealed partial class PrototypeNetwork
    {
#if DEVELOPMENT_BUILD
        private System.Collections.IEnumerator Probe(bool crew)
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while (SessionActive && !hasSnapshot && Time.realtimeSinceStartup < deadline) yield return null;
            if (!hasSnapshot) { Debug.LogError(MenuStatus); Application.Quit(1); yield break; }
            var args = System.Environment.GetCommandLineArgs();
            int jump = System.Array.IndexOf(args, "-spaceJumpTo");
            string destination = jump >= 0 && jump + 1 < args.Length ? args[jump + 1] : null;
            var gate = destination == null ? null : CurrentSector.points.Find(p =>
                p.IsGate && p.destinationSector && p.destinationSector.PersistentId == destination);
            if (destination != null && gate == null) { Debug.LogError("No matching gate"); Application.Quit(1); yield break; }
            LocalPosition = crew ? authority.GunConsole : authority.CaptainConsole;
            if (crew) RequestGun(); else RequestCaptain();
            for (int i = 0; i < 80 && SessionActive; i++)
            {
                yield return new WaitForSecondsRealtime(.25f);
                if (gate != null)
                {
                    if (CurrentSector.PersistentId == destination)
                    {
                        Debug.Log($"JUMP PASS {destination} id={received.ShipId} peers={PeerCount} t={received.SectorTime:F2}");
                        break;
                    }
                    if (!HasLocalSeat) RequestCaptain();
                    else if (CurrentSector.GateAt(received.Position) == gate) RequestJump();
                    else if (i % 4 == 0) SetDestination(gate.position, false);
                    continue;
                }
                if (i == 0 && !crew) { SelectTarget(received.Contacts.Mobs[0].Id); SetAutoFire(true); }
                if (i == 0 && crew) { SetWeaponLock(received.Contacts.Mobs[1].Id); SetDestination(new Vector2(-190, 90), false); }
                if (i == 20 && !crew)
                {
                    bool light = authority.HullIndex == 0;
                    SelectTarget(received.Contacts.Mobs[light ? 4 : 1].Id);
                    SetDestination(light ? new Vector2(26,-28) : new Vector2(-3,14), false);
                    SetAutoFire(true);
                }
                if (i == 40 && !crew && authority.HullIndex == 0) SetDestination(new Vector2(115,-60), false);
                var mob = received.Contacts.Mobs[0];
                if (PeerShotCount > 0 && PeerCount > 0)
                    Debug.Log($"PROBE peerShots={PeerShotCount} source={PeerShots[0].Source} nameBytes={Peers[0].Nickname.Length}");
                Debug.Log($"PROBE t={received.SectorTime:F2} id={received.ShipId} player={LocalId} seat={HasLocalSeat} armor={received.ShipArmor} shield={received.ShipShield} gun={HasLocalGun} crew={HasOther} peers={PeerCount} position={received.Position} target={received.PilotTargetId} weapon={received.WeaponTargetId} mob={mob.Id}/{mob.Armor}/{mob.Shield} shots={received.Rails[0].Sequence} kills={received.DronesDestroyed} credits={received.Credits} xp={received.Experience} cargo={received.CargoUsed} guns={received.Weapons.Length}");
            }
            bool passed = hasSnapshot && (gate == null || CurrentSector.PersistentId == destination);
            StopSession();
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit(passed ? 0 : 1);
        }
#endif
    }
}
