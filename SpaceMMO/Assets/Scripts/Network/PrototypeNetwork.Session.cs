using UnityEngine;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace SpaceMMO
{
    public sealed partial class PrototypeNetwork
    {
        internal bool StartSession(bool host, bool crew = false)
        {
            if (manager.IsListening || manager.ShutdownInProgress)
                return false;

            failure = null;
            ShowConnectionError = false;
            if (!GameTransport.Configure(GetComponent<UnityTransport>(), host, dedicated, address,
                port, listenAddress, ServerPort, out requireLogin))
            {
                Status = "Connection failed";
                ShowConnectionError = true;
                return false;
            }
            if (dedicated)
            {
                var path = System.Environment.GetEnvironmentVariable("SPACE_WORLD_FILE");
                if (string.IsNullOrEmpty(path) && requireLogin)
                    path = System.IO.Path.Combine(Application.persistentDataPath, "Server", "world.json");
                if (!string.IsNullOrEmpty(path))
                {
                    try { Sectors.OpenWorld(path); }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"SpaceMMO: cannot open world {path}. Startup aborted: {e}");
                        return false;
                    }
                    if (requireLogin) PilotService.OpenSaves(path);
                    stopSignal = path + ".stop";
                }
            }
            authority.Release(authority.HostPlayerId);
            lastSequence = 0;
            receivedSector = null;
            nextSend = Time.unscaledTime;
            hasSnapshot = false;
            received = new FlightSnapshot { Waypoints = new Vector2[ShipSimulation.MaxWaypoints], CargoSlots = new byte[CargoConfig.MaxSlots], Items = new ushort[CargoConfig.MaxSlots], Weapons = new ushort[authority.Combat.SlotCount], Owned = new bool[hulls.Length], Contacts = new SectorContacts(new MobState[authority.Contacts.Mobs.Length]), Rails = new RailState[authority.Combat.Rails.Length], Captain = FlightAuthority.NoPilot, Pilot = FlightAuthority.NoPilot, Gunner = FlightAuthority.NoPilot };
            authority.Profile?.Flush(authority);
            var payload = new byte[Ticket == System.Guid.Empty ? 18 : 19];
            payload[0] = authority.HullIndex;
            payload[1] = (byte)(crew ? 1 : 0);
            if (Ticket == System.Guid.Empty) authority.Profile?.Key.ToByteArray().CopyTo(payload, 2);
            else
            {
                Ticket.ToByteArray().CopyTo(payload, 2);
                payload[18] = 1;
                Ticket = System.Guid.Empty;
            }
            manager.NetworkConfig.ConnectionData = payload;
            if (host && !dedicated) fleet.AddHost(authority.HullIndex);
            if (!(host ? (dedicated ? manager.StartServer() : manager.StartHost()) : manager.StartClient()))
            {
                fleet.Clear();
                Status = "Connection failed";
                ShowConnectionError = true;
                return false;
            }

            Status = host ? "Host - waiting for crew" : "Connecting...";
            var messages = manager.CustomMessagingManager;
            if (host)
            {
                messages.RegisterNamedMessageHandler(CrewMessage, ReadCrew);
                messages.RegisterNamedMessageHandler(ActionMessage, ReadAction);
            }
            else
                messages.RegisterNamedMessageHandler(SnapshotMessage, ReadSnapshot);
#if DEVELOPMENT_BUILD
            if (Application.isBatchMode && !dedicated && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-spaceRouteTest") >= 0)
                StartCoroutine(SectorTravelCheck.Run(this,fleet,host,crew));
            else if (!host && Application.isBatchMode && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-spaceProbe") >= 0)
                StartCoroutine(Probe(crew));
#endif
            return true;
        }

        internal void FlushProfiles()
        {
            if (fleet == null) return;
            foreach (var actor in fleet.Ships) actor.Profile?.Flush(actor,true);
            if (!IsRemoteClient && !manager.IsHost) authority?.Profile?.Flush(authority,true);
        }

        internal void StopSession()
        {
            if (manager == null || !manager.IsListening)
                return;
            fleet?.Clear();
            PeerCount = 0;
            hasSnapshot = false;
            Status = "Solo";
            manager.Shutdown();
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            var data = request.Payload;
            if (requireLogin)
            {
                response.CreatePlayerObject = false;
                response.Approved = false;
                if (data == null || data.Length != 19 || data[18] != 1 || data[0] >= hulls.Length || data[1] != 0)
                {
                    response.Reason = "Войдите через аккаунт";
                    return;
                }
                response.Pending = true;
                StartCoroutine(ApproveTicket(request.ClientNetworkId, data, response));
                return;
            }
            response.Approved = request.ClientNetworkId == NetworkManager.ServerClientId ||
                (data != null && data.Length == 18 && data[0] < hulls.Length && data[1] <= 1 &&
                 Join(request.ClientNetworkId, data, response));
            response.CreatePlayerObject = false;
            if (!response.Approved && string.IsNullOrEmpty(response.Reason))
                response.Reason = "Нет места или несовместимая версия";
        }

        private System.Collections.IEnumerator ApproveTicket(ulong id, byte[] payload, NetworkManager.ConnectionApprovalResponse response)
        {
            var job = PilotService.Redeem(new System.Guid(new System.ReadOnlySpan<byte>(payload, 2, 16)));
            while (!job.IsCompleted) yield return null;
            try
            {
                if (!manager.IsServer) response.Reason = "Сервер остановлен";
                else if (job.IsFaulted || job.IsCanceled)
                {
                    response.Reason = job.Exception?.GetBaseException() is PilotService.ServiceException
                        ? "Войдите в аккаунт заново" : "Сервис аккаунтов недоступен";
                }
                else
                {
                    response.Approved = Join(id, payload, response, job.Result);
                    if (!response.Approved && string.IsNullOrEmpty(response.Reason)) response.Reason = "Сервер заполнен";
                }
            }
            finally { response.Pending = false; }

        }

        private bool Join(ulong id, byte[] payload, NetworkManager.ConnectionApprovalResponse response,
            PilotService.Record record = null)
        {
            if (payload[1] == 1) return fleet.Connect(id, payload[0], true);
            var key = record == null ? new System.Guid(new System.ReadOnlySpan<byte>(payload, 2, 16)) : System.Guid.Parse(record.id);
            if (key == System.Guid.Empty) return false;
            foreach (var active in fleet.Ships)
                if (active.Profile?.Key == key)
                {
                    response.Reason = "Этот профиль уже в игре";
                    return false;
                }
            try
            {
                if (record != null && !PilotService.CanJoin(key, record.revision))
                {
                    response.Reason = "Идёт сохранение. Повторите вход";
                    return false;
                }
                var profile = record == null ? PilotProfile.Load(key, authority.Cargo.Goods, server:true)
                    : PilotProfile.FromServer(record, authority.Cargo.Goods);
                if (!profile.Owns(hulls[payload[0]]))
                {
                    response.Reason = "Корабль не куплен на сервере";
                    return false;
                }
                if (!fleet.Connect(id, payload[0], false)) return false;
                var actor = fleet.Clients[id].Ship;
                actor.LoadProfile(profile);
                actor.Nickname = record?.nickname ?? $"Pilot {actor.ShipId}";
                profile.RestoreLocation(actor, Sectors);
                profile.Flush(actor,true);
                return true;
            }
            catch (System.Exception e)
            {
                fleet.Disconnect(id);
                Debug.LogError(e.Message);
                return false;
            }
        }

        private void Connected(ulong id)
        {
            if (id == NetworkManager.ServerClientId) return;
            Status = manager.IsServer ? (HasOther ? "Host - crew aboard" : "Host - waiting for crew") : (hasSnapshot ? "Connected" : "Connected - syncing");
            if (dedicated) Debug.Log($"SpaceMMO: ships={fleet.Ships.Count} sector={fleet.Clients[id].Ship.Layout.name}");
            Debug.Log($"SpaceMMO: {Status} ({id})");
        }

        private void Disconnected(ulong id)
        {
            if (manager.IsServer)
            {
                fleet.Disconnect(id);
                if (!HasOther) Status = "Host - waiting for crew";
            }
            else
            {
                if (authority.Profile != null && !dedicated && !manager.IsHost)
                    authority.LoadProfile(PilotProfile.Load(authority.Profile.Key, authority.Cargo.Goods));
                PeerCount = 0;
                hasSnapshot = false;
                received.Pilot = FlightAuthority.NoPilot;
                if (Status != "Solo" && !ShowConnectionError)
                {
                    failure = !string.IsNullOrEmpty(manager.DisconnectReason) ? manager.DisconnectReason :
                        Status == "Connecting..." ? "Нет ответа. Проверьте IP и порт" : "Соединение прервано";
                    Status = "Disconnected";
                    ShowConnectionError = true;
                    Debug.LogWarning($"SpaceMMO: {failure}");
                }
            }
        }
    }
}
