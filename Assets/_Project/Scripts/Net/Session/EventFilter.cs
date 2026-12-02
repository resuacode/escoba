using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Qué eventos de una jugada puede ver cada asiento: los públicos, los privados a él y, de los
    /// repartos ajenos, solo cuántas cartas se reparten. Lo usan el host al publicar y el verificador de
    /// partidas al reproducirlas, para que ambos coincidan exactamente.
    /// </summary>
    public static class EventFilter
    {
        /// <summary>Eventos visibles para <paramref name="seat"/>, en el mismo orden.</summary>
        public static List<GameEvent> VisibleTo(IReadOnlyList<GameEvent> events, int seat)
        {
            var visible = new List<GameEvent>(events.Count);
            for (int i = 0; i < events.Count; i++)
            {
                GameEvent e = events[i];
                int privateTo = e.IsPrivateTo;
                if (privateTo < 0 || privateTo == seat)
                {
                    visible.Add(e);
                }
                else if (e is HandDealtEvent dealt)
                {
                    // Los demás no ven las cartas, pero sí que se reparten (cuántas): la mesa las anima.
                    visible.Add(new HiddenHandDealtEvent(dealt.Seat, dealt.Cards.Count));
                }
            }

            return visible;
        }
    }
}
