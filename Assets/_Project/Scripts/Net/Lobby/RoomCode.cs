using System;
using System.Text;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Código de sala de 5 caracteres para unirse a una partida online. Usa un alfabeto sin caracteres
    /// que se confundan (sin 0/O ni 1/I) para poder dictarlo o copiarlo sin errores.
    /// </summary>
    public static class RoomCode
    {
        /// <summary>Longitud del código.</summary>
        public const int Length = 5;

        /// <summary>Caracteres permitidos.</summary>
        public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        private const string SessionPrefix = "escoba-";

        /// <summary>Genera un código nuevo con el generador indicado.</summary>
        public static string Generate(IRandom rng)
        {
            if (rng == null)
            {
                throw new ArgumentNullException(nameof(rng));
            }

            var builder = new StringBuilder(Length);
            for (int i = 0; i < Length; i++)
            {
                builder.Append(Alphabet[rng.Next(Alphabet.Length)]);
            }

            return builder.ToString();
        }

        /// <summary>
        /// Normaliza lo que escribe el jugador: mayúsculas y sin espacios ni guiones. Devuelve null si no es
        /// un código válido.
        /// </summary>
        public static string Normalize(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return null;
            }

            var builder = new StringBuilder(Length);
            foreach (char c in input)
            {
                if (char.IsWhiteSpace(c) || c == '-')
                {
                    continue;
                }

                builder.Append(char.ToUpperInvariant(c));
            }

            string code = builder.ToString();
            if (code.Length != Length)
            {
                return null;
            }

            foreach (char c in code)
            {
                if (Alphabet.IndexOf(c) < 0)
                {
                    return null;
                }
            }

            return code;
        }

        /// <summary>Nombre de la sesión de Photon que corresponde a un código válido.</summary>
        public static string SessionName(string code)
        {
            string normalized = Normalize(code);
            if (normalized == null)
            {
                throw new ArgumentException("Código de sala no válido.", nameof(code));
            }

            return SessionPrefix + normalized;
        }

        /// <summary>Código que corresponde a un nombre de sesión de Photon; null si no es una sala de Escoba.</summary>
        public static string FromSessionName(string sessionName)
        {
            if (string.IsNullOrEmpty(sessionName) || !sessionName.StartsWith(SessionPrefix, StringComparison.Ordinal))
            {
                return null;
            }

            return Normalize(sessionName.Substring(SessionPrefix.Length));
        }
    }
}
