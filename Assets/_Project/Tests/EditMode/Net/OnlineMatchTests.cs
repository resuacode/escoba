using System.Collections.Generic;
using System.Linq;
using Escoba.AI;
using Escoba.Core;
using Escoba.Net;
using NUnit.Framework;
using static Escoba.Tests.EditMode.TestGame;

namespace Escoba.Tests.EditMode
{
    /// <summary>Partida online en memoria: host autoritativo + clientes sin motor.</summary>
    public class OnlineMatchTests
    {
        [TestCase(2, false, 1UL)]
        [TestCase(2, false, 2UL)]
        [TestCase(3, false, 3UL)]
        [TestCase(4, false, 4UL)]
        [TestCase(4, true, 5UL)]
        public void OnlineGame_SameSeedAndBots_EndsLikeTheLocalGame(int players, bool teams, ulong seed)
        {
            RulesConfig rules = Rules(players, teams);
            var match = new OnlineMatchHarness(rules, seed);

            match.PlayToEnd();

            Assert.That(match.Engine.State.ComputeHash(), Is.EqualTo(OnlineMatchHarness.PlayLocalHash(rules, seed)));
        }

        [TestCase(2, false)]
        [TestCase(4, true)]
        public void OnlineGame_WithSmartBots_EndsLikeTheLocalGame(int players, bool teams)
        {
            RulesConfig rules = Rules(players, teams);
            rules.TargetScore = 15;
            System.Func<int, IBotStrategy> bots = seat => seat % 2 == 0 ? (IBotStrategy)new MediumBot() : new EasyBot();
            var match = new OnlineMatchHarness(rules, 21, bots);

            match.PlayToEnd();

            Assert.That(match.Engine.State.ComputeHash(), Is.EqualTo(OnlineMatchHarness.PlayLocalHash(rules, 21, bots)));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void OnlineGame_ClientsNeverReceiveHiddenInformation(int players)
        {
            var match = new OnlineMatchHarness(Rules(players), 8);

            match.PlayToEnd();

            for (int seat = 1; seat < players; seat++)
            {
                List<GameEvent> received = match.ReceivedByClient[seat];
                Assert.That(received, Is.Not.Empty);
                Assert.That(received.All(e => e.IsPrivateTo == -1 || e.IsPrivateTo == seat), Is.True,
                    "El asiento " + seat + " ha recibido un evento privado de otro asiento.");
                Assert.That(received.OfType<HandDealtEvent>().All(h => h.Seat == seat), Is.True);
                Assert.That(received.OfType<HiddenHandDealtEvent>().All(h => h.Seat != seat && h.Count == 3), Is.True,
                    "Las manos ajenas llegan solo como recuento.");
                Assert.That(received.OfType<HiddenHandDealtEvent>().Select(h => h.Seat).Distinct().Count(), Is.EqualTo(players - 1));
                Assert.That(match.Views[seat].All(v => v.Seat == seat), Is.True);
            }
        }

        [Test]
        public void OnlineGame_ClientViewsMatchTheEngineAfterEveryUpdate()
        {
            var match = new OnlineMatchHarness(Rules(3), 14);
            match.Start();

            for (int i = 0; i < 40 && match.Engine.State.Phase == GamePhase.Playing; i++)
            {
                match.Step();
                for (int seat = 1; seat < 3; seat++)
                {
                    PlayerView mine = match.Clients[seat].LastView;
                    PlayerView truth = match.Engine.GetView(seat);
                    Assert.That(mine.Hand.Select(c => c.Id), Is.EqualTo(truth.Hand.Select(c => c.Id)));
                    Assert.That(mine.Table.Select(c => c.Id), Is.EqualTo(truth.Table.Select(c => c.Id)));
                    Assert.That(mine.HandCounts, Is.EqualTo(truth.HandCounts));
                    Assert.That(mine.DeckCount, Is.EqualTo(truth.DeckCount));
                    Assert.That(mine.CurrentSeat, Is.EqualTo(truth.CurrentSeat));
                }
            }
        }

        [Test]
        public void OnlineGame_MessagesFitInADefaultFusionRpc()
        {
            // Fusion 2 admite 512 bytes por RPC por defecto; el mayor mensaje de una partida
            // de 4 jugadores (fin de ronda con puntuación de todos) debe caber.
            var match = new OnlineMatchHarness(Rules(4), 6);

            match.PlayToEnd();

            Assert.That(match.MaxMessageBytes, Is.LessThan(512));
        }

        [Test]
        public void Client_ReceivesItsSeatWhenJoining()
        {
            var match = new OnlineMatchHarness(Rules(3), 1);

            match.Network.DeliverAll();

            Assert.That(match.Clients[1].Seat, Is.EqualTo(1));
            Assert.That(match.Clients[2].Seat, Is.EqualTo(2));
        }

        // ---- Jugadas rechazadas ----

        private static OnlineMatchHarness StartedMatch(int players = 2, ulong seed = 12)
        {
            var match = new OnlineMatchHarness(Rules(players), seed) { AutoPlay = false };
            match.Start();
            return match;
        }

        private static int SeatToMoveRemote(OnlineMatchHarness match)
        {
            // Avanza (el host juega su bot) hasta que le toca a un asiento remoto.
            while (match.Engine.State.CurrentSeat == 0)
            {
                match.Step();
            }

            return match.Engine.State.CurrentSeat;
        }

        [Test]
        public void Host_RejectsCommandWithAnotherSeat_AndKeepsState()
        {
            OnlineMatchHarness match = StartedMatch(3);
            int remote = SeatToMoveRemote(match);
            int other = remote == 1 ? 2 : 1;
            ulong before = match.Engine.State.ComputeHash();
            var errors = new List<CommandError>();
            match.Clients[remote].CommandRejected += errors.Add;
            Card card = match.Clients[remote].LastView.Hand[0];

            match.Clients[remote].SendCommand(PlayCardCommand.Drop(other, card));
            match.Network.DeliverAll();

            Assert.That(errors, Is.EqualTo(new[] { CommandError.InvalidSeat }));
            Assert.That(match.Host.RejectedCount, Is.EqualTo(1));
            Assert.That(match.Engine.State.ComputeHash(), Is.EqualTo(before));
        }

        [Test]
        public void Host_RejectsCardNotInHand()
        {
            OnlineMatchHarness match = StartedMatch();
            int remote = SeatToMoveRemote(match);
            var errors = new List<CommandError>();
            match.Clients[remote].CommandRejected += errors.Add;
            Card notMine = Enumerable.Range(0, Card.DeckSize).Select(Card.FromId)
                .First(c => !match.Clients[remote].LastView.Hand.Contains(c));

            match.Clients[remote].SendCommand(PlayCardCommand.Drop(remote, notMine));
            match.Network.DeliverAll();

            Assert.That(errors, Is.EqualTo(new[] { CommandError.CardNotInHand }));
        }

        [Test]
        public void Host_RejectsCommandOutOfTurn()
        {
            OnlineMatchHarness match = StartedMatch();
            // Le toca al host (asiento 0) o, si empieza el remoto, esperamos a que juegue el host.
            while (match.Engine.State.CurrentSeat != 0)
            {
                match.Step();
            }

            var errors = new List<CommandError>();
            match.Clients[1].CommandRejected += errors.Add;
            Card card = match.Clients[1].LastView.Hand[0];

            match.Clients[1].SendCommand(PlayCardCommand.Drop(1, card));
            match.Network.DeliverAll();

            Assert.That(errors, Is.EqualTo(new[] { CommandError.NotYourTurn }));
        }

        [Test]
        public void Host_AcceptsAnEarlyCommandAndPlaysItWhenAsked()
        {
            // El cliente responde en cuanto recibe el evento, antes de que el host pida su jugada.
            var match = new OnlineMatchHarness(Rules(2), 33) { AutoPlay = false };
            match.Start();
            while (match.Engine.State.CurrentSeat != 1)
            {
                match.Step();
            }

            PlayerView view = match.Clients[1].LastView;
            Assert.That(view.IsMyTurn, Is.True);
            PlayCardCommand move = new EasyBot().ChooseCommand(view, new Pcg32Random(1));

            match.Clients[1].SendCommand(move); // ¡antes de RequestCommand!
            match.Network.DeliverAll();
            PlayCardCommand received = null;
            match.ControllerOf(1).RequestCommand(match.Engine.GetView(1), c => received = c);

            Assert.That(match.Host.RejectedCount, Is.EqualTo(0));
            Assert.That(received, Is.Not.Null);
            Assert.That(received.CardId, Is.EqualTo(move.CardId));
        }

        // ---- Mensajes inválidos y pares desconocidos ----

        [Test]
        public void Host_IgnoresMalformedMessages()
        {
            OnlineMatchHarness match = StartedMatch();
            INetworkTransport intruder = match.Network.CreatePeer();
            ulong before = match.Engine.State.ComputeHash();

            intruder.Send(OnlineMatchHarness.HostPeer, new byte[] { 1, 3, 0 });
            intruder.Send(OnlineMatchHarness.HostPeer, NetCodec.Serialize(PlayMessage(0)));
            match.Network.DeliverAll();

            Assert.That(match.Engine.State.ComputeHash(), Is.EqualTo(before));
            Assert.That(match.Host.RejectedCount, Is.EqualTo(0), "Un par sin asiento no recibe ni respuesta.");
        }

        private static PlayCardMessage PlayMessage(int seat) => new PlayCardMessage(new PlayCardCommand(seat, 0));

        [Test]
        public void Host_CountsMalformedMessagesFromAnAssignedPeer()
        {
            OnlineMatchHarness match = StartedMatch();
            ulong before = match.Engine.State.ComputeHash();

            match.Transports[1].Send(OnlineMatchHarness.HostPeer, new byte[] { 1, 3, 0 });
            match.Network.DeliverAll();

            Assert.That(match.Host.MalformedCount, Is.EqualTo(1));
            Assert.That(match.Engine.State.ComputeHash(), Is.EqualTo(before));
        }

        [Test]
        public void Client_IgnoresMessagesNotFromTheHost()
        {
            var network = new LocalNetwork();
            INetworkTransport host = network.CreatePeer();
            INetworkTransport clientTransport = network.CreatePeer();
            INetworkTransport impostor = network.CreatePeer();
            var client = new ClientSession(clientTransport, host.LocalPeerId);

            impostor.Send(clientTransport.LocalPeerId, NetCodec.Serialize(new SeatAssignedMessage(1)));
            network.DeliverAll();

            Assert.That(client.Seat, Is.EqualTo(-1));
        }

        [Test]
        public void Client_CountsMalformedHostMessages()
        {
            var network = new LocalNetwork();
            INetworkTransport host = network.CreatePeer();
            INetworkTransport clientTransport = network.CreatePeer();
            var client = new ClientSession(clientTransport, host.LocalPeerId);

            host.Send(clientTransport.LocalPeerId, new byte[] { 1, 2, 3 });
            network.DeliverAll();

            Assert.That(client.MalformedCount, Is.EqualTo(1));
        }

        // ---- Abandono y reconexión ----

        [Test]
        public void Host_NotifiesVacatedSeat_AndFallbackBotFinishesTheGame()
        {
            var match = new OnlineMatchHarness(Rules(2), 40);
            var vacated = new List<int>();
            match.Host.SeatVacated += vacated.Add;
            match.Start();
            for (int i = 0; i < 4; i++)
            {
                match.Step();
            }

            match.Network.Disconnect(1);
            match.AutoPlay = false;
            Assert.That(vacated, Is.EqualTo(new[] { 1 }));
            var remote = (RemoteController)match.ControllerOf(1);
            remote.SetFallback(new AIController(new MediumBot(), new Pcg32Random(3)));

            for (int i = 0; i < 5000 && match.Engine.State.Phase != GamePhase.GameOver; i++)
            {
                match.Step();
            }

            Assert.That(remote.HasFallback, Is.True);
            Assert.That(match.Engine.State.Phase, Is.EqualTo(GamePhase.GameOver));
        }

        [Test]
        public void SetFallback_WhileWaiting_AnswersThePendingRequest()
        {
            var match = new OnlineMatchHarness(Rules(2), 41) { AutoPlay = false };
            match.Start();
            while (match.Engine.State.CurrentSeat != 1)
            {
                match.Step();
            }

            var remote = (RemoteController)match.ControllerOf(1);
            PlayCardCommand answer = null;
            remote.RequestCommand(match.Engine.GetView(1), c => answer = c);
            Assert.That(answer, Is.Null);

            remote.SetFallback(new AIController(new EasyBot(), new Pcg32Random(1)));

            Assert.That(answer, Is.Not.Null);
            Assert.That(match.Engine.Validate(answer).IsValid, Is.True);
        }

        [Test]
        public void Resync_ResendsSeatAndCurrentViewWithoutEvents()
        {
            var match = new OnlineMatchHarness(Rules(2), 50);
            match.Start();
            for (int i = 0; i < 3; i++)
            {
                match.Step();
            }

            int updatesBefore = match.Views[1].Count;
            int eventsBefore = match.ReceivedByClient[1].Count;

            match.Host.Resync(1);
            match.Network.DeliverAll();

            Assert.That(match.Views[1].Count, Is.EqualTo(updatesBefore + 1));
            Assert.That(match.ReceivedByClient[1].Count, Is.EqualTo(eventsBefore));
            Assert.That(match.Clients[1].LastView.Hand.Select(c => c.Id),
                Is.EqualTo(match.Engine.GetView(1).Hand.Select(c => c.Id)));
        }

        [Test]
        public void AddRemote_InvalidOrDuplicateSeat_Throws()
        {
            var network = new LocalNetwork();
            INetworkTransport hostTransport = network.CreatePeer();
            var engine = new GameEngine(Rules(2), 1);
            var host = new HostSession(engine, hostTransport);

            Assert.Throws<System.ArgumentOutOfRangeException>(() => host.AddRemote(1, 2));
            host.AddRemote(1, 1);
            Assert.Throws<System.InvalidOperationException>(() => host.AddRemote(2, 1));
            Assert.Throws<System.InvalidOperationException>(() => host.AddRemote(1, 0));
        }
    }
}
