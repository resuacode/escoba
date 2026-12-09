using System;
using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Lado autoridad de una partida online (en Photon Shared Mode, el Master Client). No ejecuta
    /// el bucle de partida: lo hace quien tiene el <see cref="GameEngine"/> (el mismo bucle que PvE
    /// y hot-seat) y usa esta sesión para tres cosas: conectar asientos remotos
    /// (<see cref="AddRemote"/>), publicar los eventos de cada jugada filtrados por jugador
    /// (<see cref="Publish"/>) y recibir las jugadas remotas, que se validan aquí antes de llegar al
    /// <see cref="RemoteController"/> del asiento. A cada cliente solo se le envía lo que su asiento
    /// puede ver: nunca manos ajenas ni el orden del mazo.
    /// </summary>
    public sealed class HostSession
    {
        private readonly GameEngine _engine;
        private readonly INetworkTransport _transport;
        private readonly Dictionary<int, int> _seatOfPeer = new Dictionary<int, int>();
        private readonly Dictionary<int, RemoteController> _controllerOfSeat = new Dictionary<int, RemoteController>();
        private readonly Dictionary<int, int> _peerOfSeat = new Dictionary<int, int>();
        private readonly HashSet<int> _ready = new HashSet<int>();
        private readonly HashSet<int> _rematch = new HashSet<int>();

        public HostSession(GameEngine engine, INetworkTransport transport)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _transport.MessageReceived += OnMessageReceived;
            _transport.PeerDisconnected += OnPeerDisconnected;
        }

        /// <summary>
        /// Un jugador remoto se ha desconectado y su asiento queda vacante (asiento). Los demás clientes
        /// reciben antes el aviso de abandono; quien tiene el motor decide qué hacer con la partida.
        /// </summary>
        public event Action<int> SeatVacated;

        /// <summary>Un jugador remoto quiere la revancha (asiento).</summary>
        public event Action<int> RematchRequested;

        /// <summary>Un jugador remoto ha avisado de que su escena de partida está lista (asiento).</summary>
        public event Action<int> RemoteReady;

        /// <summary>Todos los asientos remotos han avisado de que están listos para recibir la partida.</summary>
        public bool AllRemotesReady => _ready.Count == _peerOfSeat.Count;

        /// <summary>Todos los jugadores remotos conectados quieren la revancha (y hay al menos uno).</summary>
        public bool AllRemotesWantRematch => _seatOfPeer.Count > 0 && _rematch.Count == _seatOfPeer.Count;

        /// <summary>Deja de escuchar al transporte (al salir de la partida o repetirla).</summary>
        public void Detach()
        {
            _transport.MessageReceived -= OnMessageReceived;
            _transport.PeerDisconnected -= OnPeerDisconnected;
        }

        /// <summary>Envía a los clientes el compromiso con la semilla (antes de repartir).</summary>
        public void SendCommitment(byte[] commitment) => Broadcast(new AuditCommitMessage(commitment));

        /// <summary>Revela a los clientes la semilla y las jugadas (al terminar la partida) para que la verifiquen.</summary>
        public void SendReveal(AuditRevealMessage reveal) => Broadcast(reveal);

        private void Broadcast(NetMessage message)
        {
            byte[] payload = NetCodec.Serialize(message);
            foreach (int peer in _seatOfPeer.Keys)
            {
                _transport.Send(peer, payload);
            }
        }

        /// <summary>Avisa a los clientes de que empieza la revancha.</summary>
        public void StartRematch()
        {
            byte[] notice = NetCodec.Serialize(new RematchStartMessage());
            foreach (int peer in _seatOfPeer.Keys)
            {
                _transport.Send(peer, notice);
            }
        }

        /// <summary>
        /// Echa a un jugador remoto de la partida (inactividad): se le avisa a él y a los demás, y se da el
        /// asiento por vacante como si se hubiera desconectado.
        /// </summary>
        public void Abandon(int seat)
        {
            if (_peerOfSeat.TryGetValue(seat, out int peer))
            {
                _transport.Send(peer, NetCodec.Serialize(new AbandonedMessage(seat)));
                OnPeerDisconnected(peer);
            }
        }

        /// <summary>Indica si el jugador remoto de un asiento ya está listo.</summary>
        public bool IsReady(int seat) => _ready.Contains(seat);

        /// <summary>Mensajes recibidos que no se han podido interpretar (diagnóstico y tests).</summary>
        public int MalformedCount { get; private set; }

        /// <summary>Jugadas remotas rechazadas (diagnóstico y tests).</summary>
        public int RejectedCount { get; private set; }

        /// <summary>Asigna un asiento a un par remoto y le envía su asiento y su vista actual.</summary>
        public RemoteController AddRemote(int peerId, int seat)
        {
            if (seat < 0 || seat >= _engine.State.PlayerCount)
            {
                throw new ArgumentOutOfRangeException(nameof(seat), seat, "Asiento no válido.");
            }

            if (_peerOfSeat.ContainsKey(seat) || _seatOfPeer.ContainsKey(peerId))
            {
                throw new InvalidOperationException("El asiento o el par ya están asignados.");
            }

            var controller = new RemoteController(seat, c => _engine.Validate(c).IsValid);
            _seatOfPeer[peerId] = seat;
            _peerOfSeat[seat] = peerId;
            _controllerOfSeat[seat] = controller;
            Send(peerId, new SeatAssignedMessage(seat));
            return controller;
        }

        /// <summary>Reenvía la vista actual a un par (reconexión o resincronización), sin eventos.</summary>
        public void Resync(int peerId)
        {
            if (!_seatOfPeer.TryGetValue(peerId, out int seat))
            {
                return;
            }

            Send(peerId, new SeatAssignedMessage(seat));
            Send(peerId, new UpdateMessage(Array.Empty<GameEvent>(), _engine.GetView(seat)));
        }

        /// <summary>
        /// Envía a cada cliente los eventos que puede ver y su vista tras aplicarlos. Llamar tras cada
        /// <c>engine.Apply</c> (y tras <c>StartGame</c>) con la lista de eventos devuelta.
        /// </summary>
        public void Publish(IReadOnlyList<GameEvent> events)
        {
            if (events == null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            foreach (KeyValuePair<int, int> entry in _peerOfSeat)
            {
                int seat = entry.Key;
                List<GameEvent> visible = EventFilter.VisibleTo(events, seat);
                Send(entry.Value, new UpdateMessage(visible, _engine.GetView(seat)));
            }
        }

        private void OnMessageReceived(int fromPeer, byte[] payload)
        {
            if (!_seatOfPeer.TryGetValue(fromPeer, out int seat))
            {
                return; // Par sin asiento: se ignora.
            }

            NetMessage message;
            try
            {
                message = NetCodec.Deserialize(payload);
            }
            catch (NetProtocolException)
            {
                MalformedCount++;
                return;
            }

            if (message is LobbyHelloMessage)
            {
                return; // Mensajes de la sala de espera: los atiende LobbyHost.
            }

            if (message is RematchMessage)
            {
                if (_rematch.Add(seat))
                {
                    RematchRequested?.Invoke(seat);
                }

                return;
            }

            if (message is ReadyMessage)
            {
                // El cliente repite el aviso hasta recibir su asiento, así que se responde siempre.
                Send(fromPeer, new SeatAssignedMessage(seat));
                if (_ready.Add(seat))
                {
                    RemoteReady?.Invoke(seat);
                }

                return;
            }

            if (!(message is PlayCardMessage play))
            {
                MalformedCount++;
                return;
            }

            PlayCardCommand command = play.Command;
            if (command.Seat != seat)
            {
                Reject(fromPeer, CommandError.InvalidSeat);
                return;
            }

            // El motor está siempre al día (el host aplica antes de publicar), así que su validación
            // sirve aunque el host aún no haya pedido la jugada a este asiento.
            CommandValidation validation = _engine.Validate(command);
            if (!validation.IsValid)
            {
                Reject(fromPeer, validation.Error);
                return;
            }

            _controllerOfSeat[seat].Deliver(command);
        }

        private void OnPeerDisconnected(int peerId)
        {
            if (_seatOfPeer.TryGetValue(peerId, out int seat))
            {
                _seatOfPeer.Remove(peerId);
                _peerOfSeat.Remove(seat); // La partida puede seguir con un bot: no se le envía nada más.
                _ready.Remove(seat);
                _rematch.Remove(seat);
                byte[] notice = NetCodec.Serialize(new AbandonedMessage(seat));
                foreach (int other in _seatOfPeer.Keys)
                {
                    _transport.Send(other, notice);
                }

                SeatVacated?.Invoke(seat);
            }
        }

        private void Reject(int peerId, CommandError error)
        {
            RejectedCount++;
            Send(peerId, new RejectedMessage(error));
        }

        private void Send(int peerId, NetMessage message) => _transport.Send(peerId, NetCodec.Serialize(message));
    }
}
