using System;
using System.Linq;
using Escoba.Core;
using NUnit.Framework;
using static Escoba.Tests.EditMode.TestGame;

namespace Escoba.Tests.EditMode
{
    public class ScriptedDealTests
    {
        private static ScriptedDeal ValidDeal() =>
            new ScriptedDeal(1, new[] { Cards("12e 5o 3c"), Cards("1b 11c 4e") }, Cards("5c 4o 6b 2e"));

        [Test]
        public void CreateScripted_ValidDeal_DealsExactlyTheScriptedCards()
        {
            GameEngine engine = GameEngine.CreateScripted(Rules(), 7, ValidDeal());

            var events = engine.StartGame();

            GameState state = engine.State;
            Assert.That(state.Dealer, Is.EqualTo(1));
            Assert.That(state.CurrentSeat, Is.EqualTo(0));
            Assert.That(state.GetHand(0), Is.EquivalentTo(Cards("12e 5o 3c")));
            Assert.That(state.GetHand(1), Is.EquivalentTo(Cards("1b 11c 4e")));
            Assert.That(state.Table, Is.EquivalentTo(Cards("5c 4o 6b 2e")));
            Assert.That(state.DeckCount, Is.EqualTo(30));
            Assert.That(state.TotalCardCount(), Is.EqualTo(40));
            Assert.That(events.OfType<HandDealtEvent>().Count(), Is.EqualTo(2));
            Assert.That(First<TableDealtEvent>(events).Cards, Is.EquivalentTo(Cards("5c 4o 6b 2e")));
        }

        [Test]
        public void CreateScripted_SameSeed_IsDeterministic()
        {
            GameEngine a = GameEngine.CreateScripted(Rules(), 7, ValidDeal());
            GameEngine b = GameEngine.CreateScripted(Rules(), 7, ValidDeal());
            a.StartGame();
            b.StartGame();

            Assert.That(a.State.ComputeHash(), Is.EqualTo(b.State.ComputeHash()));
        }

        [Test]
        public void CreateScripted_ScriptedLine_IsPlayableAndEndsWithEscoba()
        {
            GameEngine engine = GameEngine.CreateScripted(Rules(), 7, ValidDeal());
            engine.StartGame();

            engine.Apply(Capture(0, "12e", "5c"));
            engine.Apply(Drop(1, "1b"));
            engine.Apply(Capture(0, "5o", "4o 6b"));
            engine.Apply(Drop(1, "11c"));
            var events = engine.Apply(Capture(0, "3c", "2e 1b 11c"));

            Assert.That(First<CardsCapturedEvent>(events).IsEscoba, Is.True);
            Assert.That(engine.State.Table, Is.Empty);
            Assert.That(engine.State.GetSide(0).Escobas, Is.EqualTo(1));
        }

        [Test]
        public void CreateScripted_DuplicatedCard_Throws()
        {
            var deal = new ScriptedDeal(1, new[] { Cards("12e 5o 3c"), Cards("1b 11c 5o") }, Cards("5c 4o 6b 2e"));

            Assert.Throws<ArgumentException>(() => GameEngine.CreateScripted(Rules(), 1, deal));
        }

        [Test]
        public void CreateScripted_WrongHandSize_Throws()
        {
            var deal = new ScriptedDeal(1, new[] { Cards("12e 5o"), Cards("1b 11c 4e") }, Cards("5c 4o 6b 2e"));

            Assert.Throws<ArgumentException>(() => GameEngine.CreateScripted(Rules(), 1, deal));
        }

        [Test]
        public void CreateScripted_WrongTableSize_Throws()
        {
            var deal = new ScriptedDeal(1, new[] { Cards("12e 5o 3c"), Cards("1b 11c 4e") }, Cards("5c 4o 6b"));

            Assert.Throws<ArgumentException>(() => GameEngine.CreateScripted(Rules(), 1, deal));
        }

        [Test]
        public void CreateScripted_WrongPlayerCount_Throws()
        {
            Assert.Throws<ArgumentException>(() => GameEngine.CreateScripted(Rules(3), 1, ValidDeal()));
        }

        [Test]
        public void ScriptedDeal_InvalidDealer_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new ScriptedDeal(5, new[] { Cards("12e 5o 3c"), Cards("1b 11c 4e") }, Cards("5c 4o 6b 2e")));
        }
    }
}
