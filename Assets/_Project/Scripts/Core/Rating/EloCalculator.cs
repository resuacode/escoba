using System;
using System.Collections.Generic;

namespace Escoba.Core
{
    /// <summary>
    /// Cálculo del ELO de una partida de Escoba. Cada bando con humanos se compara con cada otro bando
    /// con humanos (por parejas): se «roba» más a quien tiene más nivel que tú y menos a quien tiene
    /// menos. Con más rivales hay más comparaciones, así que una partida de 3 o 4 jugadores mueve más
    /// puntos que una de 2. Reglas:
    /// <list type="bullet">
    /// <item>Los bots no aportan ni reciben ELO; un bando sin humanos no puntúa.</item>
    /// <item>En parejas, el nivel del bando es la media de sus humanos y todos reciben el mismo cambio.</item>
    /// <item>Quien abandona pierde contra todos los bandos que siguen (aunque fuese ganando) y nunca gana ELO;
    /// su compañero no pierde ni gana nada, y los rivales cobran como si hubieran ganado.</item>
    /// </list>
    /// Es una función pura: el mismo resultado en todos los dispositivos.
    /// </summary>
    public static class EloCalculator
    {
        /// <summary>ELO de un jugador nuevo.</summary>
        public const int InitialRating = 1000;

        /// <summary>Puntos en juego por cada comparación entre dos bandos.</summary>
        public const double KFactor = 32d;

        /// <summary>
        /// Cambio de ELO de cada asiento. <paramref name="sideScores"/> es la puntuación final de cada bando
        /// (mayor = mejor; empate = tablas). Devuelve un valor por asiento, en el orden de
        /// <paramref name="players"/>; los bots reciben 0.
        /// </summary>
        public static int[] ComputeDeltas(IReadOnlyList<RatedPlayer> players, IReadOnlyList<int> sideScores)
        {
            if (players == null)
            {
                throw new ArgumentNullException(nameof(players));
            }

            if (sideScores == null)
            {
                throw new ArgumentNullException(nameof(sideScores));
            }

            int sideCount = sideScores.Count;
            var humans = new int[sideCount];
            var ratingSum = new double[sideCount];
            var abandoned = new bool[sideCount];
            foreach (RatedPlayer player in players)
            {
                if (player.Side < 0 || player.Side >= sideCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(players), "Bando fuera de rango.");
                }

                if (!player.IsHuman)
                {
                    continue;
                }

                humans[player.Side]++;
                ratingSum[player.Side] += player.Rating;
                abandoned[player.Side] |= player.Abandoned;
            }

            var sideDelta = new double[sideCount];
            for (int a = 0; a < sideCount; a++)
            {
                if (humans[a] == 0)
                {
                    continue;
                }

                double ratingA = ratingSum[a] / humans[a];
                for (int b = 0; b < sideCount; b++)
                {
                    if (b == a || humans[b] == 0)
                    {
                        continue;
                    }

                    double ratingB = ratingSum[b] / humans[b];
                    double expected = 1d / (1d + Math.Pow(10d, (ratingB - ratingA) / 400d));
                    sideDelta[a] += KFactor * (Result(a, b, abandoned, sideScores) - expected);
                }
            }

            var deltas = new int[players.Count];
            for (int i = 0; i < players.Count; i++)
            {
                RatedPlayer player = players[i];
                if (!player.IsHuman)
                {
                    continue;
                }

                double delta = sideDelta[player.Side];
                if (player.Abandoned)
                {
                    delta = Math.Min(delta, 0d);
                }
                else if (abandoned[player.Side])
                {
                    delta = 0d; // El compañero de quien abandona no paga por ello.
                }

                deltas[i] = (int)Math.Round(delta, MidpointRounding.AwayFromZero);
            }

            return deltas;
        }

        /// <summary>Nivel máximo aceptado de otro jugador (los datos de la red no son de fiar).</summary>
        public const int MaxRating = 9999;

        /// <summary>Limita a [0, <see cref="MaxRating"/>] un ELO recibido por red.</summary>
        public static int Clamp(int rating) => Math.Max(0, Math.Min(MaxRating, rating));

        /// <summary>
        /// Indica si la partida puntúa: hace falta al menos dos bandos con humanos (contra bots, o con todos
        /// los humanos en la misma pareja, no hay rival al que robar ELO).
        /// </summary>
        public static bool IsRated(IReadOnlyList<RatedPlayer> players)
        {
            if (players == null)
            {
                throw new ArgumentNullException(nameof(players));
            }

            var sides = new HashSet<int>();
            foreach (RatedPlayer player in players)
            {
                if (player.IsHuman)
                {
                    sides.Add(player.Side);
                }
            }

            return sides.Count >= 2;
        }

        /// <summary>Aplica un cambio a un ELO sin dejarlo por debajo de 0.</summary>
        public static int Apply(int rating, int delta) => Math.Max(0, rating + delta);

        private static double Result(int a, int b, bool[] abandoned, IReadOnlyList<int> scores)
        {
            if (abandoned[a] != abandoned[b])
            {
                return abandoned[a] ? 0d : 1d;
            }

            if (abandoned[a])
            {
                return 0.5d; // Se fueron los dos bandos: tablas entre ellos.
            }

            return scores[a] > scores[b] ? 1d : scores[a] < scores[b] ? 0d : 0.5d;
        }
    }
}
