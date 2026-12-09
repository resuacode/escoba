using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Escoba.App
{
    /// <summary>
    /// Lista de identificadores baneados que publica el backend de ranking. El backend solo guarda y
    /// publica el SHA-256 de cada identificador, así que la lista no revela quién es nadie.
    /// </summary>
    public sealed class BanList
    {
        private readonly HashSet<string> _hashes = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>SHA-256 en hexadecimal minúscula del identificador (mismo cálculo que el backend).</summary>
        public static string Hash(string playerId)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(playerId ?? string.Empty));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes)
                {
                    sb.Append(b.ToString("x2"));
                }

                return sb.ToString();
            }
        }

        /// <summary>Sustituye la lista por la recibida del backend (null = se conserva la anterior).</summary>
        public void Replace(IEnumerable<string> hashes)
        {
            if (hashes == null)
            {
                return;
            }

            _hashes.Clear();
            foreach (string h in hashes)
            {
                if (!string.IsNullOrEmpty(h))
                {
                    _hashes.Add(h.ToLowerInvariant());
                }
            }
        }

        /// <summary>¿Está baneado este identificador? Un identificador vacío nunca lo está.</summary>
        public bool IsBanned(string playerId)
        {
            return !string.IsNullOrEmpty(playerId) && _hashes.Contains(Hash(playerId));
        }
    }
}
