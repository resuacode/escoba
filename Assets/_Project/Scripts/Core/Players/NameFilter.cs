using System.Text;

namespace Escoba.Core
{
    /// <summary>
    /// Filtro de nombres ofensivos (español, gallego e inglés). Normaliza el nombre antes de comparar:
    /// minúsculas, sin tildes, cifras como letras (<c>4</c>→a, <c>3</c>→e…), letras repetidas colapsadas y
    /// sin espacios, para que <c>P u 7 a</c> o <c>puuuta</c> no escapen. Las palabras cortas o que aparecen
    /// dentro de palabras corrientes (p. ej. «puta» en «computadora») solo se bloquean si son una palabra
    /// entera; las largas e inequívocas se bloquean aunque estén dentro de otra palabra.
    /// Es una barrera razonable, no una moderación perfecta: se amplía editando las listas.
    /// </summary>
    public static class NameFilter
    {
        // Solo se bloquean si el nombre (o una de sus palabras) es exactamente esto.
        private static readonly string[] WholeWords =
        {
            // es
            "puta", "puto", "putas", "putos", "puton", "zorra", "polla", "pollas", "verga", "culo", "culos", "cono",
            "coño", "joder", "jodete", "follar", "folla", "chocho", "marica", "maricon", "bollera", "sudaca", "mongolo",
            "subnormal", "retrasado", "pendejo", "pendeja", "cabron", "cabrona", "pene", "tetas", "nazi", "mierda",
            "violador", "cagon", "capullo", "imbecil", "idiota", "gilipollas", "gilipolla",
            // gl
            "carallo", "caralludo", "cona", "merda", "foder", "fodete", "fodido", "cabron", "bicha", "cabrona",
            // en
            "fuck", "fucker", "fucking", "fuk", "shit", "bitch", "cunt", "dick", "cock", "pussy", "asshole", "bastard",
            "whore", "slut", "nigger", "nigga", "faggot", "fag", "retard", "rape", "rapist", "porn", "cum", "penis",
            "vagina", "tits", "kkk", "hitler", "wanker", "twat", "douche",
        };

        // Se bloquean aunque estén dentro de otra palabra: son largas y no aparecen en palabras corrientes.
        private static readonly string[] Substrings =
        {
            "hijoputa", "hijodeputa", "hijueputa", "gilipollas", "cabron", "maricon", "pendejo", "mierda", "carallo",
            "filloputa", "pedofilo", "pedofila", "violador", "hitler", "fuck", "nigger", "nigga", "faggot",
            "asshole", "bitch", "whore", "motherfuck", "bastardo", "puta madre", "sidoso",
        };

        private static string[] _wholeNormalized;
        private static string[] _substringsNormalized;

        /// <summary>Indica si el nombre contiene algo ofensivo.</summary>
        public static bool IsOffensive(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            EnsureLists();
            string lower = name.ToLowerInvariant();
            // Dos lecturas: cifras como letras (p4ta → pata) y sin cifras (puta123 → puta).
            return IsOffensiveReading(Normalize(lower, true)) || IsOffensiveReading(Normalize(lower, false));
        }

        private static bool IsOffensiveReading(string[] words)
        {
            var joined = new StringBuilder();
            foreach (string word in words)
            {
                joined.Append(word);
            }

            string all = joined.ToString();
            for (int i = 0; i < _wholeNormalized.Length; i++)
            {
                string entry = _wholeNormalized[i];
                if (all == entry)
                {
                    return true;
                }

                foreach (string word in words)
                {
                    if (word == entry)
                    {
                        return true;
                    }
                }
            }

            for (int i = 0; i < _substringsNormalized.Length; i++)
            {
                if (all.Contains(_substringsNormalized[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static void EnsureLists()
        {
            if (_wholeNormalized != null)
            {
                return;
            }

            _wholeNormalized = NormalizeList(WholeWords);
            _substringsNormalized = NormalizeList(Substrings);
        }

        private static string[] NormalizeList(string[] list)
        {
            var result = new string[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                string[] words = Normalize(list[i], false);
                result[i] = string.Concat(words);
            }

            return result;
        }

        /// <summary>Palabras normalizadas (separadas por espacios) de un texto ya en minúsculas.</summary>
        private static string[] Normalize(string lower, bool digitsAsLetters)
        {
            var words = new System.Collections.Generic.List<string>();
            var current = new StringBuilder();
            char last = '\0';
            foreach (char raw in lower)
            {
                if (raw == ' ')
                {
                    Flush(words, current);
                    last = '\0';
                    continue;
                }

                char c = StripAccent(raw);
                if (char.IsDigit(c))
                {
                    if (!digitsAsLetters)
                    {
                        continue;
                    }

                    c = DigitAsLetter(c);
                }

                if (c == last)
                {
                    continue; // Letras repetidas colapsadas: puuuta, carrallo.
                }

                current.Append(c);
                last = c;
            }

            Flush(words, current);
            return words.ToArray();
        }

        private static void Flush(System.Collections.Generic.List<string> words, StringBuilder current)
        {
            if (current.Length > 0)
            {
                words.Add(current.ToString());
                current.Clear();
            }
        }

        private static char DigitAsLetter(char digit)
        {
            switch (digit)
            {
                case '0': return 'o';
                case '1': return 'i';
                case '3': return 'e';
                case '4': return 'a';
                case '5': return 's';
                case '7': return 't';
                case '8': return 'b';
                case '9': return 'g';
                default: return digit;
            }
        }

        private static char StripAccent(char c)
        {
            switch (c)
            {
                case 'à': case 'á': case 'â': case 'ã': case 'ä': case 'å': return 'a';
                case 'è': case 'é': case 'ê': case 'ë': return 'e';
                case 'ì': case 'í': case 'î': case 'ï': return 'i';
                case 'ò': case 'ó': case 'ô': case 'õ': case 'ö': return 'o';
                case 'ù': case 'ú': case 'û': case 'ü': return 'u';
                case 'ñ': return 'n';
                case 'ç': return 'c';
                case 'ý': case 'ÿ': return 'y';
                default: return c;
            }
        }
    }
}
