namespace Escoba.Net
{
    /// <summary>Por qué el host no admite a un jugador en la sala.</summary>
    public enum LobbyError
    {
        /// <summary>No quedan asientos libres.</summary>
        RoomFull = 1,

        /// <summary>La partida ya ha empezado.</summary>
        AlreadyStarted = 2,

        /// <summary>El identificador del jugador está baneado.</summary>
        Banned = 3,
    }
}
