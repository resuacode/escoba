using System.Collections.Generic;
using System.Linq;
using Escoba.Core;
using Escoba.Net;
using NUnit.Framework;
using static Escoba.Tests.EditMode.TestGame;

namespace Escoba.Tests.EditMode
{
    /// <summary>Verificación de partidas online: reproducir la partida con semilla y jugadas revelada por el host.</summary>
    public class AuditTests
    {
        private static readonly byte[] Salt = Enumerable.Range(1, MatchAuditLog.SaltSize).Select(i => (byte)i).ToArray();

        /// <summary>Partida completa en red en memoria: devuelve el host, el registro y los eventos que vio el asiento 1.</summary>
        private static (OnlineMatchHarness Match, MatchAuditLog Log, List<GameEvent> Seen) PlayAudited(int players = 2, ulong seed = 70)
        {
            var match = new OnlineMatchHarness(Rules(players), seed);
            var log = new MatchAuditLog(seed, Salt);
            var seen = new List<GameEvent>();
            match.Clients[1].UpdateReceived += (events, view) => seen.AddRange(events);
            match.Host.SendCommitment(log.Commitment);
            match.PlayToEnd();
            foreach (IGameCommand command in match.Applied)
            {
                log.Record(command);
            }

            return (match, log, seen);
        }

        private static AuditResult Verify(OnlineMatchHarness match, byte[] commitment, AuditRevealMessage reveal, List<GameEvent> seen) =>
            MatchAuditor.Verify(match.Clients[1].LastView.Rules, 1, commitment, reveal, seen);

        [Test]
        public void Verify_HonestGame_IsVerified()
        {
            var (match, log, seen) = PlayAudited();

            AuditResult result = Verify(match, log.Commitment, log.CreateReveal(), seen);

            Assert.That(result.Status, Is.EqualTo(AuditStatus.Verified), result.Code);
        }

        [TestCase(3)]
        [TestCase(4)]
        public void Verify_HonestGameWithMorePlayers_IsVerified(int players)
        {
            var (match, log, seen) = PlayAudited(players, 71);

            Assert.That(Verify(match, log.Commitment, log.CreateReveal(), seen).Status, Is.EqualTo(AuditStatus.Verified));
        }

        [Test]
        public void ClientSession_ChecksTheRevealItReceives()
        {
            var (match, log, _) = PlayAudited();
            AuditResult? result = null;
            match.Clients[1].AuditCompleted += r => result = r;

            match.Host.SendReveal(log.CreateReveal());
            match.Network.DeliverAll();

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Value.Status, Is.EqualTo(AuditStatus.Verified), result.Value.Code);
        }

        [Test]
        public void Verify_RevealedSeedDiffersFromTheCommitment_IsDetected()
        {
            var (match, log, seen) = PlayAudited();
            var reveal = new AuditRevealMessage(log.Seed + 1, Salt, log.Commands);

            Assert.That(Verify(match, log.Commitment, reveal, seen).Status, Is.EqualTo(AuditStatus.CommitmentMismatch));
        }

        [Test]
        public void Verify_ACommandIsMissing_IsDetected()
        {
            var (match, log, seen) = PlayAudited();
            var reveal = new AuditRevealMessage(log.Seed, Salt, log.Commands.Skip(1).ToList());

            AuditResult result = Verify(match, log.Commitment, reveal, seen);

            Assert.That(result.IsClean, Is.False);
        }

        [Test]
        public void Verify_GameCutShort_IsIncomplete()
        {
            var (match, log, seen) = PlayAudited();
            var reveal = new AuditRevealMessage(log.Seed, Salt, log.Commands.Take(log.Commands.Count - 2).ToList());

            Assert.That(Verify(match, log.Commitment, reveal, seen).Status, Is.EqualTo(AuditStatus.IncompleteGame));
        }

        [Test]
        public void Verify_EventsTheHostNeverSentOrChanged_AreDetected()
        {
            var (match, log, seen) = PlayAudited();
            List<GameEvent> missing = seen.Skip(1).ToList();
            List<GameEvent> extra = seen.Concat(new[] { seen[0] }).ToList();

            Assert.That(Verify(match, log.Commitment, log.CreateReveal(), missing).Status, Is.EqualTo(AuditStatus.EventMismatch));
            Assert.That(Verify(match, log.Commitment, log.CreateReveal(), extra).Status, Is.EqualTo(AuditStatus.EventMismatch));
        }

        [Test]
        public void Verify_WithoutCommitment_CannotBeChecked()
        {
            var (match, log, seen) = PlayAudited();

            AuditResult result = Verify(match, null, log.CreateReveal(), seen);

            Assert.That(result.Status, Is.EqualTo(AuditStatus.MissingCommitment));
            Assert.That(result.IsClean, Is.True);
        }

        [Test]
        public void AuditMessages_RoundTrip()
        {
            var (_, log, _) = PlayAudited();

            var commit = (AuditCommitMessage)NetCodec.Deserialize(NetCodec.Serialize(new AuditCommitMessage(log.Commitment)));
            var reveal = (AuditRevealMessage)NetCodec.Deserialize(NetCodec.Serialize(log.CreateReveal()));

            Assert.That(commit.Commitment, Is.EqualTo(log.Commitment));
            Assert.That(reveal.Seed, Is.EqualTo(log.Seed));
            Assert.That(reveal.Salt, Is.EqualTo(Salt));
            Assert.That(reveal.Commands.Count, Is.EqualTo(log.Commands.Count));
            Assert.That(reveal.Commands.OfType<StartNextRoundCommand>().Count(), Is.EqualTo(log.Commands.OfType<StartNextRoundCommand>().Count()));
        }

        [Test]
        public void AuditResult_Code_IsStableAndReadable()
        {
            Assert.That(new AuditResult(AuditStatus.EventMismatch, 17, 0xABCUL).Code, Is.EqualTo("A4.17.0000000000000ABC"));
        }
    }
}
