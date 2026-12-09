using System;
using System.Collections.Generic;
using System.Linq;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Sala de espera en el host (Master Client): admite jugadores por orden de llegada hasta llenar la
    /// sala, mantiene a todos informados de quién hay y, al empezar, asigna los asientos (el host el 0,
    /// los demás por orden de llegada; los asientos sobrantes los juegan bots del host). Es lógica pura:
    /// el transporte (Photon o memoria) se le inyecta.
    /// </summary>
    public sealed class LobbyHost
    {
        private readonly INetworkTransport _transport;
        private readonly List<Member> _members = new List<Member>();
        private readonly Func<string, bool> _isBanned;
        private bool _started;

        /// <param name="isBanned">Indica si un identificador de jugador está baneado (null = nadie lo está).</param>
        public LobbyHost(INetworkTransport transport, int capacity, bool teams, int presetIndex, string hostName,
            int hostRating = EloCalculator.InitialRating, string hostPlayerId = "", Func<string, bool> isBanned = null)
        {
            _isBanned = isBanned;
            if (capacity < 2 || capacity > 4)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "La sala admite de 2 a 4 jugadores.");
            }

            if (teams && capacity != 4)
            {
                throw new ArgumentException("Las parejas solo son posibles con 4 jugadores.", nameof(teams));
            }

            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            Capacity = capacity;
            Teams = teams;
            PresetIndex = presetIndex;
            _members.Add(new Member(transport.LocalPeerId, PlayerNameRules.Sanitize(hostName) ?? string.Empty,
                EloCalculator.Clamp(hostRating), Escoba.Core.PlayerIds.Sanitize(hostPlayerId)));
            _transport.MessageReceived += OnMessageReceived;
            _transport.PeerDisconnected += OnPeerDisconnected;
        }

        /// <summary>Asientos de la sala.</summary>
        public int Capacity { get; }

        /// <summary>Partida por parejas.</summary>
        public bool Teams { get; }

        /// <summary>Índice del preset de reglas.</summary>
        public int PresetIndex { get; }

        /// <summary>Jugadores humanos presentes (incluido el host), en orden de asiento.</summary>
        public IReadOnlyList<string> Names => _members.Select(m => m.Name).ToArray();

        /// <summary>ELO declarado de los humanos presentes, en el mismo orden que <see cref="Names"/>.</summary>
        public IReadOnlyList<int> Ratings => _members.Select(m => m.Rating).ToArray();

        /// <summary>Identificador anónimo de los humanos presentes (vacío si no lo enviaron), en el orden de <see cref="Names"/>.</summary>
        public IReadOnlyList<string> PlayerIds => _members.Select(m => m.PlayerId).ToArray();

        /// <summary>Número de humanos presentes.</summary>
        public int HumanCount => _members.Count;

        /// <summary>Se puede empezar: hace falta al menos otro jugador además del host.</summary>
        public bool CanStart => !_started && _members.Count >= 2;

        /// <summary>Cambia la lista de jugadores.</summary>
        public event Action MembersChanged;

        /// <summary>
        /// Sustituye el nivel declarado por un jugador por el verificado (el del backend de ranking). Si cambia,
        /// avisa a los clientes. Devuelve false si no hay nadie con ese identificador en la sala.
        /// </summary>
        public bool SetVerifiedRating(string playerId, int rating)
        {
            int clamped = EloCalculator.Clamp(rating);
            for (int i = 0; i < _members.Count; i++)
            {
                Member m = _members[i];
                if (m.PlayerId.Length == 0 || m.PlayerId != playerId)
                {
                    continue;
                }

                if (m.Rating != clamped)
                {
                    _members[i] = new Member(m.PeerId, m.Name, clamped, m.PlayerId);
                    Changed();
                }

                return true;
            }

            return false;
        }

        /// <summary>Envía el estado actual a todos los clientes (al abrir la sala o si cambian los ajustes).</summary>
        public void Broadcast()
        {
            for (int i = 1; i < _members.Count; i++)
            {
                SendState(_members[i], i);
            }
        }

        /// <summary>
        /// Cierra la sala y reparte los asientos. Devuelve los datos de arranque del host y avisa a cada
        /// cliente con el suyo. Lanza <see cref="InvalidOperationException"/> si aún no se puede empezar.
        /// </summary>
        public LobbyStartInfo Start()
        {
            if (!CanStart)
            {
                throw new InvalidOperationException("Hace falta al menos otro jugador para empezar.");
            }

            _started = true;
            var isHuman = new bool[Capacity];
            var names = new string[Capacity];
            var ratings = new int[Capacity];
            var playerIds = new string[Capacity];
            var remoteSeats = new Dictionary<int, int>();
            for (int seat = 0; seat < Capacity; seat++)
            {
                if (seat < _members.Count)
                {
                    isHuman[seat] = true;
                    names[seat] = _members[seat].Name;
                    ratings[seat] = _members[seat].Rating;
                    playerIds[seat] = _members[seat].PlayerId;
                    if (seat > 0)
                    {
                        remoteSeats[_members[seat].PeerId] = seat;
                    }
                }
                else
                {
                    names[seat] = string.Empty;
                    ratings[seat] = EloCalculator.InitialRating;
                    playerIds[seat] = string.Empty;
                }
            }

            for (int seat = 1; seat < _members.Count; seat++)
            {
                Send(_members[seat].PeerId,
                    new LobbyStartMessage(Capacity, Teams, PresetIndex, seat, isHuman, names, ratings, playerIds));
            }

            return new LobbyStartInfo(Capacity, Teams, PresetIndex, 0, isHuman, names, remoteSeats, ratings, playerIds);
        }

        /// <summary>Deja de escuchar al transporte (al salir de la sala o al pasar a la partida).</summary>
        public void Detach()
        {
            _transport.MessageReceived -= OnMessageReceived;
            _transport.PeerDisconnected -= OnPeerDisconnected;
        }

        private void OnMessageReceived(int fromPeer, byte[] payload)
        {
            NetMessage message;
            try
            {
                message = NetCodec.Deserialize(payload);
            }
            catch (NetProtocolException)
            {
                return;
            }

            if (!(message is LobbyHelloMessage hello))
            {
                return;
            }

            if (_started)
            {
                Send(fromPeer, new LobbyRejectedMessage(LobbyError.AlreadyStarted));
                return;
            }

            string helloId = Escoba.Core.PlayerIds.Sanitize(hello.PlayerId);
            if (helloId.Length > 0 && _isBanned != null && _isBanned(helloId))
            {
                Send(fromPeer, new LobbyRejectedMessage(LobbyError.Banned));
                return;
            }

            int index = _members.FindIndex(m => m.PeerId == fromPeer);
            if (index >= 0)
            {
                _members[index] = new Member(fromPeer, hello.Name, hello.Rating, hello.PlayerId); // Repite el saludo: se actualiza.
            }
            else if (_members.Count >= Capacity)
            {
                Send(fromPeer, new LobbyRejectedMessage(LobbyError.RoomFull));
                return;
            }
            else
            {
                _members.Add(new Member(fromPeer, hello.Name, hello.Rating, hello.PlayerId));
            }

            Changed();
        }

        private void OnPeerDisconnected(int peerId)
        {
            if (_started)
            {
                return; // Una vez empezada, el abandono lo gestiona la partida (bot de sustitución).
            }

            int index = _members.FindIndex(m => m.PeerId == peerId);
            if (index > 0)
            {
                _members.RemoveAt(index);
                Changed();
            }
        }

        private void Changed()
        {
            Broadcast();
            MembersChanged?.Invoke();
        }

        private void SendState(Member member, int seat)
        {
            Send(member.PeerId, new LobbyStateMessage(Capacity, Teams, PresetIndex, seat, Names, Ratings, PlayerIds));
        }

        private void Send(int peerId, NetMessage message) => _transport.Send(peerId, NetCodec.Serialize(message));

        private readonly struct Member
        {
            public Member(int peerId, string name, int rating, string playerId)
            {
                PeerId = peerId;
                Name = name ?? string.Empty;
                Rating = rating;
                PlayerId = playerId ?? string.Empty;
            }

            public string PlayerId { get; }

            public int Rating { get; }

            public int PeerId { get; }

            public string Name { get; }
        }
    }
}
