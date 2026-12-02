using System;
using System.Collections.Generic;

namespace Escoba.Net
{
    /// <summary>
    /// Red en memoria para tests y partidas locales: crea transportes conectados entre sí. Los
    /// mensajes se entregan al llamar a <see cref="DeliverAll"/>, copiando los bytes, para que los
    /// tests sean deterministas y no compartan referencias entre "dispositivos".
    /// </summary>
    public sealed class LocalNetwork
    {
        private readonly Dictionary<int, LocalTransport> _peers = new Dictionary<int, LocalTransport>();
        private readonly Queue<Envelope> _queue = new Queue<Envelope>();
        private int _nextPeerId;

        /// <summary>Número de mensajes enviados desde que se creó la red.</summary>
        public int SentCount { get; private set; }

        /// <summary>Número de bytes enviados desde que se creó la red.</summary>
        public int SentBytes { get; private set; }

        /// <summary>Tamaño en bytes del mensaje más grande enviado (para vigilar el límite de los RPC de Photon).</summary>
        public int MaxMessageBytes { get; private set; }

        /// <summary>Crea un par nuevo (el primero recibe el id 0).</summary>
        public INetworkTransport CreatePeer()
        {
            var transport = new LocalTransport(this, _nextPeerId++);
            _peers.Add(transport.LocalPeerId, transport);
            return transport;
        }

        /// <summary>Entrega los mensajes pendientes, incluidos los que se generen al entregarlos. Devuelve cuántos.</summary>
        public int DeliverAll()
        {
            int delivered = 0;
            while (_queue.Count > 0)
            {
                Envelope e = _queue.Dequeue();
                if (_peers.TryGetValue(e.To, out LocalTransport target))
                {
                    target.Raise(e.From, e.Payload);
                    delivered++;
                }
            }

            return delivered;
        }

        /// <summary>Desconecta un par: deja de recibir y avisa a los demás.</summary>
        public void Disconnect(int peerId)
        {
            if (!_peers.Remove(peerId))
            {
                return;
            }

            foreach (LocalTransport other in new List<LocalTransport>(_peers.Values))
            {
                other.RaiseDisconnected(peerId);
            }
        }

        /// <summary>Simula que un par pierde su propia conexión (se lo avisa a él; a los demás, <see cref="Disconnect"/>).</summary>
        public void LoseConnection(int peerId)
        {
            if (_peers.TryGetValue(peerId, out LocalTransport transport))
            {
                transport.RaiseConnectionLost();
            }
        }

        internal void Enqueue(int from, int to, byte[] payload)
        {
            SentCount++;
            SentBytes += payload.Length;
            MaxMessageBytes = Math.Max(MaxMessageBytes, payload.Length);
            _queue.Enqueue(new Envelope(from, to, (byte[])payload.Clone()));
        }

        private readonly struct Envelope
        {
            public Envelope(int from, int to, byte[] payload)
            {
                From = from;
                To = to;
                Payload = payload;
            }

            public int From { get; }

            public int To { get; }

            public byte[] Payload { get; }
        }

        private sealed class LocalTransport : INetworkTransport
        {
            private readonly LocalNetwork _network;

            public LocalTransport(LocalNetwork network, int peerId)
            {
                _network = network;
                LocalPeerId = peerId;
            }

            public int LocalPeerId { get; }

            public event Action<int, byte[]> MessageReceived;

            public event Action<int> PeerDisconnected;

            public event Action ConnectionLost;

            public void Send(int peerId, byte[] payload)
            {
                if (payload == null)
                {
                    throw new ArgumentNullException(nameof(payload));
                }

                _network.Enqueue(LocalPeerId, peerId, payload);
            }

            public void Raise(int from, byte[] payload) => MessageReceived?.Invoke(from, payload);

            public void RaiseDisconnected(int peerId) => PeerDisconnected?.Invoke(peerId);

            public void RaiseConnectionLost() => ConnectionLost?.Invoke();
        }
    }
}
