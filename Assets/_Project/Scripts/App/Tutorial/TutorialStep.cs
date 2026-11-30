using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.App
{
    /// <summary>
    /// Paso del tutorial guiado: un mensaje que solo se lee (con botón "Siguiente") o una jugada
    /// obligada del jugador (carta de la mano y cartas de la mesa que debe llevarse).
    /// </summary>
    public sealed class TutorialStep
    {
        private TutorialStep(string messageKey, Card? handCard, IReadOnlyList<Card> tableCards)
        {
            MessageKey = messageKey;
            HandCard = handCard;
            TableCards = tableCards;
        }

        /// <summary>Clave de localización del mensaje del paso.</summary>
        public string MessageKey { get; }

        /// <summary>Carta de la mano que hay que jugar (null en los pasos informativos).</summary>
        public Card? HandCard { get; }

        /// <summary>Cartas de la mesa que hay que llevarse.</summary>
        public IReadOnlyList<Card> TableCards { get; }

        /// <summary>Indica si el paso exige una jugada.</summary>
        public bool IsPlay => HandCard.HasValue;

        /// <summary>Paso informativo: el jugador lee y pulsa "Siguiente".</summary>
        public static TutorialStep Info(string messageKey) => new TutorialStep(messageKey, null, new Card[0]);

        /// <summary>Paso de jugada obligada.</summary>
        public static TutorialStep Play(string messageKey, Card handCard, params Card[] tableCards) =>
            new TutorialStep(messageKey, handCard, tableCards);

        /// <summary>Comprueba si una jugada es la que pide el paso (misma carta y mismas capturas).</summary>
        public bool Matches(PlayCardCommand command)
        {
            if (!IsPlay || command == null || command.CardId != HandCard.Value.Id || command.CaptureIds.Count != TableCards.Count)
            {
                return false;
            }

            foreach (Card card in TableCards)
            {
                bool found = false;
                foreach (int id in command.CaptureIds)
                {
                    found |= id == card.Id;
                }

                if (!found)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Jugada que pide el paso para el asiento indicado.</summary>
        public PlayCardCommand ToCommand(int seat) => PlayCardCommand.Capture(seat, HandCard.Value, TableCards);
    }
}
