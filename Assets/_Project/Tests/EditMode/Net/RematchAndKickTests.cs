using System.Collections.Generic;
using Escoba.Net;
using NUnit.Framework;
using static Escoba.Tests.EditMode.TestGame;

namespace Escoba.Tests.EditMode
{
    /// <summary>Revancha online (todos la piden, el host la inicia) y expulsión por inactividad.</summary>
    public class RematchAndKickTests
    {
        [Test]
        public void Host_WhenEveryRemoteAsksForRematch_ReportsItAndAnnouncesTheStart()
        {
            var match = new OnlineMatchHarness(Rules(3), 60);
            var asked = new List<int>();
            match.Host.RematchRequested += asked.Add;
            int started = 0;
            match.Clients[1].RematchStarted += () => started++;
            match.Clients[2].RematchStarted += () => started++;

            match.Clients[1].SendRematchRequest();
            match.Network.DeliverAll();
            Assert.That(match.Host.AllRemotesWantRematch, Is.False);

            match.Clients[2].SendRematchRequest();
            match.Network.DeliverAll();
            Assert.That(match.Host.AllRemotesWantRematch, Is.True);
            Assert.That(asked, Is.EqualTo(new[] { 1, 2 }));

            match.Host.StartRematch();
            match.Network.DeliverAll();
            Assert.That(started, Is.EqualTo(2));
        }

        [Test]
        public void Host_RepeatedRematchRequests_AreCountedOnce()
        {
            var match = new OnlineMatchHarness(Rules(2), 61);
            int asked = 0;
            match.Host.RematchRequested += _ => asked++;

            match.Clients[1].SendRematchRequest();
            match.Clients[1].SendRematchRequest();
            match.Network.DeliverAll();

            Assert.That(asked, Is.EqualTo(1));
        }

        [Test]
        public void Host_WhenAPlayerLeavesAfterAsking_NoLongerCountsItsVote()
        {
            var match = new OnlineMatchHarness(Rules(3), 62);
            match.Clients[1].SendRematchRequest();
            match.Network.DeliverAll();

            match.Network.Disconnect(match.Transports[1].LocalPeerId);
            match.Clients[2].SendRematchRequest();
            match.Network.DeliverAll();

            // Solo queda un remoto conectado y ya ha votado.
            Assert.That(match.Host.AllRemotesWantRematch, Is.True);
        }

        [Test]
        public void Host_Abandon_TellsTheKickedPlayerAndTheOthers()
        {
            var match = new OnlineMatchHarness(Rules(3), 63);
            var kicked = new List<MatchInterruption>();
            var other = new List<MatchInterruption>();
            var vacated = new List<int>();
            match.Clients[1].Interrupted += kicked.Add;
            match.Clients[2].Interrupted += other.Add;
            match.Host.SeatVacated += vacated.Add;

            match.Host.Abandon(1);
            match.Network.DeliverAll();

            Assert.That(vacated, Is.EqualTo(new[] { 1 }));
            Assert.That(kicked.Count, Is.EqualTo(1));
            Assert.That(kicked[0].Seat, Is.EqualTo(1));
            Assert.That(other.Count, Is.EqualTo(1));
            Assert.That(other[0].Reason, Is.EqualTo(InterruptionReason.PlayerAbandoned));
            Assert.That(other[0].Seat, Is.EqualTo(1));
        }

        [Test]
        public void Host_AfterDetach_IgnoresMessagesAndDisconnections()
        {
            var match = new OnlineMatchHarness(Rules(2), 64);
            int asked = 0;
            int vacated = 0;
            match.Host.RematchRequested += _ => asked++;
            match.Host.SeatVacated += _ => vacated++;
            match.Host.Detach();

            match.Clients[1].SendRematchRequest();
            match.Network.DeliverAll();
            match.Network.Disconnect(match.Transports[1].LocalPeerId);

            Assert.That(asked, Is.Zero);
            Assert.That(vacated, Is.Zero);
        }

        [Test]
        public void NetCodec_RematchMessages_RoundTrip()
        {
            Assert.That(NetCodec.Deserialize(NetCodec.Serialize(new RematchMessage())), Is.TypeOf<RematchMessage>());
            Assert.That(NetCodec.Deserialize(NetCodec.Serialize(new RematchStartMessage())), Is.TypeOf<RematchStartMessage>());
        }

        [Test]
        public void RoomInfo_Quick_IsKeptWhenThePlayersChange()
        {
            var room = new RoomInfo("ABCDE", "Ana", 2, 1, false, 0, true);

            Assert.That(room.Quick, Is.True);
            Assert.That(room.WithPlayers(2).Quick, Is.True);
            Assert.That(new RoomInfo("ABCDE", "Ana", 2, 1, false, 0).Quick, Is.False);
        }
    }
}
