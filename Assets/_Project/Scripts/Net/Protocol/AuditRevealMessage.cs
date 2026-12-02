using System;
using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Host → clientes, al terminar la partida: semilla, sal y todas las jugadas en orden. Con eso cada
    /// cliente puede reproducir la partida entera y comprobar que el host no hizo trampas.
    /// </summary>
    public sealed class AuditRevealMessage : NetMessage
    {
        public AuditRevealMessage(ulong seed, byte[] salt, IReadOnlyList<IGameCommand> commands)
        {
            Seed = seed;
            Salt = salt ?? throw new ArgumentNullException(nameof(salt));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
        }

        public ulong Seed { get; }

        public byte[] Salt { get; }

        public IReadOnlyList<IGameCommand> Commands { get; }
    }
}
