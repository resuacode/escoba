using System.Text;

namespace Escoba.Core
{
    /// <summary>
    /// Normas de los nombres de jugador (compartidas por el menú local y por la red): máximo 12
    /// caracteres, solo letras del alfabeto latino (con tildes, ñ, ç…), cifras y espacios sueltos entre
    /// palabras, y sin palabras ofensivas (<see cref="NameFilter"/>). Todo nombre que llega de la red pasa
    /// por <see cref="Sanitize"/>, así que un cliente modificado no puede colar otros caracteres.
    /// </summary>
    public static class PlayerNameRules
    {
        /// <summary>Longitud máxima de un nombre.</summary>
        public const int MaxLength = 12;

        /// <summary>Indica si un carácter puede formar parte de un nombre.</summary>
        public static bool IsAllowedChar(char c)
        {
            if (c == ' ' || (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
            {
                return true;
            }

            // Ordinales femenino y masculino (Mª, Nº): son letras y aparecen en nombres españoles.
            if (c == 'ª' || c == 'º')
            {
                return true;
            }

            // Letras latinas con diacríticos (U+00C0-U+024F), sin los signos × y ÷.
            return c >= '\u00C0' && c <= '\u024F' && c != '\u00D7' && c != '\u00F7';
        }

        /// <summary>
        /// Limpia un nombre escrito por el jugador. Devuelve null si queda vacío o es ofensivo
        /// (se usará el nombre por defecto del asiento).
        /// </summary>
        public static string Sanitize(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return null;
            }

            var builder = new StringBuilder(raw.Length);
            bool lastWasSpace = true;
            foreach (char c in raw)
            {
                if (char.IsWhiteSpace(c))
                {
                    if (!lastWasSpace)
                    {
                        builder.Append(' ');
                        lastWasSpace = true;
                    }

                    continue;
                }

                if (IsAllowedChar(c))
                {
                    builder.Append(c);
                    lastWasSpace = false;
                }
            }

            string clean = builder.ToString().Trim();
            if (clean.Length > MaxLength)
            {
                clean = clean.Substring(0, MaxLength).TrimEnd();
            }

            if (clean.Length == 0 || NameFilter.IsOffensive(clean))
            {
                return null;
            }

            return clean;
        }

        /// <summary>Indica si el texto contiene palabras ofensivas (para avisar al jugador al escribir su nombre).</summary>
        public static bool IsOffensive(string raw) => NameFilter.IsOffensive(raw);
    }
}
