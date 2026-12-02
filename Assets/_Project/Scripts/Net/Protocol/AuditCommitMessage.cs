using System;

namespace Escoba.Net
{
    /// <summary>
    /// Host → clientes, antes de repartir: compromiso (hash) con la semilla de la partida. Al terminar, el
    /// host revela la semilla (<see cref="AuditRevealMessage"/>) y cada cliente comprueba que es la misma.
    /// </summary>
    public sealed class AuditCommitMessage : NetMessage
    {
        public AuditCommitMessage(byte[] commitment)
        {
            Commitment = commitment ?? throw new ArgumentNullException(nameof(commitment));
        }

        public byte[] Commitment { get; }
    }
}
