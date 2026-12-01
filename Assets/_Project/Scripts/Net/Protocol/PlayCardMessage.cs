using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>Cliente → host: jugada que pide el jugador.</summary>
    public sealed class PlayCardMessage : NetMessage
    {
        public PlayCardMessage(PlayCardCommand command)
        {
            Command = command;
        }

        public PlayCardCommand Command { get; }
    }
}
