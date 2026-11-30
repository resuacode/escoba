using System.Collections;
using System.Linq;
using Escoba.App;
using Escoba.Core;
using Escoba.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Escoba.Tests.PlayMode
{
    /// <summary>Tutorial guiado en la escena real. Cualquier Debug.LogError hace fallar el test.</summary>
    public class TutorialPlayTests
    {
        private const float TimeoutSeconds = 90f;

        [UnityTest]
        public IEnumerator Tutorial_FollowingTheScript_EndsWithEscobaAndReturnsToMenu()
        {
            if (!AppContext.IsInitialized)
            {
                SceneManager.LoadScene(SceneNames.Boot);
                yield return null;
                yield return null;
            }

            AppContext.PendingMatch = MatchConfig.Tutorial(AppContext.Settings.Presets[AppContext.Settings.DefaultPresetIndex]);
            GameController controller = null;
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                controller = Object.FindFirstObjectByType<GameController>();
                controller.ConfigureAutoPlay(false, 40f);
            }

            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.LoadScene(SceneNames.Game);
            yield return null;
            SceneManager.sceneLoaded -= OnLoaded;
            Assert.That(controller, Is.Not.Null);

            var table = Object.FindFirstObjectByType<TablePresenter>();
            var panel = Object.FindFirstObjectByType<TutorialPanel>();
            Button next = panel.GetComponentsInChildren<Button>(true).First(b => b.name == "NextButton");
            var playSteps = TutorialScript.Steps().Where(s => s.IsPlay).ToList();
            int playIndex = 0;
            int escobas = 0;
            bool blockedNoticeSeen = false;
            table.GuideBlocked += () => blockedNoticeSeen = true;
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;

            while (SceneManager.GetActiveScene().name == SceneNames.Game && Time.realtimeSinceStartup < deadline)
            {
                if (controller != null && controller.State != null)
                {
                    escobas = controller.State.GetSide(TutorialScript.HumanSeat).Escobas;
                }

                if (next.gameObject.activeInHierarchy)
                {
                    next.onClick.Invoke();
                }
                else if (table.IsWaitingForHuman && playIndex < playSteps.Count)
                {
                    Assert.That(table.SubmitAutomatically(playSteps[playIndex].ToCommand(TutorialScript.HumanSeat)), Is.True);
                    playIndex++;
                }

                yield return null;
            }

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.MainMenu), "el tutorial debe volver al menú");
            Assert.That(playIndex, Is.EqualTo(playSteps.Count), "deben jugarse todos los pasos");
            Assert.That(escobas, Is.EqualTo(1), "el último paso es una escoba");
            Assert.That(blockedNoticeSeen, Is.False);
        }
    }
}
