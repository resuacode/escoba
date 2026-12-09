using System;
using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Lado cliente de una partida online: no tiene motor. Recibe del host su asiento, los eventos
    /// que puede ver y su <see cref="PlayerView"/>, y envía las jugadas del jugador. Solo acepta
    /// mensajes del host. Quien consume los eventos (la mesa) decide cuándo habilitar la jugada.
    /// </summary>
    public sealed class ClientSession
    {
        private readonly INetworkTransport _transport;
        private readonly int _hostPeerId;
        private bool _interrupted;
        private readonly List<GameEvent> _received = new List<GameEvent>();
        private byte[] _commitment;

        public ClientSession(INetworkTransport transport, int hostPeerId)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _hostPeerId = hostPeerId;
            _transport.MessageReceived += OnMessageReceived;
            _transport.PeerDisconnected += OnPeerDisconnected;
            _transport.ConnectionLost += OnConnectionLost;
        }

        /// <summary>Asiento asignado por el host (-1 hasta recibirlo).</summary>
        public int Seat { get; private set; } = -1;

        /// <summary>Última vista recibida (null hasta recibir la primera).</summary>
        public PlayerView LastView { get; private set; }

        /// <summary>Mensajes del host que no se han podido interpretar.</summary>
        public int MalformedCount { get; private set; }

        /// <summary>El host ha asignado el asiento.</summary>
        public event Action<int> SeatAssigned;

        /// <summary>Llegan eventos nuevos (pueden ser ninguno, al resincronizar) y la vista tras aplicarlos.</summary>
        public event Action<IReadOnlyList<GameEvent>, PlayerView> UpdateReceived;

        /// <summary>El host ha rechazado la última jugada: se puede volver a intentar.</summary>
        public event Action<CommandError> CommandRejected;

        /// <summary>
        /// La partida no puede continuar: se va el host o se pierde la conexión. Se lanza como mucho una vez.
        /// </summary>
        public event Action<MatchInterruption> Interrupted;

        /// <summary>
        /// Un jugador (no el host) se ha ido de la partida; el argumento es su asiento. Quien escucha decide,
        /// con <see cref="Escoba.Core.AbandonmentPolicy"/>, si un bot ocupa su sitio o la partida termina.
        /// Se lanza una vez por cada aviso del host.
        /// </summary>
        public event Action<int> SeatAbandoned;

        /// <summary>El host anuncia la revancha: hay que volver a cargar la partida.</summary>
        public event Action RematchStarted;

        /// <summary>Pide la revancha al host (cuando todos la piden, el host la inicia).</summary>
        public void SendRematchRequest()
        {
            _transport.Send(_hostPeerId, NetCodec.Serialize(new RematchMessage()));
        }

        /// <summary>El host ha revelado la partida y ya se ha reproducido para comprobarla.</summary>
        public event Action<AuditResult> AuditCompleted;

        /// <summary>Compromiso de semilla recibido del host (null si aún no ha llegado): identifica la partida.</summary>
        public byte[] Commitment => _commitment;

        /// <summary>Deja de escuchar al transporte (al salir de la partida).</summary>
        public void Detach()
        {
            _transport.MessageReceived -= OnMessageReceived;
            _transport.PeerDisconnected -= OnPeerDisconnected;
            _transport.ConnectionLost -= OnConnectionLost;
        }

        /// <summary>
        /// Avisa al host de que este dispositivo está listo para recibir la partida. Repetir hasta que
        /// llegue el asiento (<see cref="SeatAssigned"/>): el host puede no estar listo aún.
        /// </summary>
        public void SendReady()
        {
            _transport.Send(_hostPeerId, NetCodec.Serialize(new ReadyMessage()));
        }

        /// <summary>Envía una jugada al host.</summary>
        public void SendCommand(PlayCardCommand command)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            _transport.Send(_hostPeerId, NetCodec.Serialize(new PlayCardMessage(command)));
        }

        private void OnPeerDisconnected(int peerId)
        {
            if (peerId == _hostPeerId)
            {
                Interrupt(new MatchInterruption(InterruptionReason.HostLeft, -1));
            }
        }

        private void OnConnectionLost() => Interrupt(new MatchInterruption(InterruptionReason.ConnectionLost, -1));

        private void Interrupt(MatchInterruption interruption)
        {
            if (_interrupted)
            {
                return;
            }

            _interrupted = true;
            Interrupted?.Invoke(interruption);
        }

        private void OnMessageReceived(int fromPeer, byte[] payload)
        {
            if (fromPeer != _hostPeerId)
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
                MalformedCount++;
                return;
            }

            switch (message)
            {
                case SeatAssignedMessage assigned:
                    Seat = assigned.Seat;
                    SeatAssigned?.Invoke(Seat);
                    break;
                case UpdateMessage update:
                    LastView = update.View;
                    _received.AddRange(update.Events);
                    UpdateReceived?.Invoke(update.Events, update.View);
                    break;
                case RejectedMessage rejected:
                    CommandRejected?.Invoke(rejected.Error);
                    break;
                case AuditCommitMessage commit:
                    _commitment = commit.Commitment;
                    break;
                case AuditRevealMessage reveal:
                    if (LastView != null)
                    {
                        AuditCompleted?.Invoke(MatchAuditor.Verify(LastView.Rules, Seat, _commitment, reveal, _received));
                    }

                    break;
                case RematchStartMessage _:
                    RematchStarted?.Invoke();
                    break;
                case AbandonedMessage abandoned:
                    SeatAbandoned?.Invoke(abandoned.Seat);
                    break;
                case LobbyStateMessage _:
                case LobbyStartMessage _:
                case LobbyRejectedMessage _:
                    break; // Mensajes de la sala de espera: los atiende LobbyClient.
                default:
                    MalformedCount++;
                    break;
            }
        }
    }
}
