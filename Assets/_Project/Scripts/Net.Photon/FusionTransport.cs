using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace Escoba.Net.Photon
{
    /// <summary>
    /// <see cref="INetworkTransport"/> sobre Photon Fusion 2 en Shared Mode. No usa objetos de red ni
    /// RPC: envía los mensajes del protocolo como datos fiables dirigidos a un jugador
    /// (<c>SendReliableDataToPlayer</c>), que admiten mensajes de cualquier tamaño. El id de par es el
    /// <c>PlayerId</c> de Fusion. El Master Client de la sesión es el host de la partida y se anuncia a
    /// los demás con un mensaje interno, de modo que <see cref="HostPeerId"/> se actualiza solo cuando
    /// Fusion promueve a otro jugador. Los callbacks de Fusion llegan en el hilo principal.
    /// </summary>
    public sealed class FusionTransport : INetworkTransport, INetworkRunnerCallbacks
    {
        private static readonly ReliableKey GameKey = ReliableKey.FromInts(0x45534301, 0, 0, 1);
        private static readonly ReliableKey HostAnnounceKey = ReliableKey.FromInts(0x45534301, 0, 0, 2);

        private readonly NetworkRunner _runner;
        private readonly Dictionary<int, PlayerRef> _players = new Dictionary<int, PlayerRef>();

        public FusionTransport(NetworkRunner runner)
        {
            _runner = runner != null ? runner : throw new ArgumentNullException(nameof(runner));
            _runner.AddCallbacks(this);
            foreach (PlayerRef player in _runner.ActivePlayers)
            {
                _players[player.PlayerId] = player;
            }

            RefreshHost();
        }

        /// <inheritdoc />
        public int LocalPeerId => _runner.LocalPlayer.PlayerId;

        /// <summary>Par del host (Master Client de la sesión); -1 mientras no se conozca.</summary>
        public int HostPeerId { get; private set; } = -1;

        /// <summary>Este dispositivo es el Master Client.</summary>
        public bool IsHost => _runner.IsSharedModeMasterClient;

        /// <summary>Pares conectados, sin contar este dispositivo.</summary>
        public IEnumerable<int> RemotePeerIds
        {
            get
            {
                foreach (int id in _players.Keys)
                {
                    if (id != LocalPeerId)
                    {
                        yield return id;
                    }
                }
            }
        }

        /// <inheritdoc />
        public event Action<int, byte[]> MessageReceived;

        /// <inheritdoc />
        public event Action<int> PeerDisconnected;

        /// <summary>Se ha unido un par a la sesión.</summary>
        public event Action<int> PeerJoined;

        /// <summary>Cambia el host de la sesión (se conoce por primera vez o Fusion promueve a otro jugador).</summary>
        public event Action<int> HostChanged;

        /// <inheritdoc />
        public void Send(int peerId, byte[] payload)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            if (!_players.TryGetValue(peerId, out PlayerRef player))
            {
                Debug.LogWarning($"[Escoba.Net] Mensaje descartado: el par {peerId} no está en la sesión.");
                return;
            }

            _runner.SendReliableDataToPlayer(player, GameKey, payload);
        }

        /// <summary>Deja de escuchar al runner (al cerrar la partida).</summary>
        public void Detach()
        {
            _runner.RemoveCallbacks(this);
        }

        /// <summary>Si este dispositivo es el Master Client, se anuncia como host a los demás.</summary>
        public void RefreshHost()
        {
            if (!_runner.IsRunning || !_runner.IsSharedModeMasterClient)
            {
                return;
            }

            bool changed = HostPeerId != LocalPeerId;
            HostPeerId = LocalPeerId;
            foreach (KeyValuePair<int, PlayerRef> entry in _players)
            {
                if (entry.Key != LocalPeerId)
                {
                    _runner.SendReliableDataToPlayer(entry.Value, HostAnnounceKey, new byte[] { 1 });
                }
            }

            if (changed)
            {
                HostChanged?.Invoke(HostPeerId);
            }
        }

        // ---- INetworkRunnerCallbacks ----

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            _players[player.PlayerId] = player;
            if (player != runner.LocalPlayer)
            {
                PeerJoined?.Invoke(player.PlayerId);
            }

            RefreshHost();
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            _players.Remove(player.PlayerId);
            PeerDisconnected?.Invoke(player.PlayerId);
            if (player.PlayerId == HostPeerId)
            {
                HostPeerId = -1;
            }

            RefreshHost(); // Si ahora somos el Master Client, lo anunciamos.
        }

        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data)
        {
            if (key.Equals(GameKey))
            {
                MessageReceived?.Invoke(player.PlayerId, data.ToArray());
            }
            else if (key.Equals(HostAnnounceKey) && HostPeerId != player.PlayerId)
            {
                HostPeerId = player.PlayerId;
                HostChanged?.Invoke(HostPeerId);
            }
        }

        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress)
        {
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
        }

        public void OnConnectedToServer(NetworkRunner runner)
        {
        }

        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
        }

        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
        {
        }

        // La interfaz de Fusion aún exige este callback aunque su tipo está marcado como obsoleto.
#pragma warning disable CS0618
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message)
        {
        }
#pragma warning restore CS0618

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
        }

        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input)
        {
        }

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
        }

        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data)
        {
        }

        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken)
        {
        }

        public void OnSceneLoadDone(NetworkRunner runner)
        {
        }

        public void OnSceneLoadStart(NetworkRunner runner)
        {
        }

        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player)
        {
        }

        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player)
        {
        }
    }
}
