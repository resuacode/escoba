namespace Escoba.Net
{
    /// <summary>Host → cliente: asiento que ocupa el cliente en la partida.</summary>
    public sealed class SeatAssignedMessage : NetMessage
    {
        public SeatAssignedMessage(int seat)
        {
            Seat = seat;
        }

        public int Seat { get; }
    }
}
