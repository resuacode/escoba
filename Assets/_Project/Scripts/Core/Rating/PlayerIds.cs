namespace Escoba.Core
{
    /// <summary>
    /// Identificador anónimo de un jugador: un GUID en 32 caracteres hexadecimales en minúscula. Todo
    /// identificador que llega por red pasa por <see cref="Sanitize"/>.
    /// </summary>
    public static class PlayerIds
    {
        /// <summary>Longitud de un identificador válido.</summary>
        public const int Length = 32;

        /// <summary>Indica si el texto es un identificador válido.</summary>
        public static bool IsValid(string id)
        {
            if (id == null || id.Length != Length)
            {
                return false;
            }

            foreach (char c in id)
            {
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
                if (!hex)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Devuelve el identificador en minúsculas si es válido y, si no, una cadena vacía (jugador desconocido).</summary>
        public static string Sanitize(string id)
        {
            string lower = id?.ToLowerInvariant();
            return IsValid(lower) ? lower : string.Empty;
        }
    }
}
