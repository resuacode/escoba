using System;
using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Sala de espera en un cliente: pide plaza al host, muestra quién hay y recibe el arranque de la
    /// partida. Lógica pura sobre un <see cref="INetworkTransport"/>.
    /// </summary>
    public sealed class LobbyClient
    {
        private readonly INetworkTransport _transport;
        private readonly string _name;
        private readonly int _rating;
        private readonly string _playerId;

        public LobbyClient(INetworkTransport transport, int hostPeerId, string name, int rating = EloCalculator.InitialRating,
            string playerId = "")
        {
            _playerId = playerId ?? string.Empty;
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            HostPeerId = hostPeerId;
            _rating = rating;
            _name = PlayerNameRules.Sanitize(name) ?? string.Empty;
            _transport.MessageReceived += OnMessageReceived;
            _transport.PeerDisconnected += OnPeerDisconnected;
            _transport.ConnectionLost += OnConnectionLost;
        }

        /// <summary>Par del host.</summary>
        public int HostPeerId { get; }

        /// <summary>Jugadores presentes, en orden de asiento (vacía hasta recibir el primer estado).</summary>
        public IReadOnlyList<string> Names { get; private set; } = Array.Empty<string>();

        /// <summary>ELO declarado de los jugadores presentes, en el mismo orden que <see cref="Names"/>.</summary>
        public IReadOnlyList<int> Ratings { get; private set; } = Array.Empty<int>();

        /// <summary>Identificador anónimo de los jugadores presentes (vacío si no lo enviaron), en el orden de <see cref="Names"/>.</summary>
        public IReadOnlyList<string> PlayerIds { get; private set; } = Array.Empty<string>();

        /// <summary>Asientos de la sala (0 hasta recibir el primer estado).</summary>
        public int Capacity { get; private set; }

        /// <summary>Partida por parejas.</summary>
        public bool Teams { get; private set; }

        /// <summary>Índice del preset de reglas.</summary>
        public int PresetIndex { get; private set; }

        /// <summary>Asiento asignado (-1 hasta recibir el primer estado).</summary>
        public int Seat { get; private set; } = -1;

        /// <summary>El host ha admitido al jugador y la lista de la sala se ha actualizado.</summary>
        public event Action Updated;

        /// <summary>El host no admite al jugador.</summary>
        public event Action<LobbyError> Rejected;

        /// <summary>La partida empieza.</summary>
        public event Action<LobbyStartInfo> Started;

        /// <summary>El host se ha desconectado: la sala se ha cerrado.</summary>
        public event Action HostLeft;

        /// <summary>Pide plaza en la sala.</summary>
        public void Join()
        {
            _transport.Send(HostPeerId, NetCodec.Serialize(new LobbyHelloMessage(_name, _rating, _playerId)));
        }

        /// <summary>Deja de escuchar al transporte.</summary>
        public void Detach()
        {
            _transport.MessageReceived -= OnMessageReceived;
            _transport.PeerDisconnected -= OnPeerDisconnected;
            _transport.ConnectionLost -= OnConnectionLost;
        }

        private void OnMessageReceived(int fromPeer, byte[] payload)
        {
            if (fromPeer != HostPeerId)
            {
                return;
            }

            NetMessage message;
            try
            {
                message = NetCodec.Deserialize(payload);
            }
            catch (NetProtocolException)
            {
                return;
            }

            switch (message)
            {
                case LobbyStateMessage state:
                    Capacity = state.Capacity;
                    Teams = state.Teams;
                    PresetIndex = state.PresetIndex;
                    Seat = state.YourSeat;
                    Names = state.Names;
                    Ratings = state.Ratings;
                    PlayerIds = state.PlayerIds;
                    Updated?.Invoke();
                    break;
                case LobbyRejectedMessage rejected:
                    Rejected?.Invoke(rejected.Error);
                    break;
                case LobbyStartMessage start:
                    Started?.Invoke(new LobbyStartInfo(start.Capacity, start.Teams, start.PresetIndex, start.YourSeat,
                        start.IsHuman, start.Names, new Dictionary<int, int>(), start.Ratings, start.PlayerIds));
                    break;
            }
        }

        private void OnConnectionLost() => HostLeft?.Invoke();

        private void OnPeerDisconnected(int peerId)
        {
            if (peerId == HostPeerId)
            {
                HostLeft?.Invoke();
            }
        }
    }
}
