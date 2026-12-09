namespace Escoba.Core
{
    /// <summary>
    /// Qué pasa cuando un humano se va de una partida online: si quedan al menos dos humanos, un bot de nivel
    /// Medio ocupa su asiento y la partida continúa; si no, la partida termina y gana quien queda. Host y
    /// clientes aplican la misma regla sobre el número de humanos que quedan, por eso vive en Core.
    /// </summary>
    public static class AbandonmentPolicy
    {
        /// <summary>Humanos que deben quedar para que la partida siga tras un abandono.</summary>
        public const int MinHumansToContinue = 2;

        /// <summary>Indica si la partida continúa (con un bot en el asiento vacío) con esos humanos restantes.</summary>
        public static bool CanContinue(int humansRemaining) => humansRemaining >= MinHumansToContinue;
    }
}
