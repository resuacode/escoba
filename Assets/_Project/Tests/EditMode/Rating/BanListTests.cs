using Escoba.App;
using NUnit.Framework;

namespace Escoba.Tests.EditMode
{
    /// <summary>Lista de baneos del backend de ranking (hashes SHA-256 de los identificadores).</summary>
    public class BanListTests
    {
        private const string Id = "0123456789abcdef0123456789abcdef";

        [Test]
        public void Hash_KnownInput_MatchesSha256Hex()
        {
            // SHA-256("abc") de referencia.
            Assert.That(BanList.Hash("abc"), Is.EqualTo("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));
        }

        [Test]
        public void IsBanned_AfterReplace_OnlyListedIdsAreBanned()
        {
            var bans = new BanList();
            bans.Replace(new[] { BanList.Hash(Id).ToUpperInvariant() });

            Assert.That(bans.IsBanned(Id), Is.True);
            Assert.That(bans.IsBanned("ffffffffffffffffffffffffffffffff"), Is.False);
            Assert.That(bans.IsBanned(string.Empty), Is.False);
            Assert.That(bans.IsBanned(null), Is.False);
        }

        [Test]
        public void Replace_WithNull_KeepsPreviousList()
        {
            var bans = new BanList();
            bans.Replace(new[] { BanList.Hash(Id) });

            bans.Replace(null);

            Assert.That(bans.IsBanned(Id), Is.True);
        }

        [Test]
        public void Replace_WithEmptyList_LiftsBans()
        {
            var bans = new BanList();
            bans.Replace(new[] { BanList.Hash(Id) });

            bans.Replace(new string[0]);

            Assert.That(bans.IsBanned(Id), Is.False);
        }
    }
}
