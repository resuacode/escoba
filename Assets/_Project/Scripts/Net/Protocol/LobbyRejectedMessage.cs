namespace Escoba.Net
{
    /// <summary>Host → cliente: no te admito en la sala.</summary>
    public sealed class LobbyRejectedMessage : NetMessage
    {
        public LobbyRejectedMessage(LobbyError error)
        {
            Error = error;
        }

        public LobbyError Error { get; }
    }
}
