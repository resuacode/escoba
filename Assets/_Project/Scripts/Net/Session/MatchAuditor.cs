using System;
using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.Net
{
    /// <summary>
    /// Verifica una partida online desde el punto de vista de un cliente: con la semilla, las jugadas y las
    /// reglas reproduce la partida con el motor y comprueba (1) que la semilla es la prometida, (2) que
    /// todas las jugadas son legales y (3) que los eventos que el host le fue mostrando son exactamente
    /// los que le corresponde ver. Así se detecta a un host que manipule su estado, fabrique eventos o
    /// cambie la semilla después de ver las cartas. No detecta que mire las manos ajenas, ni que elija
    /// una semilla favorable antes de empezar.
    /// </summary>
    public static class MatchAuditor
    {
        public static AuditResult Verify(RulesConfig rules, int seat, byte[] commitment, AuditRevealMessage reveal,
            IReadOnlyList<GameEvent> received)
        {
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            if (reveal == null)
            {
                throw new ArgumentNullException(nameof(reveal));
            }

            if (commitment == null)
            {
                return new AuditResult(AuditStatus.MissingCommitment, -1, reveal.Seed);
            }

            if (!SameBytes(MatchAuditLog.Commit(reveal.Seed, reveal.Salt), commitment))
            {
                return new AuditResult(AuditStatus.CommitmentMismatch, -1, reveal.Seed);
            }

            var engine = new GameEngine(rules, reveal.Seed);
            List<GameEvent> expected = EventFilter.VisibleTo(engine.StartGame(), seat);
            for (int i = 0; i < reveal.Commands.Count; i++)
            {
                IGameCommand command = reveal.Commands[i];
                if (!engine.Validate(command).IsValid)
                {
                    return new AuditResult(AuditStatus.IllegalCommand, i, reveal.Seed);
                }

                expected.AddRange(EventFilter.VisibleTo(engine.Apply(command), seat));
            }

            if (engine.State.Phase != GamePhase.GameOver)
            {
                return new AuditResult(AuditStatus.IncompleteGame, reveal.Commands.Count, reveal.Seed);
            }

            int common = Math.Min(expected.Count, received.Count);
            for (int i = 0; i < common; i++)
            {
                if (!SameBytes(NetCodec.SerializeEvent(expected[i]), NetCodec.SerializeEvent(received[i])))
                {
                    return new AuditResult(AuditStatus.EventMismatch, i, reveal.Seed);
                }
            }

            if (expected.Count != received.Count)
            {
                return new AuditResult(AuditStatus.EventMismatch, common, reveal.Seed);
            }

            return new AuditResult(AuditStatus.Verified, -1, reveal.Seed);
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
