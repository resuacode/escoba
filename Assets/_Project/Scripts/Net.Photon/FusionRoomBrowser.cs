using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;

namespace Escoba.Net.Photon
{
    /// <summary>
    /// Listado de salas abiertas: se conecta al lobby de sesiones de Photon (modo Shared) y avisa cada vez
    /// que Photon envía una lista nueva. Solo muestra salas de Escoba abiertas, con plazas libres y con los
    /// datos de <see cref="FusionRoomProperties"/>. Usa su propio runner: hay que cerrarlo con
    /// <see cref="Close"/> antes de entrar en una sala.
    /// </summary>
    public sealed class FusionRoomBrowser : FusionCallbacksBase
    {
        private readonly NetworkRunner _runner;
        private readonly GameObject _owner;
        private bool _closed;

        private FusionRoomBrowser(GameObject owner, NetworkRunner runner)
        {
            _owner = owner;
            _runner = runner;
        }

        /// <summary>Salas abiertas con plazas libres, las más llenas primero.</summary>
        public IReadOnlyList<RoomInfo> Rooms { get; private set; } = Array.Empty<RoomInfo>();

        /// <summary>Photon ha enviado una lista de salas nueva.</summary>
        public event Action Changed;

        /// <summary>Se conecta al lobby. Si falla, el navegador devuelto ya está cerrado y <see cref="Error"/> dice por qué.</summary>
        public static async Task<FusionRoomBrowser> OpenAsync(GameObject owner)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            if (!HasAppId())
            {
                // Sin App ID (checkout limpio, tests de CI) conectar solo genera errores de Photon: no hay listado.
                var offline = new FusionRoomBrowser(owner, null) { Error = "Sin App ID de Photon" };
                offline.Close();
                return offline;
            }

            NetworkRunner runner = owner.AddComponent<NetworkRunner>();
            runner.ProvideInput = false;
            var browser = new FusionRoomBrowser(owner, runner);
            runner.AddCallbacks(browser);
            StartGameResult result = await runner.JoinSessionLobby(SessionLobby.Shared);
            if (!result.Ok)
            {
                browser.Error = $"{result.ShutdownReason}: {result.ErrorMessage}";
                browser.Close();
                return browser;
            }

            return browser;
        }

        private static bool HasAppId()
        {
            return global::Fusion.Photon.Realtime.PhotonAppSettings.TryGetGlobal(out var settings)
                   && !string.IsNullOrEmpty(settings.AppSettings.AppIdFusion);
        }

        /// <summary>Motivo del fallo al conectar; null si todo fue bien.</summary>
        public string Error { get; private set; }

        /// <summary>Deja de escuchar, cierra el runner y destruye su objeto.</summary>
        public void Close()
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            Changed = null;
            if (_runner != null)
            {
                _runner.RemoveCallbacks(this);
                _ = _runner.Shutdown();
            }

            if (_owner != null)
            {
                UnityEngine.Object.Destroy(_owner);
            }
        }

        public override void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
            if (_closed)
            {
                return;
            }

            var rooms = new List<RoomInfo>();
            if (sessionList != null)
            {
                foreach (SessionInfo session in sessionList)
                {
                    RoomInfo room = FusionRoomProperties.TryParse(session);
                    if (room != null && room.HasFreeSeat)
                    {
                        rooms.Add(room);
                    }
                }
            }

            rooms.Sort((a, b) =>
            {
                int byPlayers = b.Players.CompareTo(a.Players);
                return byPlayers != 0 ? byPlayers : string.CompareOrdinal(a.Code, b.Code);
            });
            Rooms = rooms;
            Changed?.Invoke();
        }
    }
}
