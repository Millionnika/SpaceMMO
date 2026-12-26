using UnityEngine;

namespace SpaceMMO
{
    public sealed partial class PrototypeFlight
    {
        private void Update()
        {
            if (ChangingSector)
            {
                if (!jumping) ChangePresentation();
                return;
            }
            if (!ready)
            {
                mainMenu?.Tick(network != null ? network.MenuStatus : string.Empty);
                if (hangar != null)
                {
                    var choice = hangar.Tick();
                    if (hangar.BackPressed)
                    {
                        hangar.Dispose();
                        hangar = null;
                        mainMenu?.SetShip(hull, shipDefense != null ? shipDefense.shield : 0);
                        mainMenu?.SetVisible(true, network != null ? network.MenuStatus : null);
                        return;
                    }
                    if (choice == null) return;
                    hull = choice;
                    hangar.Dispose();
                    hangar = null;
                    mainMenu?.Dispose();
                    mainMenu = null;
                    BeginFlight();
                }
                return;
            }
            if (dedicated) return;
            input.BeginFrame();
            if (WaitForShip()) return;
            if (!input.Held || input.Click)
                followingPointer = false;
            if (network.ShowConnectionError && !Application.isBatchMode)
            {
                network.ShowConnectionError = false;
                if (!menu.Open) OpenGameMenu();
                menu.ShowNetwork();
            }
            bool escape = input.Cancel;
            if (menu.Open)
            {
                if (escape)
                {
                    if (!menu.Back()) CloseGameMenu();
                }
                else
                {
                    menu.Update(network.MenuStatus, network.SessionActive,
                        input.Pointer,
                        input.Click);
                }
                return;
            }
            bool canTrade = network.HasLocalSeat && network.Snapshot.Docked;
            if (canTrade != atStore)
            {
                atStore = canTrade;
                inventory.SetDocked(canTrade);
                if (canTrade)
                {
                    if (!inventory.Open) restoreCursor = input.CursorCaptured;
                    input.SetCursorCaptured(false);
                    network.LocalCommand = default;
                }
                else
                {
                    dock.Hide();
                    inventory.Hide();
                    if (!canTrade) input.SetCursorCaptured(restoreCursor);
                }
            }
            bool inventoryKey = input.Inventory;
            if (canTrade && !inventory.Open)
            {
                if (input.Dock) network.ToggleDock();
                else if (inventoryKey || dock.Tick(network.Snapshot, input.Pointer,
                    input.Click, escape))
                    inventory.Show(network.Snapshot);
                return;
            }
            if (escape && !inventory.Open && sectorMap?.Open != true)
            {
                OpenGameMenu();
                return;
            }
            bool mapKey = input.Map;
            if (mapKey && !inventory.Open && sectorMap == null)
                sectorMap = new SectorMap(inventoryFont, sector, patrolCenters, spawnLayout.Legacy / 2);
            if (sectorMap != null && !inventory.Open && (sectorMap.Open || mapKey))
            {
                if (!sectorMap.Open)
                {
                    restoreCursor = input.CursorCaptured;
                    input.ResetLook();
                    network.LocalCommand = default;
                    input.SetCursorCaptured(false);
                    sectorMap.Show();
                }
                else if (mapKey || input.Cancel)
                {
                    sectorMap.Hide();
                    input.SetCursorCaptured(restoreCursor);
                    return;
                }
                var flight = network.Snapshot;
                bool helm = network.HasLocalSeat && !flight.Docked;
                if (input.HasMouse)
                {
                    float wheel = input.Wheel;
                    if (wheel != 0f)
                        sectorMap.Zoom(input.Pointer, wheel);
                    if (input.Pan)
                        sectorMap.Pan(input.Delta);
                }
                if (input.ResumeRoute)
                    sectorMap.ResetView();
                if (helm && input.Click &&
                    sectorMap.TryDestination(input.Pointer, out Vector2 destination))
                {
                    hidePointerRoute = false;
                    network.SetDestination(destination, input.Shift);
                }
                sectorMap.Draw(network.Snapshot, helm);
                return;
            }
            if (inventoryKey && !inventory.Open && network.Synced)
            {
                restoreCursor = input.CursorCaptured;
                inventory.Show(network.Snapshot);
                input.SetCursorCaptured(false);
                network.LocalCommand = default;
                return;
            }
            if (inventory.Open)
            {
                inventory.Refresh(network.Snapshot);
                if (canTrade && input.Dock)
                    network.ToggleDock();
                if (input.HasMouse)
                {
                    Vector2 point = input.Pointer;
                    inventory.Scroll(point, input.Wheel);
                    inventory.Pointer(point, input.Click,
                        input.Held, input.Delta);
                }
                if (inventoryKey || input.Cancel ||
                    (input.Click && inventory.CloseHit(input.Pointer)))
                {
                    inventory.Hide();
                    if (!canTrade) input.SetCursorCaptured(restoreCursor);
                }
                return;
            }
            Vector2 axes = input.Axes;
            if (input.HasKeyboard)
            {
                if (input.ToggleCursor)
                {
                    cursorReleased = !cursorReleased;
                    input.ResetLook();
                }
                network.LocalPosition = BridgePoint(player.transform.position);
                if (input.Interact)
                    stations.Interact(network, piloting || gunning);
            }

            if (piloting != network.HasLocalSeat || gunning != network.HasLocalGun)
                SetStation(network.HasLocalSeat, network.HasLocalGun);
            var snapshot = network.Snapshot;
            if (piloting && !sight && input.Jump && TryJump()) return;
            bool canFire = gunning || (piloting && snapshot.Gunner == FlightAuthority.NoPilot);
            if (sight && !canFire)
                SetSight(false);
            if (canFire && input.Sight)
                SetSight(!sight);
            if (input.ChangeView)
            {
                if (piloting)
                {
                    if (!sight)
                    {
                        tacticalView = !tacticalView;
                        PlayerPrefs.SetInt(TacticalViewKey, tacticalView ? 1 : 0);
                    }
                    SetSight(false);
                }
                else if (gunning)
                    SetSight(!sight);
                return;
            }

            bool navigating = piloting && !sight;
            bool wantFreeCursor = cursorReleased || input.FreeCursor;
            bool usePointer = navigating && (tacticalView || wantFreeCursor || input.Shift);
            network.LocalCommand = navigating ? input.ReadPilotCommand(axes, usePointer, snapshot.Docked, lookSensitivity, hull.turnRate) : default;
            if (sight)
                UpdateGunnerControls(wantFreeCursor);
            else if (piloting || gunning)
            {
                bool shouldCapture = !wantFreeCursor && piloting && !tacticalView;
                if (input.CursorCaptured != shouldCapture) input.SetCursorCaptured(shouldCapture);
                UpdatePilotControls(!navigating || usePointer || wantFreeCursor);
            }
            else
            {
                bool walkCapture = !wantFreeCursor;
                if (input.CursorCaptured != walkCapture) input.SetCursorCaptured(walkCapture);
                if (input.CursorCaptured && input.HasMouse)
                    Look(input.Delta * lookSensitivity);
                Vector3 move = player.transform.right * axes.x + player.transform.forward * axes.y;
                player.SimpleMove(Vector3.ClampMagnitude(move, 1f) * walkSpeed);
            }

            network.LocalPosition = BridgePoint(player.transform.position);
            network.LocalHeading = player.transform.localEulerAngles.y;
        }

        private void UpdateGunnerControls(bool freeCursor)
        {
            bool captureSight = !freeCursor;
            if (input.CursorCaptured != captureSight)
                input.SetCursorCaptured(captureSight);

            var state = network.Snapshot;
            if (input.CursorCaptured && input.HasMouse)
            {
                Vector2 look = input.Delta * lookSensitivity;
                gunYaw = Mathf.Repeat(gunYaw + look.x, 360f);
                gunPitch = Mathf.Clamp(gunPitch - look.y, -40f, 70f);
                cameras.UpdateGunCamera(gunPitch, gunYaw, gunViewOffset);
            }
            else if (!input.CursorCaptured && input.HasMouse)
            {
                // При зажатом Alt в режиме прицела позволяем нажимать кнопки HUD и [МЕНЮ].
                UpdatePilotControls(true);
            }
            if (input.NextTarget)
                network.SetWeaponLock(displayedContacts.Next(state.WeaponTargetId));
            if (input.CursorCaptured && input.Click)
            {
                var ray = flightCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
                Vector3 aimPoint = ray.GetPoint(gunRange);
                float bestAlongRay = float.MaxValue;
                var mobs = state.Contacts.Mobs;
                for (int i = 0; i < mobs.Length; i++)
                {
                    ref var mob = ref mobs[i];
                    if (mob.Id == 0) continue;
                    Vector3 center = new Vector3(mob.Position.x, mob.Altitude, mob.Position.y);
                    float along = Vector3.Dot(center - ray.origin, ray.direction);
                    if (along <= 0f || along > gunRange * 1.15f) continue;
                    Vector3 closest = ray.origin + ray.direction * along;
                    float hitR = Mathf.Clamp(along * 0.026f, 0.72f, 1.15f);
                    if ((closest - center).sqrMagnitude <= hitR * hitR && along < bestAlongRay)
                    {
                        bestAlongRay = along;
                        aimPoint = closest;
                    }
                    Vector3 leadCenter = new Vector3(mob.Lead.x, mob.Altitude, mob.Lead.y);
                    float leadAlong = Vector3.Dot(leadCenter - ray.origin, ray.direction);
                    if (leadAlong > 0f && leadAlong <= gunRange * 1.15f)
                    {
                        Vector3 leadClosest = ray.origin + ray.direction * leadAlong;
                        if ((leadClosest - leadCenter).sqrMagnitude <= hitR * hitR && leadAlong < bestAlongRay)
                        {
                            bestAlongRay = leadAlong;
                            aimPoint = leadClosest;
                        }
                    }
                }
                network.FireManual(new Vector2(aimPoint.x, aimPoint.z), aimPoint.y);
            }
            if (input.Fire)
                ToggleFire(state);
            if (gunning && input.AutoRetarget)
                network.SetAutoRetarget(!state.GunAutoRetarget);
        }

        private int DroneOnScreen(Vector2 cursor)
        {
            Camera view = piloting && !sight && !tacticalView ? windowCamera : flightCamera;
            return displayedContacts.Pick(view, patrolPresentation, cursor, droneClickRadius);
        }

        private void UpdatePilotControls(bool allowPointer)
        {
            allowPointer &= input.HasMouse;
            var state = network.Snapshot;
            if (allowPointer)
            {
                float wheel = input.Wheel;
                Vector2 ptr = input.Pointer;
                if (wheel != 0f && !overview.Preview.Contains(ptr))
                {
                    if (overview.ContainsPanel(ptr))
                        overview.Scroll(ptr, wheel);
                    else if (minimap.ContainsMap(ptr))
                        minimap.Zoom(ptr, wheel);
                    else if ((tacticalView || gunning) && !sight)
                    {
                        float notches = Mathf.Abs(wheel) > 10f ? wheel / 120f : wheel;
                        cameras.Scroll(notches);
                    }
                }
            }
            if (allowPointer && input.RightClick)
            {
                int index = overview.PickRail(input.Pointer);
                if (index >= 0)
                    network.ToggleRailRetarget(index);
            }
            if (allowPointer && input.Click)
            {
                Vector2 cursor = input.Pointer;
                if (overview.ManeuverAt(cursor, out bool circle))
                {
                    if (piloting) NavigateSelected(state, circle);
                    return;
                }
                if (overview.PickExtra(cursor, fleetView)) return;
                if (overview.Preview.Contains(cursor) || hintsHud?.Contains(cursor) == true || overview.ContainsModules(cursor))
                    return;
                if (overview.DismissObject(cursor)) return;
                if (overview.OnPeerCard(cursor))
                {
                    fleetView.SelectedId = 0;
                    return;
                }
                int slot = overview.PickRail(cursor);
                if (slot >= 0)
                {
                    if (fleetView.SelectedId != 0) network.FireAtPlayer(fleetView.SelectedId, slot);
                    else if (overview.Inspected == null || state.Rails[slot].Armed) network.ToggleRail(slot);
                    return;
                }
                int contact = overview.Pick(cursor);
                if (contact != 0)
                    SelectContact(displayedContacts.At(contact));
                else if (overview.ContainsPanel(cursor)) return;
                else if (overview.OnFireButton(cursor))
                    ToggleFire(state);
                else if (minimap.TryGetWorldPoint(cursor, out Vector2 point))
                {
                    bool append = piloting && input.Shift;
                    int target = append || (piloting && tacticalView) ? 0 : minimap.DroneAt(cursor);
                    if (target != 0)
                        SelectContact(displayedContacts.At(target));
                    else if (piloting)
                    {
                        hidePointerRoute = false;
                        network.SetDestination(point, append);
                    }
                }
                else
                {
                    var view = piloting && !sight && !tacticalView ? windowCamera : flightCamera;
                    if (fleetView.Pick(view, cursor)) return;
                    int target = DroneOnScreen(cursor);
                    if (target != 0)
                        SelectContact(displayedContacts.At(target));
                    else if ((tacticalView || gunning) && overview.Inspect(sector,flightCamera,cursor))
                    {
                        fleetView.SelectedId = 0;
                        return;
                    }
                    else if (piloting && tacticalView && !state.Docked)
                    {
                        followingPointer = SetPointerCourse(cursor, true);
                        if (followingPointer)
                        {
                            pointerPressedAt = Time.unscaledTime;
                            hidePointerRoute = false;
                        }
                    }
                }
            }
            else if (followingPointer && piloting && tacticalView && !state.Docked && allowPointer &&
                Time.unscaledTime - pointerPressedAt >= PointerHoldDelay)
            {
                hidePointerRoute = true;
                if (Time.unscaledTime >= nextPointerCourseTime)
                {
                    Vector2 cursor = input.Pointer;
                    if (!overview.ContainsPanel(cursor) && overview.PickRail(cursor) < 0 &&
                        overview.Pick(cursor) == 0 && !overview.OnFireButton(cursor) &&
                        !overview.ContainsModules(cursor) && hintsHud?.Contains(cursor) != true &&
                        !minimap.TryGetWorldPoint(cursor, out _))
                        SetPointerCourse(cursor, false);
                }
            }

            // In sight mode the gunner handles keyboard shortcuts, even with a free cursor.
            if (sight || !input.HasKeyboard)
                return;
            if (input.AutoRetarget)
                network.SetAutoRetarget(gunning ? !state.GunAutoRetarget : !state.PilotAutoRetarget);
            if (input.Fire)
                ToggleFire(state);
            if (input.NextTarget)
                SelectContact(displayedContacts.Next(gunning ? state.WeaponTargetId : state.PilotTargetId));
            if (!piloting)
                return;
            if (input.Approach)
                NavigateSelected(state, false);
            if (input.Dock)
                network.ToggleDock();

            if (input.ResumeRoute)
                network.ResumeRoute();
            if (fleetView.SelectedId != 0 || overview.Inspected != null)
            {
                if (input.Orbit)
                {
                    if (state.OrbitActive) network.SetOrbit(false);
                    else NavigateSelected(state, true);
                }
                return;
            }
            if (input.Orbit)
                network.SetOrbit(!state.OrbitActive);
            int preset = input.OrbitPreset;
            if (preset >= 0) network.SetOrbitPreset((byte)preset);
        }

        private bool SetPointerCourse(Vector2 cursor, bool force)
        {
            Ray ray = flightCamera.ScreenPointToRay(cursor);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance))
                return false;

            Vector3 hit = ray.GetPoint(distance);
            Vector2 point = new Vector2(hit.x, hit.z);
            nextPointerCourseTime = Time.unscaledTime + PointerCourseInterval;
            if (force || (point - lastPointerDestination).sqrMagnitude >= .25f)
            {
                network.SetDestination(point, false);
                lastPointerDestination = point;
            }
            return true;
        }

        private void SelectContact(uint target)
        {
            if (target == 0) return;
            overview.ClearInspection();
            fleetView.SelectedId = 0;
            if (gunning)
                network.SetWeaponLock(target);
            else
                network.SelectTarget(target);
        }

        private void NavigateSelected(FlightSnapshot state, bool orbit)
        {
            if (state.Docked) return;
            if (fleetView.SelectedId != 0)
                network.Navigate(NavigationTarget.Player, fleetView.SelectedId, orbit);
            else if (overview.Inspected is { } point)
            {
                if (point.IsStructure) network.Navigate(NavigationTarget.Structure, (uint)sector.points.IndexOf(point), orbit);
            }
            else if (state.PilotTargetId != 0)
                network.Navigate(NavigationTarget.Mob, state.PilotTargetId, orbit);
        }

        private void ToggleFire(FlightSnapshot state)
        {
            if (!gunning && state.Gunner != FlightAuthority.NoPilot) return;
            uint id = fleetView.SelectedId != 0 ? fleetView.SelectedId :
                gunning ? state.WeaponTargetId : state.PilotTargetId;
            bool stop = state.AutoFire;
            if (overview.Inspected == null && id != 0)
                for (int i = 0; i < railguns.Length; i++)
                    if (railguns[i] && (!state.Rails[i].Armed || state.Rails[i].Target != id))
                        stop = false;
            if (stop) network.SetAutoFire(false);
            else if (fleetView.SelectedId != 0) network.FireAtPlayer(id);
            else if (overview.Inspected == null) network.SetAutoFire(true);
        }

        private void SetStation(bool atHelm, bool atGun)
        {
            piloting = atHelm;
            gunning = atGun;
            tacticalView = atHelm && PlayerPrefs.GetInt(TacticalViewKey, 0) != 0;
            SetSight(false);
        }

        private void SetSight(bool enabledSight)
        {
            sight = enabledSight;
            followingPointer = false;
            if (sight)
            {
                cursorReleased = false;
                gunPitch = 9f;
                gunYaw = ship.eulerAngles.y;
            }
            bool active = piloting || gunning;
            gunReticle.SetActive(sight);
            bool exterior = gunning || sight || (piloting && tacticalView);
            if (sight) cameras.UpdateGunCamera(gunPitch, gunYaw, gunViewOffset);
            cameras.SetView(exterior, sight, piloting, pitch, pilotLookDown, gunFieldOfView);
            minimap.Layout((piloting || (gunning && overview.Preview.Expanded)) && !sight, sight);
            minimap.SetMapVisible(active);
            input.ResetLook();
            input.SetCursorCaptured(!cursorReleased && (!active || sight || (piloting && !tacticalView)));
        }

        private void Look(Vector2 delta)
        {
            player.transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            interiorCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
