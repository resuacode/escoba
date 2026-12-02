using Escoba.Net;
using NUnit.Framework;

namespace Escoba.Tests.EditMode
{
    /// <summary>Id del emisor que el transporte de Photon antepone a cada mensaje.</summary>
    public class SenderFramingTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(255)]
        [TestCase(70000)]
        public void WrapUnwrap_RoundTripsSenderAndPayload(int sender)
        {
            byte[] payload = { 9, 8, 7 };

            bool ok = SenderFraming.TryUnwrap(SenderFraming.Wrap(sender, payload), out int from, out byte[] data);

            Assert.That(ok, Is.True);
            Assert.That(from, Is.EqualTo(sender));
            Assert.That(data, Is.EqualTo(payload));
        }

        [Test]
        public void WrapUnwrap_EmptyPayload_IsValid()
        {
            bool ok = SenderFraming.TryUnwrap(SenderFraming.Wrap(3, new byte[0]), out int from, out byte[] data);

            Assert.That(ok, Is.True);
            Assert.That(from, Is.EqualTo(3));
            Assert.That(data, Is.Empty);
        }

        [Test]
        public void TryUnwrap_TooShort_ReturnsFalse()
        {
            Assert.That(SenderFraming.TryUnwrap(new byte[] { 1, 2, 3 }, out _, out byte[] data), Is.False);
            Assert.That(data, Is.Null);
        }
    }
}
