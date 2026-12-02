using Escoba.Core;
using NUnit.Framework;

namespace Escoba.Tests.EditMode
{
    /// <summary>Nombres de jugador: solo letras latinas y cifras, y sin palabras ofensivas.</summary>
    public class NameFilterTests
    {
        [TestCase("puta")]
        [TestCase("PUTA")]
        [TestCase("p u t a")]
        [TestCase("pu7a")]
        [TestCase("puuuta")]
        [TestCase("puta123")]
        [TestCase("Hijoputa")]
        [TestCase("Cabrón")]
        [TestCase("m1erda")]
        [TestCase("Carallo")]
        [TestCase("fuck")]
        [TestCase("n1gger")]
        [TestCase("xXhitlerXx")]
        public void IsOffensive_CatchesCommonEvasions(string name)
        {
            Assert.That(PlayerNameRules.IsOffensive(name), Is.True, name);
            Assert.That(PlayerNameRules.Sanitize(name), Is.Null, name);
        }

        [TestCase("Laura")]
        [TestCase("Computadora")] // contiene «puta» pero no es la palabra
        [TestCase("Escoba")]
        [TestCase("Uxío")]
        [TestCase("Iñaki")]
        [TestCase("Ana María")]
        [TestCase("Hancock")]
        [TestCase("Cassandra")]
        [TestCase("Dani2024")]
        [TestCase("Pepe7")]
        [TestCase("Scunthorpe")]
        public void IsOffensive_AllowsOrdinaryNames(string name)
        {
            Assert.That(PlayerNameRules.IsOffensive(name), Is.False, name);
            Assert.That(PlayerNameRules.Sanitize(name), Is.Not.Null, name);
        }

        [TestCase("Ana_1", "Ana1")]
        [TestCase("Jo-Jo", "JoJo")]
        [TestCase("a×b", "ab")]
        [TestCase("<b>x</b>", "bxb")]
        [TestCase("Иван", null)] // otros alfabetos (cirílico): fuera
        public void Sanitize_KeepsOnlyLatinLettersDigitsAndSpaces(string raw, string expected)
        {
            Assert.That(PlayerNameRules.Sanitize(raw), Is.EqualTo(expected));
        }

        [Test]
        public void IsAllowedChar_AcceptsAccentedLettersAndRejectsSymbols()
        {
            Assert.That(PlayerNameRules.IsAllowedChar('ñ'), Is.True);
            Assert.That(PlayerNameRules.IsAllowedChar('Ç'), Is.True);
            Assert.That(PlayerNameRules.IsAllowedChar('7'), Is.True);
            Assert.That(PlayerNameRules.IsAllowedChar('_'), Is.False);
            Assert.That(PlayerNameRules.IsAllowedChar('×'), Is.False);
            Assert.That(PlayerNameRules.IsAllowedChar('<'), Is.False);
        }
    }
}
