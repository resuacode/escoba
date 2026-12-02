namespace Escoba.Net
{
    /// <summary>Por qué se ha interrumpido una partida online.</summary>
    public enum InterruptionReason
    {
        /// <summary>Un jugador (no el host) ha abandonado; <see cref="MatchInterruption.Seat"/> es su asiento.</summary>
        PlayerAbandoned,

        /// <summary>Ha abandonado el host, que es quien tiene la partida.</summary>
        HostLeft,

        /// <summary>Este dispositivo ha perdido la conexión con la sala.</summary>
        ConnectionLost,
    }

    /// <summary>
    /// Fin prematuro de una partida online. Política actual: la partida se da por terminada sin ganador.
    /// El motivo y el asiento quedan disponibles para dar la partida por perdida a quien abandona
    /// (ranking) o sustituirlo por un bot cuando se implemente.
    /// </summary>
    public readonly struct MatchInterruption
    {
        public MatchInterruption(InterruptionReason reason, int seat)
        {
            Reason = reason;
            Seat = seat;
        }

        public InterruptionReason Reason { get; }

        /// <summary>Asiento de quien abandonó, o -1 si no se conoce.</summary>
        public int Seat { get; }
    }
}
