using System;
using System.Collections.Generic;
using System.Linq;

namespace Escoba.Core
{
    /// <summary>
    /// Reparto con cartas fijas para la primera ronda (tutorial, ejemplos y pruebas): repartidor,
    /// mano de cada asiento y cartas de la mesa. El resto del mazo se baraja con la semilla del motor.
    /// </summary>
    public sealed class ScriptedDeal
    {
        private readonly Card[][] _hands;
        private readonly Card[] _table;

        public ScriptedDeal(int dealer, IEnumerable<IEnumerable<Card>> hands, IEnumerable<Card> table)
        {
            if (hands == null)
            {
                throw new ArgumentNullException(nameof(hands));
            }

            if (table == null)
            {
                throw new ArgumentNullException(nameof(table));
            }

            _hands = hands.Select(hand => hand.ToArray()).ToArray();
            _table = table.ToArray();
            if (dealer < 0 || dealer >= _hands.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(dealer), dealer, "El repartidor debe ser un asiento existente.");
            }

            Dealer = dealer;
        }

        /// <summary>Asiento del repartidor (el siguiente juega primero).</summary>
        public int Dealer { get; }

        /// <summary>Cartas de la mano de cada asiento.</summary>
        public IReadOnlyList<IReadOnlyList<Card>> Hands => _hands;

        /// <summary>Cartas boca arriba en la mesa.</summary>
        public IReadOnlyList<Card> Table => _table;

        /// <summary>Lanza <see cref="ArgumentException"/> si el reparto no encaja con las reglas.</summary>
        internal void Validate(RulesConfig rules)
        {
            if (_hands.Length != rules.PlayerCount)
            {
                throw new ArgumentException($"El reparto tiene {_hands.Length} manos y la partida {rules.PlayerCount} jugadores.");
            }

            if (_hands.Any(hand => hand.Length != rules.HandSize))
            {
                throw new ArgumentException($"Cada mano debe tener {rules.HandSize} cartas.");
            }

            if (_table.Length != rules.InitialTableCards)
            {
                throw new ArgumentException($"La mesa debe tener {rules.InitialTableCards} cartas.");
            }

            Card[] all = _hands.SelectMany(hand => hand).Concat(_table).ToArray();
            if (all.Distinct().Count() != all.Length)
            {
                throw new ArgumentException("El reparto repite alguna carta.");
            }
        }
    }
}
