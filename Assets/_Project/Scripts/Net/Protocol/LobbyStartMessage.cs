using System.Collections.Generic;
using System.Linq;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>Host → cliente: la partida empieza. Lleva los datos de <see cref="LobbyStartInfo"/>.</summary>
    public sealed class LobbyStartMessage : NetMessage
    {
        public LobbyStartMessage(int capacity, bool teams, int presetIndex, int yourSeat,
            IReadOnlyList<bool> isHuman, IReadOnlyList<string> names, IReadOnlyList<int> ratings = null,
            IReadOnlyList<string> playerIds = null)
        {
            PlayerIds = playerIds ?? names.Select(_ => string.Empty).ToArray();
            Capacity = capacity;
            Teams = teams;
            PresetIndex = presetIndex;
            YourSeat = yourSeat;
            IsHuman = isHuman;
            Names = names;
            Ratings = ratings ?? names.Select(_ => EloCalculator.InitialRating).ToArray();
        }

        public int Capacity { get; }

        public bool Teams { get; }

        public int PresetIndex { get; }

        public int YourSeat { get; }

        public IReadOnlyList<bool> IsHuman { get; }

        public IReadOnlyList<string> Names { get; }

        /// <summary>ELO declarado por asiento (los bots llevan el inicial; no cuentan).</summary>
        public IReadOnlyList<int> Ratings { get; }

        /// <summary>Identificador anónimo por asiento (vacío en bots y en jugadores que no lo enviaron).</summary>
        public IReadOnlyList<string> PlayerIds { get; }
    }
}
