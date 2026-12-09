using System.Collections.Generic;
using System.Linq;
using Escoba.Core;
using Escoba.Net;
using NUnit.Framework;

namespace Escoba.Tests.EditMode
{
    /// <summary>Sala de espera online (host y clientes) y códigos de sala.</summary>
    public class LobbyTests
    {
        private sealed class Room
        {
            public Room(int capacity = 4, bool teams = false, int clients = 0, string hostName = "Ana")
            {
                Network = new LocalNetwork();
                HostTransport = Network.CreatePeer();
                Host = new LobbyHost(HostTransport, capacity, teams, 1, hostName);
                for (int i = 0; i < clients; i++)
                {
                    AddClient("Cli" + (i + 1));
                }
            }

            public LocalNetwork Network { get; }

            public INetworkTransport HostTransport { get; }

            public LobbyHost Host { get; }

            public List<LobbyClient> Clients { get; } = new List<LobbyClient>();

            public List<INetworkTransport> Transports { get; } = new List<INetworkTransport>();

            public LobbyClient AddClient(string name)
            {
                INetworkTransport transport = Network.CreatePeer();
                var client = new LobbyClient(transport, HostTransport.LocalPeerId, name);
                Transports.Add(transport);
                Clients.Add(client);
                client.Join();
                Network.DeliverAll();
                return client;
            }
        }

        // ---- Código de sala ----

        [Test]
        public void RoomCode_Generate_HasFiveAllowedCharsAndIsDeterministic()
        {
            string a = RoomCode.Generate(new Pcg32Random(5));
            string b = RoomCode.Generate(new Pcg32Random(5));

            Assert.That(a, Has.Length.EqualTo(RoomCode.Length));
            Assert.That(a, Is.EqualTo(b));
            Assert.That(a.All(c => RoomCode.Alphabet.Contains(c)), Is.True);
            Assert.That(RoomCode.Normalize(a), Is.EqualTo(a));
        }

        [Test]
        public void RoomCode_Alphabet_HasNoConfusingCharacters()
        {
            foreach (char c in "01OI")
            {
                Assert.That(RoomCode.Alphabet, Does.Not.Contain(c.ToString()));
            }
        }

        [TestCase("abcde", "ABCDE")]
        [TestCase(" ab-cd e ", "ABCDE")]
        [TestCase("k7m2p", "K7M2P")]
        public void RoomCode_Normalize_AcceptsLowercaseAndSeparators(string input, string expected)
        {
            Assert.That(RoomCode.Normalize(input), Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("ABCD")]
        [TestCase("ABCDEF")]
        [TestCase("ABCD0")]
        [TestCase("ABCDI")]
        [TestCase("AB!DE")]
        public void RoomCode_Normalize_RejectsInvalidCodes(string input)
        {
            Assert.That(RoomCode.Normalize(input), Is.Null);
        }

        [Test]
        public void RoomCode_SessionName_IsPrefixedAndRejectsInvalid()
        {
            Assert.That(RoomCode.SessionName("abcde"), Is.EqualTo("escoba-ABCDE"));
            Assert.Throws<System.ArgumentException>(() => RoomCode.SessionName("nope"));
        }

        // ---- Protocolo ----

        [Test]
        public void Codec_LobbyMessages_RoundTrip()
        {
            var state = (LobbyStateMessage)NetCodec.Deserialize(NetCodec.Serialize(
                new LobbyStateMessage(4, true, 2, 1, new[] { "Ana", "", "Luis" })));
            var start = (LobbyStartMessage)NetCodec.Deserialize(NetCodec.Serialize(
                new LobbyStartMessage(3, false, 0, 2, new[] { true, true, true }, new[] { "A", "B", "C" })));
            var hello = (LobbyHelloMessage)NetCodec.Deserialize(NetCodec.Serialize(new LobbyHelloMessage("Mª José")));
            var rejected = (LobbyRejectedMessage)NetCodec.Deserialize(NetCodec.Serialize(new LobbyRejectedMessage(LobbyError.RoomFull)));

            Assert.That(state.Capacity, Is.EqualTo(4));
            Assert.That(state.Teams, Is.True);
            Assert.That(state.PresetIndex, Is.EqualTo(2));
            Assert.That(state.YourSeat, Is.EqualTo(1));
            Assert.That(state.Names, Is.EqualTo(new[] { "Ana", "", "Luis" }));
            Assert.That(start.YourSeat, Is.EqualTo(2));
            Assert.That(start.IsHuman, Is.EqualTo(new[] { true, true, true }));
            Assert.That(start.Names, Is.EqualTo(new[] { "A", "B", "C" }));
            Assert.That(hello.Name, Is.EqualTo("Mª José"));
            Assert.That(rejected.Error, Is.EqualTo(LobbyError.RoomFull));
        }

        [Test]
        public void Codec_LobbyHello_SanitizesTheReceivedName()
        {
            byte[] data = NetCodec.Serialize(new LobbyHelloMessage("<b>Ana</b> con un nombre larguísimo"));

            var hello = (LobbyHelloMessage)NetCodec.Deserialize(data);

            Assert.That(hello.Name, Does.Not.Contain("<"));
            Assert.That(hello.Name.Length, Is.LessThanOrEqualTo(PlayerNameRules.MaxLength));
        }

        [Test]
        public void Codec_LobbyStart_WithInconsistentDataIsRejected()
        {
            // Asiento propio fuera de la sala.
            byte[] outOfRange = NetCodec.Serialize(new LobbyStartMessage(2, false, 0, 1, new[] { true, true }, new[] { "A", "B" }));
            outOfRange[5] = 7; // yourSeat (version, tipo, capacidad, parejas, preset, asiento)
            // Parejas con 3 jugadores.
            byte[] teams = NetCodec.Serialize(new LobbyStartMessage(3, false, 0, 0, new[] { true, true, true }, new[] { "A", "B", "C" }));
            teams[3] = 1; // parejas = true

            Assert.Throws<NetProtocolException>(() => NetCodec.Deserialize(outOfRange));
            Assert.Throws<NetProtocolException>(() => NetCodec.Deserialize(teams));
        }

        [Test]
        public void Deserialize_EveryTruncationOfLobbyMessages_ThrowsProtocolException()
        {
            var messages = new NetMessage[]
            {
                new LobbyHelloMessage("Ana"),
                new LobbyStateMessage(3, false, 0, 1, new[] { "A", "B" }),
                new LobbyStartMessage(2, false, 0, 1, new[] { true, true }, new[] { "A", "B" }),
                new LobbyRejectedMessage(LobbyError.AlreadyStarted),
            };

            foreach (NetMessage message in messages)
            {
                byte[] valid = NetCodec.Serialize(message);
                for (int length = 0; length < valid.Length; length++)
                {
                    byte[] cut = valid.Take(length).ToArray();
                    Assert.Throws<NetProtocolException>(() => NetCodec.Deserialize(cut), message.GetType().Name + " longitud " + length);
                }
            }
        }

        // ---- Sala ----

        [Test]
        public void Host_StartsAloneInTheRoom_AndCannotStart()
        {
            var room = new Room();

            Assert.That(room.Host.HumanCount, Is.EqualTo(1));
            Assert.That(room.Host.Names, Is.EqualTo(new[] { "Ana" }));
            Assert.That(room.Host.CanStart, Is.False);
            Assert.Throws<System.InvalidOperationException>(() => room.Host.Start());
        }

        [Test]
        public void Clients_JoinInOrder_AndEveryoneSeesTheSameList()
        {
            var room = new Room(clients: 2);

            Assert.That(room.Host.Names, Is.EqualTo(new[] { "Ana", "Cli1", "Cli2" }));
            Assert.That(room.Clients[0].Names, Is.EqualTo(new[] { "Ana", "Cli1", "Cli2" }));
            Assert.That(room.Clients[1].Names, Is.EqualTo(new[] { "Ana", "Cli1", "Cli2" }));
            Assert.That(room.Clients[0].Seat, Is.EqualTo(1));
            Assert.That(room.Clients[1].Seat, Is.EqualTo(2));
            Assert.That(room.Clients[1].Capacity, Is.EqualTo(4));
            Assert.That(room.Clients[1].PresetIndex, Is.EqualTo(1));
            Assert.That(room.Host.CanStart, Is.True);
        }

        [Test]
        public void Client_JoiningAFullRoom_IsRejected()
        {
            var room = new Room(capacity: 2, clients: 1);
            LobbyError? error = null;
            INetworkTransport extra = room.Network.CreatePeer();
            var late = new LobbyClient(extra, room.HostTransport.LocalPeerId, "Tarde");
            late.Rejected += e => error = e;

            late.Join();
            room.Network.DeliverAll();

            Assert.That(error, Is.EqualTo(LobbyError.RoomFull));
            Assert.That(room.Host.Names, Is.EqualTo(new[] { "Ana", "Cli1" }));
        }

        [Test]
        public void Client_JoiningAfterTheStart_IsRejected()
        {
            var room = new Room(clients: 1);
            room.Host.Start();
            room.Network.DeliverAll();
            LobbyError? error = null;
            INetworkTransport extra = room.Network.CreatePeer();
            var late = new LobbyClient(extra, room.HostTransport.LocalPeerId, "Tarde");
            late.Rejected += e => error = e;

            late.Join();
            room.Network.DeliverAll();

            Assert.That(error, Is.EqualTo(LobbyError.AlreadyStarted));
        }

        [Test]
        public void Client_Leaving_RemovesItFromTheListAndFreesItsSeat()
        {
            var room = new Room(clients: 2);

            room.Network.Disconnect(room.Transports[0].LocalPeerId);
            room.Network.DeliverAll();

            Assert.That(room.Host.Names, Is.EqualTo(new[] { "Ana", "Cli2" }));
            Assert.That(room.Clients[1].Names, Is.EqualTo(new[] { "Ana", "Cli2" }));
            Assert.That(room.Clients[1].Seat, Is.EqualTo(1), "el siguiente sube de asiento");
        }

        [Test]
        public void Client_SayingHelloTwice_OnlyUpdatesItsName()
        {
            var room = new Room(clients: 1);

            room.Clients[0].Join();
            room.Network.DeliverAll();

            Assert.That(room.Host.HumanCount, Is.EqualTo(2));
        }

        [Test]
        public void HostLeaving_NotifiesClients()
        {
            var room = new Room(clients: 1);
            bool hostLeft = false;
            room.Clients[0].HostLeft += () => hostLeft = true;

            room.Network.Disconnect(room.HostTransport.LocalPeerId);

            Assert.That(hostLeft, Is.True);
        }

        [Test]
        public void Start_AssignsSeatsInJoinOrder_AndBotsFillTheRest()
        {
            var room = new Room(capacity: 4, clients: 2);
            var started = new List<LobbyStartInfo>();
            foreach (LobbyClient client in room.Clients)
            {
                client.Started += started.Add;
            }

            LobbyStartInfo host = room.Host.Start();
            room.Network.DeliverAll();

            Assert.That(host.LocalSeat, Is.EqualTo(0));
            Assert.That(host.IsHuman, Is.EqualTo(new[] { true, true, true, false }));
            Assert.That(host.Names, Is.EqualTo(new[] { "Ana", "Cli1", "Cli2", "" }));
            Assert.That(host.RemoteSeats[room.Transports[0].LocalPeerId], Is.EqualTo(1));
            Assert.That(host.RemoteSeats[room.Transports[1].LocalPeerId], Is.EqualTo(2));
            Assert.That(started.Select(s => s.LocalSeat), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(started.All(s => s.Capacity == 4 && s.IsHuman.SequenceEqual(host.IsHuman) && s.Names.SequenceEqual(host.Names)), Is.True);
            Assert.That(started.All(s => s.RemoteSeats.Count == 0), Is.True, "el cliente no conoce los pares");
        }

        [Test]
        public void Start_WithTeams_KeepsTheFlag()
        {
            var room = new Room(capacity: 4, teams: true, clients: 3);
            LobbyStartInfo received = null;
            room.Clients[2].Started += info => received = info;

            LobbyStartInfo host = room.Host.Start();
            room.Network.DeliverAll();

            Assert.That(host.Teams, Is.True);
            Assert.That(received.Teams, Is.True);
            Assert.That(received.LocalSeat, Is.EqualTo(3));
        }

        [Test]
        public void Host_ConstructorValidatesCapacityAndTeams()
        {
            var network = new LocalNetwork();
            INetworkTransport transport = network.CreatePeer();

            Assert.Throws<System.ArgumentOutOfRangeException>(() => new LobbyHost(transport, 1, false, 0, "A"));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new LobbyHost(transport, 5, false, 0, "A"));
            Assert.Throws<System.ArgumentException>(() => new LobbyHost(transport, 3, true, 0, "A"));
        }

        [Test]
        public void Host_IgnoresGarbageAndGameMessagesFromPeers()
        {
            var room = new Room(clients: 1);

            room.Transports[0].Send(room.HostTransport.LocalPeerId, new byte[] { 1, 2, 3, 4 });
            room.Transports[0].Send(room.HostTransport.LocalPeerId, NetCodec.Serialize(new SeatAssignedMessage(1)));
            room.Network.DeliverAll();

            Assert.That(room.Host.Names, Is.EqualTo(new[] { "Ana", "Cli1" }));
        }

        [Test]
        public void Client_IgnoresLobbyMessagesNotFromTheHost()
        {
            var network = new LocalNetwork();
            INetworkTransport host = network.CreatePeer();
            INetworkTransport clientTransport = network.CreatePeer();
            INetworkTransport impostor = network.CreatePeer();
            var client = new LobbyClient(clientTransport, host.LocalPeerId, "X");
            bool updated = false;
            client.Updated += () => updated = true;

            impostor.Send(clientTransport.LocalPeerId, NetCodec.Serialize(new LobbyStateMessage(2, false, 0, 1, new[] { "A", "B" })));
            network.DeliverAll();

            Assert.That(updated, Is.False);
            Assert.That(client.Seat, Is.EqualTo(-1));
        }

        [Test]
        public void GameSessions_IgnoreLobbyMessagesWithoutCountingThemAsMalformed()
        {
            var room = new Room(clients: 1);
            var engine = new GameEngine(Rules(), 1);
            var host = new HostSession(engine, room.HostTransport);
            host.AddRemote(room.Transports[0].LocalPeerId, 1);
            var clientSession = new ClientSession(room.Transports[0], room.HostTransport.LocalPeerId);

            room.Clients[0].Join();
            room.Host.Start();
            room.Network.DeliverAll();

            Assert.That(host.MalformedCount, Is.EqualTo(0));
            Assert.That(clientSession.MalformedCount, Is.EqualTo(0));
        }

        [Test]
        public void Host_SetVerifiedRating_ReplacesDeclaredLevelAndTellsClients()
        {
            string idA = new string('a', 32);
            string idB = new string('b', 32);
            var network = new LocalNetwork();
            INetworkTransport hostTransport = network.CreatePeer();
            var host = new LobbyHost(hostTransport, 2, false, 1, "Ana", 1500, idA);
            var client = new LobbyClient(network.CreatePeer(), hostTransport.LocalPeerId, "Beto", 2400, idB);
            client.Join();
            network.DeliverAll();
            Assert.That(client.Ratings[1], Is.EqualTo(2400));

            bool found = host.SetVerifiedRating(idB, 1016);
            network.DeliverAll();

            Assert.That(found, Is.True);
            Assert.That(host.Ratings[1], Is.EqualTo(1016));
            Assert.That(client.Ratings[1], Is.EqualTo(1016));
            Assert.That(host.SetVerifiedRating(new string('c', 32), 900), Is.False);
        }

        [Test]
        public void Host_JoinerWithBannedId_IsRejectedAndNotAdded()
        {
            string idA = new string('a', 32);
            string idB = new string('b', 32);
            var network = new LocalNetwork();
            INetworkTransport hostTransport = network.CreatePeer();
            var host = new LobbyHost(hostTransport, 2, false, 1, "Ana", 1000, idA, id => id == idB);
            var client = new LobbyClient(network.CreatePeer(), hostTransport.LocalPeerId, "Beto", 1000, idB);
            LobbyError? rejected = null;
            client.Rejected += e => rejected = e;

            client.Join();
            network.DeliverAll();

            Assert.That(rejected, Is.EqualTo(LobbyError.Banned));
            Assert.That(host.HumanCount, Is.EqualTo(1));
        }

        private static RulesConfig Rules() => new RulesConfig { PlayerCount = 2 };
    }
}
