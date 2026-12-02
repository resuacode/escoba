namespace Escoba.Net
{
    /// <summary>Host → clientes: el jugador de un asiento ha abandonado la partida en curso.</summary>
    public sealed class AbandonedMessage : NetMessage
    {
        public AbandonedMessage(int seat)
        {
            Seat = seat;
        }

        public int Seat { get; }
    }
}
