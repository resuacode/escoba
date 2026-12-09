using Escoba.App;
using Escoba.Editor.Build;
using Escoba.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Escoba.Tests.EditMode
{
    public class TableLayoutProfileTests
    {
        // Zona de mesa en vertical (SceneBuilder): 1000×640 unidades del Canvas de 1080×1920.
        private static readonly Vector2 PortraitTableArea = new Vector2(1000f, 640f);

        private static float CardAspect()
        {
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(DefaultAssetsBuilder.GameSettingsPath);
            Vector2 native = settings != null && settings.CardSkin != null ? settings.CardSkin.NativeSize : new Vector2(200f, 300f);
            return native.x / native.y;
        }

        [Test]
        public void Portrait_HasFourCardsPerRowAndBiggerHand()
        {
            Assert.That(TableLayoutProfile.Portrait.MaxTableCardsPerRow, Is.EqualTo(4));
            Assert.That(TableLayoutProfile.Landscape.MaxTableCardsPerRow, Is.EqualTo(7));
            Assert.That(TableLayoutProfile.Portrait.CardHeight, Is.GreaterThan(TableLayoutProfile.Landscape.CardHeight));
        }

        [TestCase(1, 1)]
        [TestCase(4, 1)]
        [TestCase(5, 2)]
        [TestCase(9, 3)]
        [TestCase(13, 4)]
        public void TableRows_Portrait_FourPerRow(int cards, int rows)
        {
            Assert.That(TableLayoutProfile.Portrait.TableRows(cards), Is.EqualTo(rows));
        }

        [TestCase(1)]
        [TestCase(4)]
        [TestCase(8)]
        [TestCase(12)]
        [TestCase(16)]
        public void PortraitTable_UpToSixteenCards_FitsTheTableArea(int cards)
        {
            TableLayoutProfile layout = TableLayoutProfile.Portrait;
            int rows = layout.TableRows(cards);
            float height = layout.TableCardHeight(rows);
            int perRow = Mathf.Min(cards, layout.MaxTableCardsPerRow);
            float width = (perRow * height * CardAspect()) + ((perRow - 1) * layout.CardSpacing);
            float totalHeight = (rows * height) + ((rows - 1) * layout.RowSpacing);

            Assert.That(width, Is.LessThanOrEqualTo(PortraitTableArea.x), "ancho");
            Assert.That(totalHeight, Is.LessThanOrEqualTo(PortraitTableArea.y), "alto");
        }

        [Test]
        public void PortraitHand_ThreeCards_LeavesRoomForTheDeck()
        {
            // Mano centrada y mazo (126 de ancho) a la izquierda, centrado en x = -430.
            TableLayoutProfile layout = TableLayoutProfile.Portrait;
            float handWidth = (3f * layout.CardHeight * CardAspect()) + (2f * layout.CardSpacing);
            Assert.That(-handWidth / 2f, Is.GreaterThan(-430f + 63f));
        }
    }
}
