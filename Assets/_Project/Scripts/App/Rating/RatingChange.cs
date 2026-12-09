namespace Escoba.App
{
    /// <summary>Cambio de ELO de una partida: nivel antes, después y diferencia.</summary>
    public readonly struct RatingChange
    {
        public RatingChange(int before, int after)
        {
            Before = before;
            After = after;
        }

        public int Before { get; }

        public int After { get; }

        public int Delta => After - Before;
    }
}
