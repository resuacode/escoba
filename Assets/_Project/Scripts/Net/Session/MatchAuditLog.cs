using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Registro de auditoría del host: guarda la semilla, una sal y las jugadas aplicadas. Antes de repartir
    /// se envía a los clientes el compromiso (hash de semilla + sal) y al terminar se revela todo, de modo
    /// que los clientes puedan reproducir la partida y detectar trampas del host sin servidor dedicado.
    /// La sal la aporta quien lo crea (aleatoria), porque Net no genera azar.
    /// </summary>
    public sealed class MatchAuditLog
    {
        public const int SaltSize = 16;

        private readonly List<IGameCommand> _commands = new List<IGameCommand>();

        public MatchAuditLog(ulong seed, byte[] salt)
        {
            if (salt == null || salt.Length != SaltSize)
            {
                throw new ArgumentException("La sal debe tener " + SaltSize + " bytes.", nameof(salt));
            }

            Seed = seed;
            Salt = (byte[])salt.Clone();
            Commitment = Commit(seed, salt);
        }

        public ulong Seed { get; }

        public byte[] Salt { get; }

        /// <summary>Hash de la semilla y la sal.</summary>
        public byte[] Commitment { get; }

        /// <summary>Jugadas registradas hasta ahora.</summary>
        public IReadOnlyList<IGameCommand> Commands => _commands;

        /// <summary>Anota una jugada que el motor acaba de aplicar.</summary>
        public void Record(IGameCommand command)
        {
            _commands.Add(command ?? throw new ArgumentNullException(nameof(command)));
        }

        /// <summary>Mensaje con todo lo necesario para reproducir la partida.</summary>
        public AuditRevealMessage CreateReveal() => new AuditRevealMessage(Seed, Salt, _commands.ToArray());

        /// <summary>Compromiso con una semilla: SHA-256 de (semilla, sal).</summary>
        public static byte[] Commit(ulong seed, byte[] salt)
        {
            var data = new byte[8 + salt.Length];
            for (int i = 0; i < 8; i++)
            {
                data[i] = (byte)(seed >> (8 * i));
            }

            Array.Copy(salt, 0, data, 8, salt.Length);
            using (SHA256 sha = SHA256.Create())
            {
                return sha.ComputeHash(data);
            }
        }
    }
}
