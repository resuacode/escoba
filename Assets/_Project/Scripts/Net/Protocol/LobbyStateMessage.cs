using System.Collections.Generic;
using System.Linq;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Host → cliente: estado de la sala antes de empezar. <see cref="Names"/> lista a los jugadores en
    /// orden de asiento (el host primero); un nombre vacío es un jugador sin nombre elegido.
    /// <see cref="Ratings"/> lleva el ELO declarado de cada uno, en el mismo orden.
    /// </summary>
    public sealed class LobbyStateMessage : NetMessage
    {
        public LobbyStateMessage(int capacity, bool teams, int presetIndex, int yourSeat, IReadOnlyList<string> names,
            IReadOnlyList<int> ratings = null, IReadOnlyList<string> playerIds = null)
        {
            PlayerIds = playerIds ?? names.Select(_ => string.Empty).ToArray();
            Capacity = capacity;
            Teams = teams;
            PresetIndex = presetIndex;
            YourSeat = yourSeat;
            Names = names;
            Ratings = ratings ?? names.Select(_ => EloCalculator.InitialRating).ToArray();
        }

        public int Capacity { get; }

        public bool Teams { get; }

        public int PresetIndex { get; }

        /// <summary>Asiento del destinatario.</summary>
        public int YourSeat { get; }

        public IReadOnlyList<string> Names { get; }

        public IReadOnlyList<int> Ratings { get; }

        /// <summary>Identificador anónimo de cada jugador (vacío si no lo envió).</summary>
        public IReadOnlyList<string> PlayerIds { get; }
    }
}
