using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>Host → cliente: la jugada enviada se ha rechazado. El cliente puede volver a intentarlo.</summary>
    public sealed class RejectedMessage : NetMessage
    {
        public RejectedMessage(CommandError error)
        {
            Error = error;
        }

        public CommandError Error { get; }
    }
}
