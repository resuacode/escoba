using System.Collections.Generic;
using System.Linq;
using Escoba.AI;
using Escoba.App;
using Escoba.Core;
using Escoba.Net;
using NUnit.Framework;
using UnityEngine;

namespace Escoba.Tests.EditMode
{
    /// <summary>Configuración de una partida online (host y cliente) y aviso de "listo" al host.</summary>
    public class OnlineConfigTests
    {
        private static OnlineLink HostLink(INetworkTransport transport, params int[] seats)
        {
            var remote = new Dictionary<int, int>();
            for (int i = 0; i < seats.Length; i++)
            {
                remote[100 + i] = seats[i];
            }

            return OnlineLink.ForHost(transport, remote);
        }

        [Test]
        public void MatchConfig_OnlineHost_MarksRemoteSeatsAndFillsTheRestWithBots()
        {
            RulesPreset preset = ScriptableObject.CreateInstance<RulesPreset>();
            try
            {
                var network = new LocalNetwork();
                OnlineLink link = HostLink(network.CreatePeer(), 1, 2);

                MatchConfig config = MatchConfig.OnlineHost(preset, BotDifficulty.Medium, 4, false, 0, link, null,
                    new[] { "Ana", "Luis", "Eva", "" });

                Assert.That(config.Seats, Is.EqualTo(new[] { SeatType.Human, SeatType.Remote, SeatType.Remote, SeatType.Bot }));
                Assert.That(config.PlayerNames.Take(3), Is.EqualTo(new[] { "Ana", "Luis", "Eva" }));
                Assert.That(config.PlayerNames[3], Is.Null, "sin nombre elegido");
                Assert.That(config.IsOnline, Is.True);
                Assert.That(config.IsOnlineClient, Is.False);
                Assert.That(config.HumanCount, Is.EqualTo(1));
                Assert.That(config.IsHotSeat, Is.False, "los remotos no obligan a pantalla de pase");
                Assert.That(config.WithSeed(5).Online, Is.SameAs(link));
            }
            finally
            {
                Object.DestroyImmediate(preset);
            }
        }

        [Test]
        public void MatchConfig_OnlineClient_HasNoPresetAndShowsBotsAsBots()
        {
            var network = new LocalNetwork();
            OnlineLink link = OnlineLink.ForClient(network.CreatePeer(), 0);

            MatchConfig config = MatchConfig.OnlineClient(4, true, 2, link,
                new[] { true, true, true, false }, new[] { "Ana", "Luis", "Eva", "" });

            Assert.That(config.Preset, Is.Null, "las reglas llegan del host");
            Assert.That(config.Seats, Is.EqualTo(new[] { SeatType.Remote, SeatType.Remote, SeatType.Human, SeatType.Bot }));
            Assert.That(config.Teams, Is.True);
            Assert.That(config.IsOnlineClient, Is.True);
            Assert.That(config.HumanCount, Is.EqualTo(1));
        }

        [Test]
        public void MatchConfig_OnlineClient_WithoutHumanFlags_ShowsOthersAsRemote()
        {
            var network = new LocalNetwork();
            OnlineLink link = OnlineLink.ForClient(network.CreatePeer(), 0);

            MatchConfig config = MatchConfig.OnlineClient(2, false, 1, link);

            Assert.That(config.Seats, Is.EqualTo(new[] { SeatType.Remote, SeatType.Human }));
        }

        [Test]
        public void PlayerNaming_RemoteSeatsAreNamedLikeHumans()
        {
            string[] names = PlayerNaming.SeatNames(new[] { SeatType.Human, SeatType.Remote, SeatType.Bot }, new[] { "Ana", "Luis", null });

            Assert.That(names[0], Is.EqualTo("Ana"));
            Assert.That(names[1], Is.EqualTo("Luis"));
            Assert.That(names[2], Is.Not.EqualTo("Luis"));
        }

        [Test]
        public void Host_TracksReadyRemotes_AndAnswersEachReadyWithTheSeat()
        {
            var network = new LocalNetwork();
            INetworkTransport hostTransport = network.CreatePeer();
            INetworkTransport clientTransport = network.CreatePeer();
            var engine = new GameEngine(new RulesConfig { PlayerCount = 2 }, 1);
            var host = new HostSession(engine, hostTransport);
            host.AddRemote(clientTransport.LocalPeerId, 1);
            var client = new ClientSession(clientTransport, hostTransport.LocalPeerId);
            var readySeats = new List<int>();
            host.RemoteReady += readySeats.Add;
            network.DeliverAll(); // SeatAssigned inicial

            Assert.That(host.AllRemotesReady, Is.False);
            Assert.That(host.IsReady(1), Is.False);

            client.SendReady();
            client.SendReady(); // El cliente repite el aviso hasta recibir respuesta.
            network.DeliverAll();

            Assert.That(host.AllRemotesReady, Is.True);
            Assert.That(host.IsReady(1), Is.True);
            Assert.That(readySeats, Is.EqualTo(new[] { 1 }), "el evento salta una sola vez");
            Assert.That(client.Seat, Is.EqualTo(1));
            Assert.That(host.MalformedCount, Is.EqualTo(0));
        }

        [Test]
        public void Host_ReadyFromAnUnassignedPeer_IsIgnored()
        {
            var network = new LocalNetwork();
            INetworkTransport hostTransport = network.CreatePeer();
            INetworkTransport stranger = network.CreatePeer();
            var engine = new GameEngine(new RulesConfig { PlayerCount = 2 }, 1);
            var host = new HostSession(engine, hostTransport);
            host.AddRemote(99, 1);
            var intruder = new ClientSession(stranger, hostTransport.LocalPeerId);

            intruder.SendReady();
            network.DeliverAll();

            Assert.That(host.IsReady(1), Is.False);
            Assert.That(host.AllRemotesReady, Is.False);
        }

        [Test]
        public void Codec_ReadyMessage_RoundTripsAndRejectsTrailingBytes()
        {
            byte[] data = NetCodec.Serialize(new ReadyMessage());

            Assert.That(NetCodec.Deserialize(data), Is.TypeOf<ReadyMessage>());
            Assert.Throws<NetProtocolException>(() => NetCodec.Deserialize(data.Concat(new byte[] { 0 }).ToArray()));
        }
    }
}
