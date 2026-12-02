using System;

namespace Escoba.Net
{
    /// <summary>
    /// Transporte mínimo entre pares: envía bytes a un par y avisa de lo que llega. La partida no
    /// sabe si por debajo hay memoria (tests), Photon Fusion u otro. El envío es fiable y ordenado
    /// entre dos pares; el transporte nunca debe alterar el contenido.
    /// </summary>
    public interface INetworkTransport
    {
        /// <summary>Identificador de este par en la sesión.</summary>
        int LocalPeerId { get; }

        /// <summary>Envía <paramref name="payload"/> al par indicado.</summary>
        void Send(int peerId, byte[] payload);

        /// <summary>Llega un mensaje: (par de origen, contenido).</summary>
        event Action<int, byte[]> MessageReceived;

        /// <summary>Un par se ha desconectado.</summary>
        event Action<int> PeerDisconnected;

        /// <summary>Este dispositivo ha perdido la conexión con la sesión (no la de otro par).</summary>
        event Action ConnectionLost;
    }
}
