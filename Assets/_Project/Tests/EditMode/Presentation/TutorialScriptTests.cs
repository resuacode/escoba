using System.Linq;
using Escoba.App;
using Escoba.Core;
using Escoba.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static Escoba.Tests.EditMode.TestGame;

namespace Escoba.Tests.EditMode
{
    public class TutorialScriptTests
    {
        private const string Folder = "Assets/_Project/Localization";

        private static GameEngine StartedEngine()
        {
            GameEngine engine = GameEngine.CreateScripted(Rules(), TutorialScript.Seed, TutorialScript.Deal());
            engine.StartGame();
            return engine;
        }

        [Test]
        public void Deal_StartsWithHumanTurnAndNoDealerEscoba()
        {
            GameEngine engine = StartedEngine();

            Assert.That(engine.State.CurrentSeat, Is.EqualTo(TutorialScript.HumanSeat));
            Assert.That(engine.State.Table.Count, Is.EqualTo(4));
            Assert.That(engine.State.GetSide(TutorialScript.BotSeat).Escobas, Is.EqualTo(0));
        }

        [Test]
        public void Steps_PlayStepsAreOneMoreThanBotPlays()
        {
            int playSteps = TutorialScript.Steps().Count(s => s.IsPlay);

            Assert.That(playSteps, Is.EqualTo(TutorialScript.BotPlays().Count + 1));
        }

        [Test]
        public void Script_FollowedToTheEnd_EveryCommandIsLegalAndLastOneIsEscoba()
        {
            GameEngine engine = StartedEngine();
            var botPlays = TutorialScript.BotPlays();
            int botIndex = 0;
            GameEvent last = null;

            foreach (TutorialStep step in TutorialScript.Steps().Where(s => s.IsPlay))
            {
                PlayCardCommand command = step.ToCommand(TutorialScript.HumanSeat);
                Assert.That(engine.Validate(command).IsValid, Is.True, $"{command}: {engine.Validate(command)}");
                last = engine.Apply(command).OfType<CardsCapturedEvent>().Single();

                if (botIndex < botPlays.Count)
                {
                    Assert.That(engine.State.CurrentSeat, Is.EqualTo(TutorialScript.BotSeat));
                    Assert.That(engine.Validate(botPlays[botIndex]).IsValid, Is.True, $"{botPlays[botIndex]}: {engine.Validate(botPlays[botIndex])}");
                    engine.Apply(botPlays[botIndex]);
                    botIndex++;
                }
            }

            Assert.That(((CardsCapturedEvent)last).IsEscoba, Is.True);
            Assert.That(engine.State.Table, Is.Empty);
            Assert.That(engine.State.GetSide(TutorialScript.HumanSeat).Escobas, Is.EqualTo(1));
        }

        [Test]
        public void Script_EscobaIsOnlyInTheLastPlayStep()
        {
            GameEngine engine = StartedEngine();
            var botPlays = TutorialScript.BotPlays();
            int botIndex = 0;
            var playSteps = TutorialScript.Steps().Where(s => s.IsPlay).ToList();

            for (int i = 0; i < playSteps.Count - 1; i++)
            {
                var captured = engine.Apply(playSteps[i].ToCommand(TutorialScript.HumanSeat)).OfType<CardsCapturedEvent>().Single();
                Assert.That(captured.IsEscoba, Is.False, $"paso {i}");
                engine.Apply(botPlays[botIndex++]);
            }
        }

        [Test]
        public void Matches_ExpectedPlayInAnyOrder_IsTrue()
        {
            TutorialStep step = TutorialScript.Steps().First(s => s.IsPlay && s.TableCards.Count == 2);
            var reversed = new PlayCardCommand(0, step.HandCard.Value.Id, step.TableCards.Select(c => c.Id).Reverse());

            Assert.That(step.Matches(reversed), Is.True);
        }

        [Test]
        public void Matches_WrongCardOrWrongCapture_IsFalse()
        {
            TutorialStep step = TutorialScript.Steps().First(s => s.IsPlay);

            Assert.That(step.Matches(Drop(0, "3c")), Is.False);
            Assert.That(step.Matches(new PlayCardCommand(0, step.HandCard.Value.Id)), Is.False);
            Assert.That(step.Matches(Capture(0, "5o", "4o 6b")), Is.False);
            Assert.That(step.Matches(null), Is.False);
            Assert.That(TutorialStep.Info("x").Matches(step.ToCommand(0)), Is.False);
        }

        [TestCase("es")]
        [TestCase("gl")]
        [TestCase("en")]
        public void Steps_MessagesAndUiKeysExistInEveryLanguage(string language)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Folder}/{language}.json");
            LocalizationTable table = LocalizationTable.FromJson(asset.text);
            var keys = TutorialScript.Steps().Select(s => s.MessageKey)
                .Concat(new[] { "tutorial.progress", "tutorial.next", "tutorial.finish", "tutorial.exit", "tutorial.blocked", "menu.tutorial" });

            foreach (string key in keys)
            {
                Assert.That(table.TryGet(key, out string value) && !string.IsNullOrEmpty(value), Is.True, $"[{language}] falta {key}");
            }
        }

        [Test]
        public void MatchConfig_Tutorial_IsOneHumanAgainstOneBotWithFixedSeed()
        {
            RulesPreset preset = ScriptableObject.CreateInstance<RulesPreset>();
            try
            {
                MatchConfig config = MatchConfig.Tutorial(preset);

                Assert.That(config.IsTutorial, Is.True);
                Assert.That(config.PlayerCount, Is.EqualTo(2));
                Assert.That(config.HumanCount, Is.EqualTo(1));
                Assert.That(config.Seed, Is.EqualTo(TutorialScript.Seed));
                Assert.That(config.WithSeed(null).IsTutorial, Is.True);
                Assert.That(MatchConfig.Versus(preset, Escoba.AI.BotDifficulty.Easy).IsTutorial, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(preset);
            }
        }
    }
}
