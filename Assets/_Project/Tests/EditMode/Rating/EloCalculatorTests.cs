using System.Linq;
using Escoba.Core;
using NUnit.Framework;

namespace Escoba.Tests.EditMode
{
    /// <summary>ELO: proporcional a la diferencia de nivel, más puntos con más rivales, sin bots y con castigo por abandonar.</summary>
    public class EloCalculatorTests
    {
        private static RatedPlayer Human(int side, int rating = 1000, bool abandoned = false) =>
            new RatedPlayer(side, rating, true, abandoned);

        private static RatedPlayer Bot(int side) => new RatedPlayer(side, 0, false);

        [Test]
        public void ComputeDeltas_TwoEqualPlayers_WinnerTakesHalfK()
        {
            int[] deltas = EloCalculator.ComputeDeltas(new[] { Human(0), Human(1) }, new[] { 30, 21 });

            Assert.That(deltas, Is.EqualTo(new[] { 16, -16 }));
        }

        [Test]
        public void ComputeDeltas_StrongerWinner_TakesLessThanWeakerWinner()
        {
            int[] strongWins = EloCalculator.ComputeDeltas(new[] { Human(0, 1400), Human(1, 1000) }, new[] { 30, 21 });
            int[] weakWins = EloCalculator.ComputeDeltas(new[] { Human(0, 1400), Human(1, 1000) }, new[] { 21, 30 });

            Assert.That(strongWins[0], Is.LessThan(16));
            Assert.That(weakWins[1], Is.GreaterThan(16));
            Assert.That(strongWins[0] + strongWins[1], Is.Zero);
        }

        [Test]
        public void ComputeDeltas_Draw_MovesNothingBetweenEqualPlayers()
        {
            int[] deltas = EloCalculator.ComputeDeltas(new[] { Human(0), Human(1) }, new[] { 21, 21 });

            Assert.That(deltas, Is.EqualTo(new[] { 0, 0 }));
        }

        [Test]
        public void ComputeDeltas_ThreePlayers_WinnerGainsMoreThanInTwoPlayerGame()
        {
            int[] three = EloCalculator.ComputeDeltas(new[] { Human(0), Human(1), Human(2) }, new[] { 30, 20, 10 });

            Assert.That(three, Is.EqualTo(new[] { 32, 0, -32 }));
            Assert.That(three.Sum(), Is.Zero);
        }

        [Test]
        public void ComputeDeltas_FourPlayers_WinnerBeatsThree()
        {
            int[] four = EloCalculator.ComputeDeltas(
                new[] { Human(0), Human(1), Human(2), Human(3) }, new[] { 30, 20, 10, 5 });

            Assert.That(four[0], Is.EqualTo(48));
            Assert.That(four[3], Is.EqualTo(-48));
            Assert.That(four.Sum(), Is.Zero);
        }

        [Test]
        public void ComputeDeltas_TiedLosers_ShareTheSameDelta()
        {
            int[] deltas = EloCalculator.ComputeDeltas(new[] { Human(0), Human(1), Human(2) }, new[] { 30, 15, 15 });

            Assert.That(deltas[1], Is.EqualTo(deltas[2]));
            Assert.That(deltas[0], Is.EqualTo(32));
        }

        [Test]
        public void ComputeDeltas_BotOpponent_GivesNoRating()
        {
            int[] deltas = EloCalculator.ComputeDeltas(new[] { Human(0), Bot(1) }, new[] { 30, 5 });

            Assert.That(deltas, Is.EqualTo(new[] { 0, 0 }));
        }

        [Test]
        public void ComputeDeltas_ThreePlayersWithOneBot_ComparesOnlyHumans()
        {
            int[] deltas = EloCalculator.ComputeDeltas(new[] { Human(0), Human(1), Bot(2) }, new[] { 10, 20, 30 });

            Assert.That(deltas, Is.EqualTo(new[] { -16, 16, 0 }));
        }

        [Test]
        public void ComputeDeltas_Teams_BothMembersGetTheSameChangeFromTheAverageRating()
        {
            // Bando 0: 1000 y 1200 (media 1100); bando 1: 1100 y 1100 (media 1100).
            int[] deltas = EloCalculator.ComputeDeltas(
                new[] { Human(0, 1000), Human(1, 1100), Human(0, 1200), Human(1, 1100) }, new[] { 30, 12 });

            Assert.That(deltas, Is.EqualTo(new[] { 16, -16, 16, -16 }));
        }

        [Test]
        public void ComputeDeltas_TeamWithBotPartner_UsesOnlyTheHuman()
        {
            int[] deltas = EloCalculator.ComputeDeltas(
                new[] { Human(0, 1000), Human(1, 1000), Bot(0), Human(1, 1000) }, new[] { 30, 12 });

            Assert.That(deltas[0], Is.EqualTo(16));
            Assert.That(deltas[2], Is.Zero);
        }

        [Test]
        public void ComputeDeltas_Abandon_LeaverLosesEvenWhenLeading()
        {
            int[] deltas = EloCalculator.ComputeDeltas(new[] { Human(0, abandoned: true), Human(1) }, new[] { 50, 3 });

            Assert.That(deltas, Is.EqualTo(new[] { -16, 16 }));
        }

        [Test]
        public void ComputeDeltas_Abandon_WeakLeaverStillNeverGains()
        {
            int[] deltas = EloCalculator.ComputeDeltas(
                new[] { Human(0, 800, true), Human(1, 800, true), Human(2, 1500) }, new[] { 0, 0, 0 });

            Assert.That(deltas[0], Is.LessThanOrEqualTo(0));
            Assert.That(deltas[1], Is.LessThanOrEqualTo(0));
            Assert.That(deltas[2], Is.GreaterThan(0));
        }

        [Test]
        public void ComputeDeltas_Abandon_ThreePlayers_RemainingHumansCompeteAmongThemselves()
        {
            // El asiento 1 se fue (llevaba la mejor puntuación); los otros dos juegan entre sí y ganan al fugado.
            int[] deltas = EloCalculator.ComputeDeltas(
                new[] { Human(0), Human(1, abandoned: true), Human(2) }, new[] { 20, 30, 25 });

            Assert.That(deltas, Is.EqualTo(new[] { 0, -32, 32 }));
        }

        [Test]
        public void ComputeDeltas_Abandon_Teams_PartnerKeepsRatingAndOpponentsWin()
        {
            int[] deltas = EloCalculator.ComputeDeltas(
                new[] { Human(0, abandoned: true), Human(1), Human(0), Human(1) }, new[] { 40, 10 });

            Assert.That(deltas[0], Is.EqualTo(-16));
            Assert.That(deltas[2], Is.Zero);
            Assert.That(deltas[1], Is.EqualTo(16));
            Assert.That(deltas[3], Is.EqualTo(16));
        }

        [Test]
        public void ComputeDeltas_OnlyOneHumanSide_ChangesNothing()
        {
            int[] deltas = EloCalculator.ComputeDeltas(
                new[] { Human(0), Bot(1), Human(0), Bot(1) }, new[] { 30, 12 });

            Assert.That(deltas, Is.EqualTo(new[] { 0, 0, 0, 0 }));
        }

        [Test]
        public void Apply_NeverGoesBelowZero()
        {
            Assert.That(EloCalculator.Apply(10, -50), Is.Zero);
            Assert.That(EloCalculator.Apply(1000, 16), Is.EqualTo(1016));
        }

        [Test]
        public void AbandonmentPolicy_ContinuesOnlyWithTwoOrMoreHumansLeft()
        {
            Assert.That(AbandonmentPolicy.CanContinue(1), Is.False);
            Assert.That(AbandonmentPolicy.CanContinue(2), Is.True);
            Assert.That(AbandonmentPolicy.CanContinue(3), Is.True);
        }
    }
}
