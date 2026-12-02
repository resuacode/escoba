using System.Collections;
using System.Linq;
using Escoba.App;
using Escoba.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Escoba.Tests.PlayMode
{
    /// <summary>Panel "Jugar online" del menú principal (sin conectar con la red).</summary>
    public class OnlineMenuPlayTests
    {
        private static IEnumerator OpenMenu()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return null;
            yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.MainMenu));
        }

        private static Button ButtonNamed(OnlineLobbyPanel panel, string name) =>
            panel.GetComponentsInChildren<Button>(true).First(b => b.name == name);

        [UnityTest]
        public IEnumerator OnlinePanel_OpensWithTranslatedTextsAndClosesWithBack()
        {
            yield return OpenMenu();
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            var panel = Object.FindFirstObjectByType<OnlineLobbyPanel>(FindObjectsInactive.Include);
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.IsOpen, Is.False);

            menu.OpenOnline();
            yield return null;

            Assert.That(panel.IsOpen, Is.True);
            foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(false))
            {
                Assert.That(text.text, Does.Not.StartWith("["), $"texto sin traducir en {text.name}: {text.text}");
                Assert.That(text.text, Does.Not.Contain("{0}"), $"texto sin parámetros en {text.name}: {text.text}");
            }

            ButtonNamed(panel, "BackButton").onClick.Invoke();
            yield return null;

            Assert.That(panel.IsOpen, Is.False);
            Assert.That(panel.InRoom, Is.False);
        }

        [UnityTest]
        public IEnumerator OnlinePanel_JoinWithInvalidCode_ShowsErrorWithoutConnecting()
        {
            yield return OpenMenu();
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            var panel = Object.FindFirstObjectByType<OnlineLobbyPanel>(FindObjectsInactive.Include);
            menu.OpenOnline();
            yield return null;
            TMP_InputField code = panel.GetComponentsInChildren<TMP_InputField>(true).First(i => i.name == "CodeInput");
            code.text = "ab0";

            ButtonNamed(panel, "JoinButton").onClick.Invoke();
            yield return null;

            TMP_Text status = panel.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Status");
            Assert.That(status.gameObject.activeInHierarchy, Is.True);
            Assert.That(status.text, Is.EqualTo(Localization.Get("online.error.bad_code")));
            Assert.That(panel.InRoom, Is.False);
            Assert.That(AppContext.OnlineSession, Is.Null, "no se ha intentado conectar");
        }

        [UnityTest]
        public IEnumerator OnlinePanel_ModeAndPlayerCountButtons_KeepTeamsOnlyForFourPlayers()
        {
            yield return OpenMenu();
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            var panel = Object.FindFirstObjectByType<OnlineLobbyPanel>(FindObjectsInactive.Include);
            menu.OpenOnline();
            yield return null;
            Button teams = ButtonNamed(panel, "Mode1");

            Assert.That(teams.interactable, Is.False, "por parejas solo con 4 jugadores (por defecto, 2)");
            ButtonNamed(panel, "PlayerCount2").onClick.Invoke();
            Assert.That(teams.interactable, Is.True);
            teams.onClick.Invoke();
            ButtonNamed(panel, "PlayerCount0").onClick.Invoke();
            Assert.That(teams.interactable, Is.False);
        }
    }
}
