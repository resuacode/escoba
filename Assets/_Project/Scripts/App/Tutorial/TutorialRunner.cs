using System;
using System.Collections;
using System.Collections.Generic;
using Escoba.Core;
using Escoba.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Escoba.App
{
    /// <summary>
    /// Ejecuta el guion del tutorial sobre la partida real: en cada paso de jugada resalta y
    /// bloquea las cartas (<see cref="TablePresenter.SetGuide"/>), espera la jugada del humano y,
    /// si toca, hace la jugada fija de la IA. Al terminar vuelve al menú principal.
    /// </summary>
    internal sealed class TutorialRunner
    {
        private readonly GameEngine _engine;
        private readonly TablePresenter _table;
        private readonly TutorialPanel _panel;
        private readonly IPlayerController _human;
        private readonly Func<IReadOnlyList<GameEvent>, IEnumerator> _playEvents;
        private readonly Func<float> _thinkSeconds;

        public TutorialRunner(
            GameEngine engine,
            TablePresenter table,
            TutorialPanel panel,
            IPlayerController human,
            Func<IReadOnlyList<GameEvent>, IEnumerator> playEvents,
            Func<float> thinkSeconds)
        {
            _engine = engine;
            _table = table;
            _panel = panel;
            _human = human;
            _playEvents = playEvents;
            _thinkSeconds = thinkSeconds;
        }

        /// <summary>Corrutina con todo el tutorial.</summary>
        public IEnumerator Run()
        {
            yield return _playEvents(_engine.StartGame());

            IReadOnlyList<TutorialStep> steps = TutorialScript.Steps();
            IReadOnlyList<PlayCardCommand> botPlays = TutorialScript.BotPlays();
            int botIndex = 0;

            for (int i = 0; i < steps.Count; i++)
            {
                TutorialStep step = steps[i];
                if (!step.IsPlay)
                {
                    bool next = false;
                    string buttonKey = i == steps.Count - 1 ? "tutorial.finish" : "tutorial.next";
                    _panel.ShowInfo(i + 1, steps.Count, step.MessageKey, buttonKey, () => next = true);
                    yield return new WaitUntil(() => next);
                    continue;
                }

                _panel.ShowInstruction(i + 1, steps.Count, step.MessageKey);
                _table.SetGuide(step.HandCard, step.TableCards);

                PlayCardCommand command = null;
                while (command == null || !step.Matches(command))
                {
                    command = null;
                    _human.RequestCommand(_engine.GetView(TutorialScript.HumanSeat), c => command = c);
                    yield return new WaitUntil(() => command != null);
                }

                _table.SetGuide(null);
                _panel.Hide();
                yield return _playEvents(_engine.Apply(command));

                if (botIndex < botPlays.Count)
                {
                    _table.ShowThinking(TutorialScript.BotSeat);
                    yield return new WaitForSeconds(_thinkSeconds());
                    yield return _playEvents(_engine.Apply(botPlays[botIndex++]));
                }
            }

            _panel.Hide();
            SceneManager.LoadScene(SceneNames.MainMenu);
        }
    }
}
