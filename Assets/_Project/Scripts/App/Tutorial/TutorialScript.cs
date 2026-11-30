using System.Collections.Generic;
using Escoba.Core;

namespace Escoba.App
{
    /// <summary>
    /// Guion del tutorial guiado: reparto fijo (humano en el asiento 0, IA en el 1), pasos del
    /// jugador y jugadas fijas de la IA. Ver docs/GDD.md §3. La línea de juego es:
    /// rey + 5 (captura simple), 5 + 4 + 6 (combinación), 3 + 2 + 1 + caballo (escoba).
    /// </summary>
    public static class TutorialScript
    {
        /// <summary>Asiento del jugador humano.</summary>
        public const int HumanSeat = 0;

        /// <summary>Asiento de la IA rival.</summary>
        public const int BotSeat = 1;

        /// <summary>Semilla fija (solo afecta a las cartas que no se ven en el tutorial).</summary>
        public const ulong Seed = 15UL;

        private static readonly Card KingOfSwords = Card.Of(Suit.Espadas, 12);
        private static readonly Card FiveOfGolds = Card.Of(Suit.Oros, 5);
        private static readonly Card ThreeOfCups = Card.Of(Suit.Copas, 3);
        private static readonly Card AceOfClubs = Card.Of(Suit.Bastos, 1);
        private static readonly Card KnightOfCups = Card.Of(Suit.Copas, 11);
        private static readonly Card FourOfSwords = Card.Of(Suit.Espadas, 4);
        private static readonly Card FiveOfCups = Card.Of(Suit.Copas, 5);
        private static readonly Card FourOfGolds = Card.Of(Suit.Oros, 4);
        private static readonly Card SixOfClubs = Card.Of(Suit.Bastos, 6);
        private static readonly Card TwoOfSwords = Card.Of(Suit.Espadas, 2);

        /// <summary>Reparto inicial: el repartidor es la IA, así que el humano juega primero.</summary>
        public static ScriptedDeal Deal() => new ScriptedDeal(
            BotSeat,
            new[]
            {
                new[] { KingOfSwords, FiveOfGolds, ThreeOfCups },
                new[] { AceOfClubs, KnightOfCups, FourOfSwords },
            },
            new[] { FiveOfCups, FourOfGolds, SixOfClubs, TwoOfSwords });

        /// <summary>Pasos del tutorial, en orden.</summary>
        public static IReadOnlyList<TutorialStep> Steps() => new[]
        {
            TutorialStep.Info("tutorial.intro"),
            TutorialStep.Play("tutorial.simple", KingOfSwords, FiveOfCups),
            TutorialStep.Play("tutorial.combo", FiveOfGolds, FourOfGolds, SixOfClubs),
            TutorialStep.Info("tutorial.mandatory"),
            TutorialStep.Play("tutorial.escoba", ThreeOfCups, TwoOfSwords, AceOfClubs, KnightOfCups),
            TutorialStep.Info("tutorial.final"),
        };

        /// <summary>
        /// Jugadas fijas de la IA (dejar carta), una tras cada jugada del humano salvo la última.
        /// Ninguna puede capturar, así que son legales con la captura obligatoria.
        /// </summary>
        public static IReadOnlyList<PlayCardCommand> BotPlays() => new[]
        {
            PlayCardCommand.Drop(BotSeat, AceOfClubs),
            PlayCardCommand.Drop(BotSeat, KnightOfCups),
        };
    }
}
