namespace Escoba.Net
{
    /// <summary>
    /// Cliente → host: la escena de partida de este dispositivo ya está lista para recibir eventos. El
    /// cliente lo repite hasta que el host responde, porque el host puede no estar listo todavía.
    /// </summary>
    public sealed class ReadyMessage : NetMessage
    {
    }
}
