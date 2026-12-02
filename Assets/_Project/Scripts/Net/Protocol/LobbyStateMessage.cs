using System.Collections.Generic;

namespace Escoba.Net
{
    /// <summary>
    /// Host → cliente: estado de la sala antes de empezar. <see cref="Names"/> lista a los jugadores en
    /// orden de asiento (el host primero); un nombre vacío es un jugador sin nombre elegido.
    /// </summary>
    public sealed class LobbyStateMessage : NetMessage
    {
        public LobbyStateMessage(int capacity, bool teams, int presetIndex, int yourSeat, IReadOnlyList<string> names)
        {
            Capacity = capacity;
            Teams = teams;
            PresetIndex = presetIndex;
            YourSeat = yourSeat;
            Names = names;
        }

        public int Capacity { get; }

        public bool Teams { get; }

        public int PresetIndex { get; }

        /// <summary>Asiento del destinatario.</summary>
        public int YourSeat { get; }

        public IReadOnlyList<string> Names { get; }
    }
}
