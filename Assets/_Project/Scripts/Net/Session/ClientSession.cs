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

        public ClientSession(INetworkTransport transport, int hostPeerId)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _hostPeerId = hostPeerId;
            _transport.MessageReceived += OnMessageReceived;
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
                    UpdateReceived?.Invoke(update.Events, update.View);
                    break;
                case RejectedMessage rejected:
                    CommandRejected?.Invoke(rejected.Error);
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
