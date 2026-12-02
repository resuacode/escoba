namespace Escoba.Net
{
    /// <summary>Cliente → host: quiere sentarse en la sala con este nombre (puede ser vacío).</summary>
    public sealed class LobbyHelloMessage : NetMessage
    {
        public LobbyHelloMessage(string name)
        {
            Name = name ?? string.Empty;
        }

        public string Name { get; }
    }
}
