namespace Escoba.App
{
    /// <summary>Quién ocupa un asiento.</summary>
    public enum SeatType
    {
        /// <summary>Humano en este dispositivo.</summary>
        Human = 0,

        /// <summary>Bot controlado por la IA del dispositivo que ejecuta la partida.</summary>
        Bot = 1,

        /// <summary>Jugador en otro dispositivo (online). Para el cliente, todos los demás asientos.</summary>
        Remote = 2,
    }
}
