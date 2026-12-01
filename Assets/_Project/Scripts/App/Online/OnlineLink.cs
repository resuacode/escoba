using System;
using System.Collections.Generic;
using Escoba.Net;

namespace Escoba.App
{
    /// <summary>
    /// Conexión de red ya establecida para la partida online que va a empezar: el transporte (Photon o
    /// memoria en tests), el papel de este dispositivo y, en el host, qué par ocupa cada asiento remoto.
    /// La crea el lobby (o un test) y la recoge <see cref="GameController"/> al cargar la escena de partida.
    /// </summary>
    public sealed class OnlineLink
    {
        private OnlineLink(INetworkTransport transport, bool isHost, int hostPeerId, IReadOnlyDictionary<int, int> remoteSeats)
        {
            Transport = transport ?? throw new ArgumentNullException(nameof(transport));
            IsHost = isHost;
            HostPeerId = hostPeerId;
            RemoteSeats = remoteSeats;
        }

        /// <summary>Transporte de este dispositivo.</summary>
        public INetworkTransport Transport { get; }

        /// <summary>Este dispositivo ejecuta el motor (Master Client).</summary>
        public bool IsHost { get; }

        /// <summary>Par del host.</summary>
        public int HostPeerId { get; }

        /// <summary>En el host: asiento (valor) que ocupa cada par remoto (clave). En el cliente, vacío.</summary>
        public IReadOnlyDictionary<int, int> RemoteSeats { get; }

        /// <summary>Enlace del host con los asientos remotos ya asignados.</summary>
        public static OnlineLink ForHost(INetworkTransport transport, IReadOnlyDictionary<int, int> remoteSeats)
        {
            return new OnlineLink(transport, true, transport.LocalPeerId, remoteSeats ?? throw new ArgumentNullException(nameof(remoteSeats)));
        }

        /// <summary>Enlace de un cliente con el host indicado.</summary>
        public static OnlineLink ForClient(INetworkTransport transport, int hostPeerId)
        {
            return new OnlineLink(transport, false, hostPeerId, new Dictionary<int, int>());
        }
    }
}
