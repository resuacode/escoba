using System;

namespace Escoba.Net
{
    /// <summary>
    /// Antepone el id del emisor a cada mensaje. Los datos fiables de Photon Fusion no indican quién los
    /// envió (el jugador que reciben los callbacks es el propio receptor), así que el transporte lo
    /// escribe en los 4 primeros bytes del envío (little-endian).
    /// </summary>
    public static class SenderFraming
    {
        /// <summary>Bytes que ocupa el id del emisor.</summary>
        public const int HeaderSize = 4;

        /// <summary>Devuelve <c>[id emisor][payload]</c>.</summary>
        public static byte[] Wrap(int senderId, byte[] payload)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            var framed = new byte[HeaderSize + payload.Length];
            framed[0] = (byte)senderId;
            framed[1] = (byte)(senderId >> 8);
            framed[2] = (byte)(senderId >> 16);
            framed[3] = (byte)(senderId >> 24);
            Buffer.BlockCopy(payload, 0, framed, HeaderSize, payload.Length);
            return framed;
        }

        /// <summary>Separa el id del emisor y el contenido; false si el paquete es demasiado corto.</summary>
        public static bool TryUnwrap(ReadOnlySpan<byte> framed, out int senderId, out byte[] payload)
        {
            if (framed.Length < HeaderSize)
            {
                senderId = -1;
                payload = null;
                return false;
            }

            senderId = framed[0] | (framed[1] << 8) | (framed[2] << 16) | (framed[3] << 24);
            payload = framed.Slice(HeaderSize).ToArray();
            return true;
        }
    }
}
