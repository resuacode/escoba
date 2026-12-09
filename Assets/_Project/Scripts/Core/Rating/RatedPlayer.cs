namespace Escoba.Core
{
    /// <summary>Un asiento de una partida puntuable: a qué bando pertenece, su ELO y si abandonó.</summary>
    public sealed class RatedPlayer
    {
        public RatedPlayer(int side, int rating, bool isHuman, bool abandoned = false)
        {
            Side = side;
            Rating = rating;
            IsHuman = isHuman;
            Abandoned = abandoned;
        }

        /// <summary>Bando (jugador o pareja) del asiento.</summary>
        public int Side { get; }

        /// <summary>ELO del jugador antes de la partida (se ignora en los bots).</summary>
        public int Rating { get; }

        /// <summary>Los bots no aportan ni reciben ELO.</summary>
        public bool IsHuman { get; }

        /// <summary>El jugador se fue antes de terminar la partida (la da por perdida).</summary>
        public bool Abandoned { get; }
    }
}
