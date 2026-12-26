using UnityEngine;

namespace SpaceMMO
{
    public sealed partial class PrototypeFlight
    {
        private void SyncEquippedWeaponsVisuals(ushort[] weaponCodes, int revision)
        {
            float range = assembly.SyncWeapons(weaponCodes, revision, goods, railguns);
            if (range <= 0.1f || Mathf.Abs(range - gunRange) <= 0.1f) return;
            gunRange = range;
            if (rangeRing != null) SetRingRadius(rangeRing, range);
        }

        private static void SetRingRadius(LineRenderer lr, float radius)
        {
            int segments = lr.positionCount;
            for (int i = 0; i < segments; i++)
            {
                float a = i * (Mathf.PI * 2f / segments);
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
        }

        private LineRenderer CreateRangeRing(float radius)
        {
            const int segments = 64;
            var go = new GameObject("Weapon Range Ring", typeof(LineRenderer));
            go.transform.SetParent(transform, false);
            var lr = go.GetComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = lr.endWidth = 0.08f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            Color col = new Color(0.24f, 0.88f, 0.96f, 0.36f);
            mat.SetColor("_BaseColor", col);
            mat.SetColor("_Color", col);
            lr.sharedMaterial = mat;
            lr.startColor = lr.endColor = col;
            SetRingRadius(lr, radius);
            go.SetActive(false);
            return lr;
        }

        private GameObject CreateLeadMarker(string markerName)
        {
            var marker = Instantiate(targetIndicator, transform);
            marker.name = markerName;
            marker.transform.localScale = Vector3.one * 0.30f;
            marker.SetActive(false);
            return marker;
        }

        private void LateUpdate()
        {
            if (!ready || dedicated || ChangingSector) return;
            var state = network.Snapshot;
            float tickAlpha = Time.fixedDeltaTime > 0f
                ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime)
                : 1f;
            Vector3 position = hasTickInterp
                ? Vector3.Lerp(prevShipPos, currShipPos, tickAlpha)
                : new Vector3(state.Position.x, state.Altitude, state.Position.y);
            Quaternion rotation = hasTickInterp
                ? Quaternion.Slerp(prevShipRot, currShipRot, tickAlpha)
                : Quaternion.Euler(0f, state.Heading, 0f) * Quaternion.Euler(state.Pitch, 0f, state.Bank);
            float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
            if (respawns != state.Respawns)
            {
                if (explosionPrefab)
                    ExplosionEffect.Spawn(explosionPrefab, ship.position, 1.35f);
                combatAudio?.Play(explosionClip, 0.55f);
                respawns = state.Respawns;
                blend = 1f;
                hasTickInterp = false;
                overview.ClearTargets();
            }
            if (network.IsRemoteClient)
            {
                position = Vector3.Lerp(ship.position, position, blend);
                rotation = Quaternion.Slerp(ship.rotation, rotation, blend);
            }
            ship.SetPositionAndRotation(position, rotation);
            if (playerShield != null)
            {
                playerShield.SetCockpitHidden(!gunning && !sight && !tacticalView);
                Vector3? hitOrigin = null;
                for (int i = railguns.Length; i < state.Rails.Length; i++)
                {
                    var inc = state.Rails[i];
                    if (inc.Sequence > 0 && inc.Target != 0)
                    {
                        hitOrigin = new Vector3(inc.Origin.x, position.y + 0.25f, inc.Origin.y);
                        break;
                    }
                }
                playerShield.Sync(state.ShipShield, state.MaxShipShield, hitOrigin);
            }
            assembly.SetThrust(state.Docked ? 0f : Mathf.Clamp01(state.Speed / Mathf.Max(hull.maxSpeed, .1f)));
            if (sight)
                cameras.UpdateGunCamera(gunPitch, gunYaw, gunViewOffset);
            else
            {
                Vector3 shipCenter = ship.TransformPoint(shipVisualCenterLocal);
                cameras.Follow(shipCenter, Time.deltaTime);
            }
            if (rangeRing != null)
            {
                bool showRing = tacticalView && !sight && !state.Docked && (piloting || gunning);
                if (rangeRing.gameObject.activeSelf != showRing) rangeRing.gameObject.SetActive(showRing);
                if (showRing)
                {
                    Vector3 shipCenter = ship.TransformPoint(shipVisualCenterLocal);
                    rangeRing.transform.SetPositionAndRotation(shipCenter, Quaternion.identity);
                }
            }
            bool exteriorActive = gunning || sight || (piloting && tacticalView);
            if (!exteriorActive) cameras.UpdateWindowView(bridgeOffsetOnShip);
            var projection = new ShipProjection(exteriorActive || !windowCamera ? flightCamera : windowCamera, fullDetailPixels);
            fleetView.Draw(network, blend, projection, exteriorActive || !windowCamera ? flightCamera : windowCamera,
                overview, inventoryFont, (piloting || gunning) && !sight);
            projectiles.DrawPeers(network);
            traffic.Draw(state.SectorTime, projection);
            displayedContacts.Update(state);
            patrolPresentation.Draw(state, network.IsRemoteClient ? blend : 1f, tickAlpha, mobShieldFade, projection);
            int target = sight || gunning ? state.WeaponTarget : piloting ? state.PilotTarget : 0;
            if (target == 0 && (piloting || gunning) && state.Rails != null)
            {
                for (int i = 0; i < railguns.Length && i < state.Rails.Length; i++)
                {
                    if (state.Rails[i].Armed && state.Rails[i].Target != 0)
                    {
                        int row = state.Contacts.Row(state.Rails[i].Target);
                        if (row != 0) { target = row; break; }
                    }
                }
            }
            dock.Hint(piloting && !sight && !state.Docked && !menu.Open && !inventory.Open && sectorMap?.Open != true &&
                sector.StationAt(state.Position) != null);
            bool hudVisible = !state.Docked && !menu.Open && !inventory.Open && sectorMap?.Open != true;
            string prompt = sight && state.Protected ? "В безопасной зоне оружие отключено" : stations.Prompt(piloting || gunning);
            if (piloting && !sight && !state.Docked && sector.GateAt(state.Position) is SectorPoint gate)
                prompt = $"Нажмите <color=#63ECD7>[F]</color> для перехода в «{gate.destinationSector.title}»";
            hintsHud?.Update(hudVisible, prompt, piloting, gunning, sight, tacticalView, minimap != null && minimap.IsMapVisible);
            if ((!network.IsRemoteClient || network.Synced) && state.Weapons != null && state.Revision != assembly.WeaponRevision)
                SyncEquippedWeaponsVisuals(state.Weapons, state.Revision);
            bool peerSelected = fleetView.SelectedModel != null;
            var inspected = overview.Inspected;
            if (inspected != null) target = 0;
            overview.Render(state, peerSelected ? 0 : target, piloting || gunning, sight, gunning, displayedContacts, railguns);
            minimap.ShowDefense(state, shipDefense);
            if (!network.IsRemoteClient || network.Synced) minimap.ShowLoot(state, inventoryFont);
            Transform targetModel = peerSelected ? fleetView.SelectedModel : target == 0 ? null : patrolPresentation.Model(target - 1);
            if (peerSelected) target = -1;
            targetIndicator.SetActive(target != 0 && targetModel != null);
            if (target != 0 && targetModel != null)
            {
                Camera viewCam = (!gunning && !sight && !tacticalView && windowCamera != null && windowCamera.enabled)
                    ? windowCamera
                    : flightCamera;
                Quaternion ringRot = viewCam != null
                    ? viewCam.transform.rotation * Quaternion.Euler(90f, 0f, 0f)
                    : Quaternion.identity;
                targetIndicator.transform.SetPositionAndRotation(targetModel.position, ringRot);
                targetIndicator.transform.localScale = Vector3.one * (peerSelected ? fleetView.SelectedHull.visualRadius : patrolPresentation.IndicatorScale(target - 1));
            }
            bool expanded = overview.Preview.Expanded;
            overview.Preview.Display(inspected != null ? -2 : target, inspected != null ? overview.StructureModel : targetModel,
                inspected != null ? inspected.Title : peerSelected ? fleetView.SelectedName : overview.ContactName(target), inventoryFont, atStore || inventory.Open || menu.Open || sight || sectorMap?.Open == true);
            if (gunning && expanded != overview.Preview.Expanded)
                minimap.Layout(overview.Preview.Expanded && !sight, sight);
            for (int i = 0; i < leadMarkers.Length; i++)
            {
                ref var mob = ref state.Contacts.Mobs[i];
                ShowLead(leadMarkers[i], mob.Lead, mob.Position, mob.Altitude, state, mob.Id != 0);
            }
            assembly.Exterior?.AimWeapons(state, sight, Quaternion.Euler(gunPitch, gunYaw, 0f), ship, Time.deltaTime);
            Vector3 muzzleWorld = assembly.Exterior != null && assembly.Exterior.turretMount != null
                ? assembly.Exterior.turretMount.position
                : ship.TransformPoint(shipVisualCenterLocal + new Vector3(0f, 0.45f, 0.85f));
            projectiles.Draw(state, position, muzzleWorld, ship.forward, ship.right, patrolPresentation, assembly.Exterior);
            if (piloting || gunning)
            {
                Vector2 point = new Vector2(position.x, position.z);
                minimap.ShowTarget(point, state, displayedContacts, gunning || sight, gunRange, peerSelected ? overview.PeerPosition : inspected?.position, peerSelected);
                minimap.ShowPatrolMarkers(patrolPresentation, state, gunning || sight);
                bool showRoute = piloting && !state.OrbitActive && !hidePointerRoute;
                minimap.ShowQueue(state, showRoute);
                minimap.ShowRoute(point, showRoute && state.HasDestination ? state.Destination : (Vector2?)null);
            }
            cameras.SyncBackdropCamera(exteriorActive ? flightCamera : windowCamera);
            BridgeStations.UpdateCrew(network, otherCrew, blend);
        }

        private void ShowLead(GameObject marker, Vector2 lead, Vector2 target, float altitude, FlightSnapshot state, bool alive)
        {
            bool visible = alive && sight &&
                (target - state.Position).sqrMagnitude <= gunRange * gunRange;
            marker.SetActive(visible);
            if (visible)
            {
                Quaternion rot = flightCamera != null
                    ? flightCamera.transform.rotation * Quaternion.Euler(90f, 0f, 0f)
                    : Quaternion.identity;
                marker.transform.SetPositionAndRotation(new Vector3(lead.x, altitude, lead.y), rot);
            }
        }
    }
}
