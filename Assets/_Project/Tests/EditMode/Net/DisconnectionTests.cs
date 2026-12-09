using System.Collections.Generic;
using Escoba.AI;
using Escoba.Core;
using Escoba.Net;
using NUnit.Framework;
using static Escoba.Tests.EditMode.TestGame;

namespace Escoba.Tests.EditMode
{
    /// <summary>Política de desconexión: la partida online se interrumpe y todos saben por qué.</summary>
    public class DisconnectionTests
    {
        private static List<MatchInterruption> Listen(ClientSession client)
        {
            var list = new List<MatchInterruption>();
            client.Interrupted += list.Add;
            return list;
        }

        [Test]
        public void Client_WhenHostLeaves_ReportsHostLeft()
        {
            var match = new OnlineMatchHarness(Rules(2), 50);
            List<MatchInterruption> seen = Listen(match.Clients[1]);

            match.Network.Disconnect(OnlineMatchHarness.HostPeer);

            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Reason, Is.EqualTo(InterruptionReason.HostLeft));
        }

        [Test]
        public void Client_WhenAnotherPlayerLeaves_ReportsWhichSeatAbandonedWithoutInterrupting()
        {
            var match = new OnlineMatchHarness(Rules(3), 51);
            List<MatchInterruption> interruptions = Listen(match.Clients[2]);
            var left = new List<int>();
            match.Clients[2].SeatAbandoned += left.Add;

            match.Network.Disconnect(match.Transports[1].LocalPeerId);
            match.Network.DeliverAll();

            Assert.That(left, Is.EqualTo(new[] { 1 }));
            Assert.That(interruptions, Is.Empty);
        }

        [Test]
        public void Match_WhenAPlayerLeavesAndABotTakesOver_FinishesForTheRemainingPlayers()
        {
            var match = new OnlineMatchHarness(Rules(3), 55);
            var vacated = new List<int>();
            match.Host.SeatVacated += vacated.Add;
            match.Start();

            match.Network.Disconnect(match.Transports[1].LocalPeerId);
            match.Network.DeliverAll();
            ((RemoteController)match.ControllerOf(1)).SetFallback(
                new AIController(BotFactory.Create(BotDifficulty.Medium), new Pcg32Random(77UL)));
            int viewsOfLeaver = match.Views[1].Count;
            int viewsOfOther = match.Views[2].Count;
            for (int i = 0; i < 5000 && match.Engine.State.Phase != GamePhase.GameOver; i++)
            {
                match.Step();
            }

            Assert.That(match.Engine.State.Phase, Is.EqualTo(GamePhase.GameOver));
            Assert.That(vacated, Is.EqualTo(new[] { 1 }));
            Assert.That(match.Views[1].Count, Is.EqualTo(viewsOfLeaver), "Quien se fue no recibe más actualizaciones.");
            Assert.That(match.Views[2].Count, Is.GreaterThan(viewsOfOther));
        }

        [Test]
        public void Client_WhenItLosesItsConnection_ReportsConnectionLost()
        {
            var match = new OnlineMatchHarness(Rules(2), 52);
            List<MatchInterruption> seen = Listen(match.Clients[1]);

            match.Network.LoseConnection(match.Transports[1].LocalPeerId);

            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Reason, Is.EqualTo(InterruptionReason.ConnectionLost));
        }

        [Test]
        public void Client_ReportsOnlyTheFirstInterruption()
        {
            var match = new OnlineMatchHarness(Rules(3), 53);
            List<MatchInterruption> seen = Listen(match.Clients[2]);

            match.Network.Disconnect(OnlineMatchHarness.HostPeer);
            match.Network.LoseConnection(match.Transports[2].LocalPeerId);

            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Reason, Is.EqualTo(InterruptionReason.HostLeft));
        }

        [Test]
        public void Client_AfterDetach_IgnoresDisconnections()
        {
            var match = new OnlineMatchHarness(Rules(2), 54);
            List<MatchInterruption> seen = Listen(match.Clients[1]);
            match.Clients[1].Detach();

            match.Network.Disconnect(OnlineMatchHarness.HostPeer);

            Assert.That(seen, Is.Empty);
        }

        [Test]
        public void AbandonedMessage_RoundTripsAndRejectsInvalidSeats()
        {
            NetMessage decoded = NetCodec.Deserialize(NetCodec.Serialize(new AbandonedMessage(2)));

            Assert.That(((AbandonedMessage)decoded).Seat, Is.EqualTo(2));
            byte[] bad = NetCodec.Serialize(new AbandonedMessage(2));
            bad[bad.Length - 1] = 9;
            Assert.Throws<NetProtocolException>(() => NetCodec.Deserialize(bad));
        }
    }
}
