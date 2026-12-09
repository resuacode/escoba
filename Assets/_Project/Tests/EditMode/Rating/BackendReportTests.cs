using System.Collections.Generic;
using Escoba.App;
using Escoba.Net;
using NUnit.Framework;

namespace Escoba.Tests.EditMode
{
    /// <summary>Informe de partida para el backend de ranking y lectura de su respuesta.</summary>
    public class BackendReportTests
    {
        private const string A = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string B = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

        [Test]
        public void MatchReport_ToJson_ProducesTheFormatTheBackendExpects()
        {
            var report = new MatchReport(
                new string('f', 64), A, false,
                new List<ReportParticipant> { new ReportParticipant(A, true), new ReportParticipant(B, true), new ReportParticipant(string.Empty, false) },
                new[] { 30, 12, 5 }, new[] { 1 });

            string json = report.ToJson();

            Assert.That(json, Is.EqualTo(
                "{\"matchId\":\"" + new string('f', 64) + "\",\"reporter\":\"" + A + "\",\"teams\":false,\"participants\":["
                + "{\"seat\":0,\"playerId\":\"" + A + "\",\"human\":true},"
                + "{\"seat\":1,\"playerId\":\"" + B + "\",\"human\":true},"
                + "{\"seat\":2,\"playerId\":\"\",\"human\":false}],\"scores\":[30,12,5],\"abandoned\":[1]}"));
        }

        [Test]
        public void MatchReport_Hex_IsLowercaseAndFixedWidth()
        {
            Assert.That(MatchReport.Hex(new byte[] { 0x00, 0xAB, 0x0F }), Is.EqualTo("00ab0f"));
        }

        [Test]
        public void ParseResponse_FinalizedMatch_GivesEachPlayersVerifiedRating()
        {
            string json = "{\"status\":\"finalized\",\"result\":{\"players\":["
                          + "{\"playerId\":\"" + A + "\",\"delta\":16,\"rating\":1016},"
                          + "{\"playerId\":\"" + B + "\",\"delta\":-16,\"rating\":984}]}}";

            BackendReportResponse response = RatingBackendClient.ParseResponse(json);

            Assert.That(response.status, Is.EqualTo("finalized"));
            Assert.That(RatingBackendClient.RatingOf(response, A), Is.EqualTo(1016));
            Assert.That(RatingBackendClient.RatingOf(response, B), Is.EqualTo(984));
            Assert.That(RatingBackendClient.RatingOf(response, "c"), Is.Null);
        }

        [Test]
        public void ParseResponse_PendingGarbageAndEmpty_AreHandled()
        {
            Assert.That(RatingBackendClient.ParseResponse("{\"status\":\"pending\"}").status, Is.EqualTo("pending"));
            Assert.That(RatingBackendClient.RatingOf(RatingBackendClient.ParseResponse("{\"status\":\"pending\"}"), A), Is.Null);
            Assert.That(RatingBackendClient.ParseResponse("<html>502</html>"), Is.Null);
            Assert.That(RatingBackendClient.ParseResponse(string.Empty), Is.Null);
            Assert.That(RatingBackendClient.ParseResponse(null), Is.Null);
        }

        [Test]
        public void Profile_SetRating_OverridesTheLocalLevelWithTheVerifiedOne()
        {
            var store = new FakeStore();
            var profile = new RatingProfile(store);

            profile.SetRating(1234);

            Assert.That(new RatingProfile(store).Rating, Is.EqualTo(1234));
            Assert.That(profile.Secret.Length, Is.GreaterThanOrEqualTo(32));
        }

        private sealed class FakeStore : ISettingsStore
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
    }
}
