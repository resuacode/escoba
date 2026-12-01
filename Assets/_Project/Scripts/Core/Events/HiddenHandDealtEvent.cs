namespace Escoba.Core
{
    /// <summary>
    /// Se reparte una mano a un asiento ajeno al destinatario: solo se sabe cuántas cartas son. Es la
    /// versión pública de <see cref="HandDealtEvent"/> que la capa de red envía a los demás jugadores
    /// (el motor local nunca lo emite).
    /// </summary>
    public sealed class HiddenHandDealtEvent : GameEvent
    {
        public HiddenHandDealtEvent(int seat, int count)
        {
            Seat = seat;
            Count = count;
        }

        /// <summary>Asiento que recibe la mano.</summary>
        public int Seat { get; }

        /// <summary>Número de cartas repartidas.</summary>
        public int Count { get; }
    }
}
