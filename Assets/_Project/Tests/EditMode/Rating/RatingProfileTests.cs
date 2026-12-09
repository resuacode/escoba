using System.Collections.Generic;
using Escoba.App;
using Escoba.Core;
using Escoba.Net;
using NUnit.Framework;

namespace Escoba.Tests.EditMode
{
    /// <summary>Perfil de ELO local, seguimiento por partida e intercambio de niveles en la sala.</summary>
    public class RatingProfileTests
    {
        private sealed class MemoryStore : ISettingsStore
        {
            private readonly Dictionary<string, string> _strings = new Dictionary<string, string>();
            private readonly Dictionary<string, int> _ints = new Dictionary<string, int>();

            public string GetString(string key, string defaultValue) => _strings.TryGetValue(key, out string v) ? v : defaultValue;

            public void SetString(string key, string value) => _strings[key] = value;

            public int GetInt(string key, int defaultValue) => _ints.TryGetValue(key, out int v) ? v : defaultValue;

            public void SetInt(string key, int value) => _ints[key] = value;

            public void Save()
            {
            }
        }

        private static readonly SeatType[] TwoHumans = { SeatType.Human, SeatType.Remote };

        [Test]
        public void Profile_New_StartsAtInitialRatingWithAStableAnonymousId()
        {
            var store = new MemoryStore();
            var first = new RatingProfile(store);
            var second = new RatingProfile(store);

            Assert.That(first.Rating, Is.EqualTo(EloCalculator.InitialRating));
            Assert.That(first.PlayerId, Is.Not.Empty);
            Assert.That(second.PlayerId, Is.EqualTo(first.PlayerId));
        }

        [Test]
        public void Profile_CompleteMatch_AppliesTheResultAndClearsThePenalty()
        {
            var profile = new RatingProfile(new MemoryStore());
            profile.BeginMatch(-16);

            RatingChange change = profile.CompleteMatch(20);

            Assert.That(change.Before, Is.EqualTo(1000));
            Assert.That(change.After, Is.EqualTo(1020));
            Assert.That(profile.HasPending, Is.False);
            Assert.That(profile.RatedMatches, Is.EqualTo(1));
        }

        [Test]
        public void Profile_UnfinishedMatch_PaysThePenaltyOnTheNextLaunch()
        {
            var store = new MemoryStore();
            new RatingProfile(store).BeginMatch(-16); // La app se cierra a mitad de partida.

            var restarted = new RatingProfile(store);
            RatingChange? change = restarted.ApplyPending();

            Assert.That(change.HasValue, Is.True);
            Assert.That(restarted.Rating, Is.EqualTo(984));
            Assert.That(new RatingProfile(store).ApplyPending(), Is.Null, "La penalización solo se cobra una vez.");
            Assert.That(new RatingProfile(store).Rating, Is.EqualTo(984));
        }

        [Test]
        public void Profile_DiscardPending_KeepsTheRating()
        {
            var profile = new RatingProfile(new MemoryStore());
            profile.BeginMatch(-30);

            profile.DiscardPending();

            Assert.That(profile.ApplyPending(), Is.Null);
            Assert.That(profile.Rating, Is.EqualTo(1000));
        }

        [Test]
        public void MatchRating_TwoHumans_WinOrLoseMovesTheLocalRating()
        {
            var profile = new RatingProfile(new MemoryStore());
            var match = new MatchRating(profile, TwoHumans, new[] { 1000, 1000 }, false, 0);
            match.Begin();
            Assert.That(profile.PendingPenalty, Is.EqualTo(-16));

            RatingChange? change = match.Finish(new[] { 30, 12 }, new int[0]);

            Assert.That(change.Value.Delta, Is.EqualTo(16));
            Assert.That(profile.Rating, Is.EqualTo(1016));
            Assert.That(match.UpdatedRatings, Is.EqualTo(new[] { 1016, 984 }));
            Assert.That(match.Finish(new[] { 30, 12 }, new int[0]), Is.Null, "Solo se resuelve una vez.");
        }

        [Test]
        public void MatchRating_RemotePlayerLeaves_LocalPlayerWinsAgainstTheLeaver()
        {
            var profile = new RatingProfile(new MemoryStore());
            var match = new MatchRating(profile, TwoHumans, new[] { 1000, 1000 }, false, 0);
            match.Begin();

            RatingChange? change = match.Finish(new[] { 3, 40 }, new[] { 1 });

            Assert.That(change.Value.Delta, Is.EqualTo(16));
        }

        [Test]
        public void MatchRating_LocalPlayerAbandons_PaysThePenaltyOnce()
        {
            var profile = new RatingProfile(new MemoryStore());
            var match = new MatchRating(profile, TwoHumans, new[] { 1000, 1000 }, false, 0);
            match.Begin();

            Assert.That(match.Abandon().Value.Delta, Is.EqualTo(-16));
            Assert.That(match.Abandon(), Is.Null);
            Assert.That(profile.Rating, Is.EqualTo(984));
        }

        [Test]
        public void MatchRating_Cancel_ChangesNothing()
        {
            var profile = new RatingProfile(new MemoryStore());
            var match = new MatchRating(profile, TwoHumans, new[] { 1000, 1000 }, false, 0);
            match.Begin();

            match.Cancel();

            Assert.That(profile.HasPending, Is.False);
            Assert.That(profile.Rating, Is.EqualTo(1000));
        }

        [Test]
        public void MatchRating_AgainstBotsOnly_IsNotRated()
        {
            var profile = new RatingProfile(new MemoryStore());
            var match = new MatchRating(profile, new[] { SeatType.Human, SeatType.Bot }, new[] { 1000, 1000 }, false, 0);
            match.Begin();

            Assert.That(match.IsRated, Is.False);
            Assert.That(profile.HasPending, Is.False);
            Assert.That(match.Finish(new[] { 30, 5 }, new int[0]), Is.Null);
        }

        [Test]
        public void MatchRating_FourPlayerTeamsWithOnlyOneHumanPair_IsNotRated()
        {
            var seats = new[] { SeatType.Human, SeatType.Bot, SeatType.Remote, SeatType.Bot };

            var match = new MatchRating(new RatingProfile(new MemoryStore()), seats, new[] { 1000, 1000, 1000, 1000 }, true, 0);

            Assert.That(match.IsRated, Is.False);
        }

        [Test]
        public void Lobby_RatingsTravelFromEachPlayerToEveryoneAndTheStartInfo()
        {
            var network = new LocalNetwork();
            INetworkTransport hostTransport = network.CreatePeer();
            INetworkTransport clientTransport = network.CreatePeer();
            const string hostId = "0123456789abcdef0123456789abcdef";
            const string clientId = "fedcba9876543210fedcba9876543210";
            var host = new LobbyHost(hostTransport, 2, false, 0, "Ana", 1100, hostId);
            var client = new LobbyClient(clientTransport, hostTransport.LocalPeerId, "Luis", 950, clientId);
            LobbyStartInfo started = null;
            client.Started += info => started = info;

            client.Join();
            network.DeliverAll();
            LobbyStartInfo hostInfo = host.Start();
            network.DeliverAll();

            Assert.That(client.Ratings, Is.EqualTo(new[] { 1100, 950 }));
            Assert.That(hostInfo.Ratings, Is.EqualTo(new[] { 1100, 950 }));
            Assert.That(started.Ratings, Is.EqualTo(new[] { 1100, 950 }));
            Assert.That(client.PlayerIds, Is.EqualTo(new[] { hostId, clientId }));
            Assert.That(hostInfo.PlayerIds, Is.EqualTo(new[] { hostId, clientId }));
            Assert.That(started.PlayerIds, Is.EqualTo(new[] { hostId, clientId }));
        }

        [Test]
        public void PlayerIds_OnlyValidIdentifiersSurviveTheNetwork()
        {
            var hello = (LobbyHelloMessage)NetCodec.Deserialize(
                NetCodec.Serialize(new LobbyHelloMessage("A", 1000, "NOT-AN-ID; DROP TABLE")));
            var upper = new LobbyHelloMessage("A", 1000, "0123456789ABCDEF0123456789ABCDEF");

            Assert.That(hello.PlayerId, Is.Empty);
            Assert.That(upper.PlayerId, Is.EqualTo("0123456789abcdef0123456789abcdef"));
            Assert.That(PlayerIds.IsValid("g123456789abcdef0123456789abcdef"), Is.False);
        }

        [Test]
        public void NetCodec_Hello_ClampsAbsurdRatingsFromAModifiedClient()
        {
            var hello = (LobbyHelloMessage)NetCodec.Deserialize(NetCodec.Serialize(new LobbyHelloMessage("A", 1234)));
            byte[] huge = NetCodec.Serialize(new LobbyHelloMessage("A", int.MaxValue));
            var clamped = (LobbyHelloMessage)NetCodec.Deserialize(huge);

            Assert.That(hello.Rating, Is.EqualTo(1234));
            Assert.That(clamped.Rating, Is.LessThanOrEqualTo(EloCalculator.MaxRating));
        }
    }
}
