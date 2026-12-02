using System.Collections.Generic;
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
        public void Client_WhenAnotherPlayerLeaves_ReportsWhichSeatAbandoned()
        {
            var match = new OnlineMatchHarness(Rules(3), 51);
            List<MatchInterruption> seen = Listen(match.Clients[2]);

            match.Network.Disconnect(match.Transports[1].LocalPeerId);
            match.Network.DeliverAll();

            Assert.That(seen.Count, Is.EqualTo(1));
            Assert.That(seen[0].Reason, Is.EqualTo(InterruptionReason.PlayerAbandoned));
            Assert.That(seen[0].Seat, Is.EqualTo(1));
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

            match.Network.Disconnect(match.Transports[1].LocalPeerId);
            match.Network.DeliverAll();
            match.Network.Disconnect(OnlineMatchHarness.HostPeer);

            Assert.That(seen.Count, Is.EqualTo(1));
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
