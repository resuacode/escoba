using System.Collections.Generic;

namespace Escoba.Net
{
    /// <summary>Host → cliente: la partida empieza. Lleva los datos de <see cref="LobbyStartInfo"/>.</summary>
    public sealed class LobbyStartMessage : NetMessage
    {
        public LobbyStartMessage(int capacity, bool teams, int presetIndex, int yourSeat,
            IReadOnlyList<bool> isHuman, IReadOnlyList<string> names)
        {
            Capacity = capacity;
            Teams = teams;
            PresetIndex = presetIndex;
            YourSeat = yourSeat;
            IsHuman = isHuman;
            Names = names;
        }

        public int Capacity { get; }

        public bool Teams { get; }

        public int PresetIndex { get; }

        public int YourSeat { get; }

        public IReadOnlyList<bool> IsHuman { get; }

        public IReadOnlyList<string> Names { get; }
    }
}
