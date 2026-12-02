using Escoba.Net;
using NUnit.Framework;

namespace Escoba.Tests.EditMode
{
    /// <summary>Datos públicos de las salas y su relación con el nombre de la sesión de Photon.</summary>
    public class RoomListingTests
    {
        [Test]
        public void RoomCode_FromSessionName_RoundTripsWithSessionName()
        {
            Assert.That(RoomCode.FromSessionName(RoomCode.SessionName("ab2cd")), Is.EqualTo("AB2CD"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("otra-ABCDE")]
        [TestCase("escoba-")]
        [TestCase("escoba-ABC")]
        [TestCase("escoba-ABCD0")] // el 0 no está en el alfabeto
        [TestCase("escoba-ABCDEF")]
        public void RoomCode_FromSessionName_RejectsForeignSessions(string name)
        {
            Assert.That(RoomCode.FromSessionName(name), Is.Null);
        }

        [Test]
        public void RoomInfo_HasFreeSeat_DependsOnPlayersAndCapacity()
        {
            var room = new RoomInfo("ABCDE", "Ana", 3, 2, false, 1);

            Assert.That(room.HasFreeSeat, Is.True);
            Assert.That(room.WithPlayers(3).HasFreeSeat, Is.False);
            Assert.That(room.WithPlayers(3).HostName, Is.EqualTo("Ana"));
            Assert.That(new RoomInfo("ABCDE", null, 2, 1, true, 0).HostName, Is.Empty);
        }
    }
}
