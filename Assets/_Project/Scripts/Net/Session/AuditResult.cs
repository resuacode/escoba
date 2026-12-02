namespace Escoba.Net
{
    /// <summary>Resultado de reproducir una partida online para comprobar al host.</summary>
    public enum AuditStatus
    {
        /// <summary>La partida reproducida coincide con todo lo que vio el jugador.</summary>
        Verified = 0,

        /// <summary>El host no envió compromiso (versión antigua): no se puede comprobar.</summary>
        MissingCommitment = 1,

        /// <summary>La semilla revelada no es la que el host prometió al empezar.</summary>
        CommitmentMismatch = 2,

        /// <summary>Una jugada del registro no es legal en la partida reproducida.</summary>
        IllegalCommand = 3,

        /// <summary>Lo que el host mostró al jugador no coincide con la partida reproducida.</summary>
        EventMismatch = 4,

        /// <summary>Las jugadas reveladas no llevan la partida hasta el final.</summary>
        IncompleteGame = 5,
    }

    /// <summary>Estado de la verificación, con un código corto para que el jugador pueda informar de ella.</summary>
    public readonly struct AuditResult
    {
        public AuditResult(AuditStatus status, int index, ulong seed)
        {
            Status = status;
            Index = index;
            Seed = seed;
        }

        public AuditStatus Status { get; }

        /// <summary>Posición de la jugada o evento donde falla (-1 si no aplica).</summary>
        public int Index { get; }

        /// <summary>Semilla revelada por el host.</summary>
        public ulong Seed { get; }

        /// <summary>La partida es legítima (o no hay nada que comprobar).</summary>
        public bool IsClean => Status == AuditStatus.Verified || Status == AuditStatus.MissingCommitment;

        /// <summary>Código para informar: estado, posición y semilla, p. ej. <c>A4.17.00000000075BCD15</c>.</summary>
        public string Code => $"A{(int)Status}.{Index}.{Seed:X16}";
    }
}
