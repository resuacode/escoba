using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Host → cliente: eventos nuevos (ya filtrados para ese cliente) y su vista del estado tras
    /// aplicarlos. Con la lista de eventos vacía sirve para resincronizar (reconexión).
    /// </summary>
    public sealed class UpdateMessage : NetMessage
    {
        public UpdateMessage(IReadOnlyList<GameEvent> events, PlayerView view)
        {
            Events = events;
            View = view;
        }

        public IReadOnlyList<GameEvent> Events { get; }

        public PlayerView View { get; }
    }
}
