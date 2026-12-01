using System;
using System.Collections.Generic;
using System.Linq;
using Escoba.AI;
using Escoba.Core;
using Escoba.Net;
using NUnit.Framework;
using static Escoba.Tests.EditMode.TestGame;

namespace Escoba.Tests.EditMode
{
    /// <summary>Serialización binaria de los mensajes de red.</summary>
    public class NetProtocolTests
    {
        private static byte[] RoundTrip(byte[] data) => NetCodec.Serialize(NetCodec.Deserialize(data));

        [Test]
        public void Codec_PlayCard_RoundTrips()
        {
            var command = new PlayCardCommand(2, 17, new[] { 3, 9, 22 });

            var decoded = (PlayCardMessage)NetCodec.Deserialize(NetCodec.Serialize(new PlayCardMessage(command)));

            Assert.That(decoded.Command.Seat, Is.EqualTo(2));
            Assert.That(decoded.Command.CardId, Is.EqualTo(17));
            Assert.That(decoded.Command.CaptureIds, Is.EqualTo(new[] { 3, 9, 22 }));
        }

        [Test]
        public void Codec_SeatAssignedAndRejected_RoundTrip()
        {
            var seat = (SeatAssignedMessage)NetCodec.Deserialize(NetCodec.Serialize(new SeatAssignedMessage(3)));
            var rejected = (RejectedMessage)NetCodec.Deserialize(NetCodec.Serialize(new RejectedMessage(CommandError.CaptureIsMandatory)));

            Assert.That(seat.Seat, Is.EqualTo(3));
            Assert.That(rejected.Error, Is.EqualTo(CommandError.CaptureIsMandatory));
        }

        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(4, false)]
        [TestCase(4, true)]
        public void Codec_AllEventsAndViewsOfAFullGame_RoundTripExactly(int players, bool teams)
        {
            RulesConfig rules = Rules(players, teams);
            var engine = new GameEngine(rules, 77);
            var bots = Enumerable.Range(0, players).Select(s => new AIController(new EasyBot(), new Pcg32Random((ulong)s + 5))).ToArray();
            var seenTypes = new HashSet<Type>();
            int messages = 0;

            void Check(IReadOnlyList<GameEvent> events)
            {
                for (int seat = 0; seat < players; seat++)
                {
                    foreach (GameEvent e in events)
                    {
                        seenTypes.Add(e.GetType());
                    }

                    byte[] bytes = NetCodec.Serialize(new UpdateMessage(events, engine.GetView(seat)));
                    CollectionAssert.AreEqual(bytes, RoundTrip(bytes));
                    var decoded = (UpdateMessage)NetCodec.Deserialize(bytes);
                    Assert.That(decoded.Events.Count, Is.EqualTo(events.Count));
                    PlayerView expected = engine.GetView(seat);
                    Assert.That(decoded.View.Hand.Select(c => c.Id), Is.EqualTo(expected.Hand.Select(c => c.Id)));
                    Assert.That(decoded.View.Table.Select(c => c.Id), Is.EqualTo(expected.Table.Select(c => c.Id)));
                    Assert.That(decoded.View.CurrentSeat, Is.EqualTo(expected.CurrentSeat));
                    Assert.That(decoded.View.Sides.Select(s => s.Score), Is.EqualTo(expected.Sides.Select(s => s.Score)));
                    messages++;
                }
            }

            Check(engine.StartGame());
            for (int i = 0; i < 5000 && engine.State.Phase != GamePhase.GameOver; i++)
            {
                if (engine.State.Phase == GamePhase.RoundOver)
                {
                    Check(engine.Apply(new StartNextRoundCommand(0)));
                    continue;
                }

                int seat = engine.State.CurrentSeat;
                PlayCardCommand command = null;
                bots[seat].RequestCommand(engine.GetView(seat), c => command = c);
                Check(engine.Apply(command));
            }

            Assert.That(engine.State.Phase, Is.EqualTo(GamePhase.GameOver));
            Assert.That(messages, Is.GreaterThan(100));
            foreach (Type t in new[]
            {
                typeof(RoundStartedEvent), typeof(HandDealtEvent), typeof(TableDealtEvent), typeof(CardPlayedEvent),
                typeof(CardsCapturedEvent), typeof(TurnChangedEvent), typeof(TableAwardedToLastCapturerEvent),
                typeof(RoundScoredEvent), typeof(GameOverEvent),
            })
            {
                Assert.That(seenTypes, Does.Contain(t), "No se ha probado el evento " + t.Name);
            }
        }

        [Test]
        public void Codec_DealerTableEscobaEvent_RoundTrips()
        {
            var original = new DealerTableEscobaEvent(1, Cards("5o 10c"), 1);
            var view = new GameEngine(Rules(), 1).GetView(0);

            var decoded = (UpdateMessage)NetCodec.Deserialize(NetCodec.Serialize(new UpdateMessage(new GameEvent[] { original }, view)));

            var e = (DealerTableEscobaEvent)decoded.Events[0];
            Assert.That(e.Seat, Is.EqualTo(1));
            Assert.That(e.Cards.Select(c => c.Id), Is.EqualTo(new[] { C("5o").Id, C("10c").Id }));
            Assert.That(e.Escobas, Is.EqualTo(1));
        }

        [Test]
        public void Codec_HiddenHandDealtEvent_RoundTripsWithoutCards()
        {
            var view = new GameEngine(Rules(), 1).GetView(0);
            byte[] data = NetCodec.Serialize(new UpdateMessage(new GameEvent[] { new HiddenHandDealtEvent(1, 3) }, view));

            var decoded = (UpdateMessage)NetCodec.Deserialize(data);

            var e = (HiddenHandDealtEvent)decoded.Events[0];
            Assert.That(e.Seat, Is.EqualTo(1));
            Assert.That(e.Count, Is.EqualTo(3));
        }

        [Test]
        public void Deserialize_EveryTruncationOfAValidMessage_ThrowsProtocolException()
        {
            var engine = new GameEngine(Rules(), 3);
            engine.StartGame();
            byte[] valid = NetCodec.Serialize(new UpdateMessage(Array.Empty<GameEvent>(), engine.GetView(0)));

            for (int length = 0; length < valid.Length; length++)
            {
                byte[] cut = valid.Take(length).ToArray();
                Assert.Throws<NetProtocolException>(() => NetCodec.Deserialize(cut), "longitud " + length);
            }
        }

        [Test]
        public void Deserialize_Garbage_NeverThrowsAnythingButProtocolException()
        {
            var rng = new Pcg32Random(99);
            for (int i = 0; i < 2000; i++)
            {
                var data = new byte[rng.Next(40)];
                for (int j = 0; j < data.Length; j++)
                {
                    data[j] = (byte)rng.Next(256);
                }

                if (data.Length > 0 && rng.Next(2) == 0)
                {
                    data[0] = NetCodec.ProtocolVersion;
                }

                try
                {
                    NetCodec.Deserialize(data);
                }
                catch (NetProtocolException)
                {
                }
            }
        }

        [Test]
        public void Deserialize_UnknownVersion_IsRejected()
        {
            byte[] data = NetCodec.Serialize(new SeatAssignedMessage(1));
            data[0] = 99;

            Assert.Throws<NetProtocolException>(() => NetCodec.Deserialize(data));
        }

        [Test]
        public void Deserialize_TrailingBytes_IsRejected()
        {
            byte[] data = NetCodec.Serialize(new SeatAssignedMessage(1)).Concat(new byte[] { 0 }).ToArray();

            Assert.Throws<NetProtocolException>(() => NetCodec.Deserialize(data));
        }

        [Test]
        public void Deserialize_InvalidCardId_IsRejected()
        {
            var engine = new GameEngine(Rules(), 3);
            engine.StartGame();
            var events = new GameEvent[] { new CardPlayedEvent(0, C("5o")) };
            byte[] data = NetCodec.Serialize(new UpdateMessage(events, engine.GetView(0)));
            // version, tag, nº eventos, tipo evento, asiento, carta
            data[5] = 200;

            Assert.Throws<NetProtocolException>(() => NetCodec.Deserialize(data));
        }
    }
}
