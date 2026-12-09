using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Escoba.AI;
using Escoba.App;
using Escoba.Core;
using Escoba.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Escoba.Tests.PlayMode
{
    /// <summary>
    /// Pruebas de humo en las escenas reales. Cualquier Debug.LogError (p. ej. si la mesa no
    /// coincide con el motor) hace fallar el test.
    /// </summary>
    public class GameSmokeTests
    {
        private const float GameTimeoutSeconds = 150f;

        // { jugadores, parejas (0/1), dificultad (0 Fácil, 1 Medio, 2 Difícil) }
        private static readonly int[][] BotConfigurations = { new[] { 2, 0, 0 }, new[] { 3, 0, 1 }, new[] { 4, 0, 2 }, new[] { 4, 1, 2 } };

        private static RulesPreset DefaultPreset()
        {
            return AppContext.Settings.Presets[AppContext.Settings.DefaultPresetIndex];
        }

        private static IEnumerator EnsureAppContext()
        {
            if (!AppContext.IsInitialized)
            {
                SceneManager.LoadScene(SceneNames.Boot);
                yield return null;
                yield return null;
            }
        }

        private static IEnumerator LoadGame(MatchConfig config, bool autoPlay, float speed, System.Action<GameController> onLoaded)
        {
            AppContext.PendingMatch = config;
            GameController controller = null;
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                controller = Object.FindFirstObjectByType<GameController>();
                controller.ConfigureAutoPlay(autoPlay, speed);
            }

            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.LoadScene(SceneNames.Game);
            yield return null;
            SceneManager.sceneLoaded -= OnLoaded;
            Assert.That(controller, Is.Not.Null);
            onLoaded(controller);
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float seconds)
        {
            float start = Time.realtimeSinceStartup;
            yield return new WaitUntil(() => condition() || Time.realtimeSinceStartup - start > seconds);
        }

        [UnityTest]
        public IEnumerator BootScene_LoadsMainMenuWithTranslatedTexts()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return null;
            yield return null;
            yield return null;

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.MainMenu));
            Assert.That(Localization.Service, Is.Not.Null);
            foreach (TMP_Text text in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                Assert.That(text.text, Does.Not.StartWith("["), $"texto sin traducir en {text.name}: {text.text}");
                Assert.That(text.text, Does.Not.Contain("{0}"), $"texto sin parámetros en {text.name}: {text.text}");
            }
        }

        [UnityTest]
        public IEnumerator GameScene_BotsOnly_PlayFullGameWithoutErrors([ValueSource(nameof(BotConfigurations))] int[] configuration)
        {
            int players = configuration[0];
            bool teams = configuration[1] == 1;
            var difficulty = (BotDifficulty)configuration[2];
            yield return EnsureAppContext();
            GameController controller = null;
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), difficulty, players, teams), true, 40f, c => controller = c);

            yield return WaitFor(() => controller.State != null && controller.State.Phase == GamePhase.GameOver, GameTimeoutSeconds);

            Assert.That(controller.State.Phase, Is.EqualTo(GamePhase.GameOver), $"semilla {controller.Seed}: la partida no terminó a tiempo");
            Assert.That(controller.State.PlayerCount, Is.EqualTo(players));
            Assert.That(controller.State.SideCount, Is.EqualTo(teams ? 2 : players));
            Assert.That(controller.State.GetSide(controller.State.WinnerSide).Score, Is.GreaterThanOrEqualTo(controller.State.Rules.TargetScore));

            // El panel aparece cuando terminan las animaciones de la última jugada.
            yield return WaitFor(() => Object.FindFirstObjectByType<GameOverPanel>() != null, 10f);
            Assert.That(Object.FindFirstObjectByType<GameOverPanel>(), Is.Not.Null, "debe mostrarse la pantalla de fin");
        }

        [UnityTest]
        public IEnumerator HotSeat_PassScreenHidesHandsAndSwitchesViewer()
        {
            yield return EnsureAppContext();
            var seats = new[] { SeatType.Human, SeatType.Human, SeatType.Bot };
            GameController controller = null;
            yield return LoadGame(new MatchConfig(DefaultPreset(), BotDifficulty.Easy, seats), false, 40f, c => controller = c);

            var table = Object.FindFirstObjectByType<TablePresenter>();
            var pass = Object.FindFirstObjectByType<PassScreenPanel>(FindObjectsInactive.Include);
            var viewersSeen = new HashSet<int>();
            int humanTurns = 0;
            float deadline = Time.realtimeSinceStartup + 120f;

            while (humanTurns < 8 && controller.State.Phase != GamePhase.GameOver && Time.realtimeSinceStartup < deadline)
            {
                yield return WaitFor(() => pass.IsShown || SummaryVisible() || controller.State.Phase == GamePhase.GameOver, 30f);
                if (SummaryVisible())
                {
                    Object.FindFirstObjectByType<RoundSummaryPanel>().Continue();
                    yield return null;
                    continue;
                }

                if (!pass.IsShown)
                {
                    continue;
                }

                Assert.That(table.IsViewerHandRevealed, Is.False, "con la pantalla de pase la mano debe estar oculta");
                int seat = controller.State.CurrentSeat;
                Assert.That(seats[seat], Is.EqualTo(SeatType.Human));
                pass.Confirm();
                yield return WaitFor(() => table.IsWaitingForHuman, 5f);

                Assert.That(table.ViewerSeat, Is.EqualTo(seat), "la mesa debe mostrarse desde el jugador que tiene el turno");
                Assert.That(table.IsViewerHandRevealed, Is.True);
                Assert.That(table.IsWaitingForHuman, Is.True);
                Assert.That(table.FindInconsistency(controller.ViewFor(seat)), Is.Null);
                viewersSeen.Add(seat);
                humanTurns++;

                Assert.That(table.SubmitAutomatically(LegalMoves.For(controller.ViewFor(seat))[0]), Is.True);
                yield return WaitFor(() => !table.IsViewerHandRevealed, 5f);
                Assert.That(table.IsViewerHandRevealed, Is.False, "tras jugar, la mano vuelve a ocultarse");
            }

            Assert.That(humanTurns, Is.GreaterThanOrEqualTo(4), "deberían haberse jugado varios turnos humanos");
            Assert.That(viewersSeen, Is.EquivalentTo(new[] { 0, 1 }), "ambos humanos deben haber jugado con su propia vista");
        }

        // Preferencias que tocan los tests de menú: se guardan antes y se restauran en TearDown
        // (que se ejecuta aunque el test falle) para no alterar las preferencias del desarrollador.
        private static readonly string[] MenuPrefKeys =
        {
            "escoba.setup.local.players", "escoba.setup.local.teams", "escoba.setup.local.seats",
            "escoba.setup.ai.players", "escoba.setup.ai.teams", "escoba.setup.ai.seats",
            "escoba.setup.name.0", "escoba.setup.name.1", "escoba.setup.name.2", "escoba.setup.name.3", "escoba.lastPreset",
            "escoba.language", "escoba.settings.musicVolume", "escoba.settings.sfxVolume", "escoba.settings.animationSpeed",
            "escoba.settings.highContrast", "escoba.settings.largeUi",
        };

        private Dictionary<string, string> _prefsBackup;

        [SetUp]
        public void BackupMenuPrefs()
        {
            _prefsBackup = BackupPrefs(MenuPrefKeys);
        }

        [TearDown]
        public void RestoreMenuPrefs()
        {
            if (_prefsBackup != null)
            {
                RestorePrefs(_prefsBackup);
                _prefsBackup = null;
            }
        }

        [UnityTest]
        public IEnumerator Menu_PlayerNames_AreUsedInGameAndRemembered()
        {
            string[] keys = MenuPrefKeys;
            {
                SceneManager.LoadScene(SceneNames.MainMenu);
                yield return null;
                yield return null;

                foreach (string key in keys)
                {
                    PlayerPrefs.DeleteKey(key);
                }

                var menu = Object.FindFirstObjectByType<MainMenuController>();
                menu.OpenSetup(true);
                yield return null;
                Assert.That(menu.Selection.PlayerCount, Is.EqualTo(2));
                Assert.That(menu.Selection.HumanCount, Is.EqualTo(2));
                FindInput("NameInput0").text = "  Laura  ";
                FindInput("NameInput1").text = "Pablo<b>";
                Assert.That(menu.Selection.Names[0], Is.EqualTo("Laura"));
                Assert.That(menu.Selection.Names[1], Is.EqualTo("Pablob"));

                menu.StartGame();
                yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.Game, 5f);
                yield return null;

                var table = Object.FindFirstObjectByType<TablePresenter>();
                Assert.That(table.SeatName(0), Is.EqualTo("Laura"));
                Assert.That(table.SeatName(1), Is.EqualTo("Pablob"));

                var pass = Object.FindFirstObjectByType<PassScreenPanel>(FindObjectsInactive.Include);
                yield return WaitFor(() => pass.IsShown, 30f);
                string title = pass.GetComponentInChildren<TMP_Text>().text;
                Assert.That(title, Does.Contain("Laura").Or.Contain("Pablob"), "la pantalla de pase usa el nombre elegido");

                // Al volver al menú, el modo "en este dispositivo" recuerda los nombres.
                SceneManager.LoadScene(SceneNames.MainMenu);
                yield return null;
                yield return null;
                menu = Object.FindFirstObjectByType<MainMenuController>();
                menu.OpenSetup(true);
                yield return null;
                Assert.That(FindInput("NameInput0").text, Is.EqualTo("Laura"));
            }
        }

        [UnityTest]
        public IEnumerator Game_LeavingToMenuMidTurnOrMidAnimation_DoesNotThrow()
        {
            yield return EnsureAppContext();

            // 1) Durante el turno del humano.
            GameController controller = null;
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Hard, 4, true), false, 4f, c => controller = c);
            var table = Object.FindFirstObjectByType<TablePresenter>();
            yield return WaitFor(() => table.IsWaitingForHuman, 30f);
            Assert.That(table.IsWaitingForHuman, Is.True);
            ClickMenuButton();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.MainMenu, 5f);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.MainMenu));

            // 2) En mitad de las animaciones (partida automática a velocidad normal).
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Medium, 3), true, 1f, c => controller = c);
            yield return new WaitForSeconds(1.5f);
            ClickMenuButton();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == SceneNames.MainMenu, 5f);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(SceneNames.MainMenu));
        }

        [UnityTest]
        public IEnumerator Menu_HowToPlayAndCredits_ShowEveryPageTranslated()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
            yield return null;
            yield return null;

            var menu = Object.FindFirstObjectByType<MainMenuController>();
            menu.OpenHowToPlay();
            yield return null;
            var howTo = Object.FindFirstObjectByType<HowToPlayPanel>();
            Assert.That(howTo != null && howTo.IsOpen, Is.True, "Cómo se juega se abre desde el menú");

            for (int page = 0; page < howTo.PageCount; page++)
            {
                Assert.That(howTo.PageIndex, Is.EqualTo(page));
                yield return null;
                AssertNoMissingTexts();
                Assert.That(howTo.VisibleCardSprites().All(s => s != null), Is.True, $"página {page + 1}: carta sin sprite");
                howTo.Next();
            }

            Assert.That(howTo.PageIndex, Is.EqualTo(howTo.PageCount - 1), "no pasa de la última página");
            howTo.Close();
            Assert.That(howTo.IsOpen, Is.False);

            menu.OpenCredits();
            yield return null;
            var credits = Object.FindFirstObjectByType<CreditsPanel>();
            Assert.That(credits != null && credits.IsOpen, Is.True);
            AssertNoMissingTexts();
            string text = credits.GetComponentsInChildren<TMP_Text>().Select(t => t.text).Aggregate(string.Empty, (a, b) => a + b);
            Assert.That(text, Does.Contain("Kevin MacLeod").And.Contain("creativecommons.org/licenses/by/4.0"), "crédito CC-BY de la música");
            credits.Close();
        }

        [UnityTest]
        public IEnumerator Effects_ParticlesExpireAndRoundSummaryRevealsAllRows()
        {
            yield return EnsureAppContext();
            GameController controller = null;
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy), false, 40f, c => controller = c);

            // Partículas: aparecen y se apagan solas.
            var effects = Object.FindFirstObjectByType<UiParticles>();
            Assert.That(effects, Is.Not.Null, "la mesa tiene capa de partículas");
            effects.Burst(Vector2.zero, ParticleStyle.Sparkle, 20);
            effects.Burst(Vector2.zero, ParticleStyle.Confetti, 20);
            Assert.That(effects.ActiveCount, Is.GreaterThanOrEqualTo(40));
            yield return WaitFor(() => effects.ActiveCount == 0, 5f);
            Assert.That(effects.ActiveCount, Is.Zero, "las partículas desaparecen");

            // Jugar (siempre la primera jugada legal) hasta el resumen de la primera ronda.
            var table = Object.FindFirstObjectByType<TablePresenter>();
            var summary = Object.FindFirstObjectByType<RoundSummaryPanel>(FindObjectsInactive.Include);
            float deadline = Time.realtimeSinceStartup + 90f;
            while (!summary.gameObject.activeSelf && Time.realtimeSinceStartup < deadline)
            {
                yield return WaitFor(() => table.IsWaitingForHuman || summary.gameObject.activeSelf, 20f);
                if (table.IsWaitingForHuman)
                {
                    table.SubmitAutomatically(LegalMoves.For(controller.ViewFor(0))[0]);
                    yield return null;
                }
            }

            Assert.That(summary.gameObject.activeSelf, Is.True, "debe aparecer el resumen de ronda");
            yield return WaitFor(() => !summary.IsRevealing, 10f);
            Assert.That(summary.IsRevealing, Is.False, "la animación del resumen termina");
            foreach (TMP_Text text in summary.GetComponentsInChildren<TMP_Text>())
            {
                Assert.That(text.maxVisibleLines, Is.GreaterThanOrEqualTo(text.textInfo.lineCount), $"{text.name}: todas las filas visibles");
            }

            summary.Continue();
        }

        [UnityTest]
        public IEnumerator Accessibility_HighContrastAndLargeUi_ApplyInGame()
        {
            yield return EnsureAppContext();
            UserSettings user = AppContext.User;
            bool previousContrast = user.HighContrast;
            bool previousLarge = user.LargeUi;
            user.SetHighContrast(false);
            user.SetLargeUi(false);

            GameController controller = null;
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy), false, 40f, c => controller = c);
            var table = Object.FindFirstObjectByType<TablePresenter>();
            yield return WaitFor(() => table.IsWaitingForHuman, 20f);
            Assert.That(table.IsWaitingForHuman, Is.True);

            // Seleccionar la primera carta de la mano: queda resaltada.
            Card first = controller.ViewFor(table.ViewerSeat).Hand[0];
            CardView card = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None).First(v => v.Card.HasValue && v.Card.Value == first);
            card.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
            yield return null;
            Assert.That(card.Highlight, Is.EqualTo(CardHighlight.Selected));
            Color normal = card.HighlightColor;

            user.SetHighContrast(true);
            Assert.That(AccessibilityOptions.HighContrast, Is.True);
            Assert.That(card.HighlightColor, Is.Not.EqualTo(normal), "el alto contraste cambia el resaltado al momento");

            var button = Object.FindFirstObjectByType<ScalableButton>();
            var label = Object.FindObjectsByType<ScalableText>(FindObjectsSortMode.None).Select(t => t.GetComponent<TMP_Text>()).First(t => t.gameObject.activeInHierarchy);
            float maxBefore = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
            user.SetLargeUi(true);
            Assert.That(button.transform.localScale.x, Is.EqualTo(button.LargeScale).Within(0.001f), "los botones de jugada crecen");
            Assert.That(label.enableAutoSizing, Is.True);
            Assert.That(label.fontSizeMax, Is.GreaterThan(maxBefore), "los textos pueden crecer");

            user.SetLargeUi(false);
            Assert.That(button.transform.localScale.x, Is.EqualTo(1f).Within(0.001f));

            user.SetHighContrast(previousContrast);
            user.SetLargeUi(previousLarge);
        }

        // { jugadores, parejas (0/1) }
        private static readonly int[][] PortraitConfigurations = { new[] { 2, 0 }, new[] { 3, 0 }, new[] { 4, 0 }, new[] { 4, 1 } };

        [UnityTest]
        public IEnumerator Portrait_BotGameEndsWithoutErrors([ValueSource(nameof(PortraitConfigurations))] int[] configuration)
        {
            yield return EnsureAppContext();
            GameController controller = null;
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy, configuration[0], configuration[1] == 1), true, 40f, c => controller = c);
            Object.FindFirstObjectByType<ScreenOrientationWatcher>().ForceOrientation(UiOrientation.Portrait);

            yield return WaitFor(() => controller.State != null && controller.State.Phase == GamePhase.GameOver, GameTimeoutSeconds);
            Assert.That(controller.State.Phase, Is.EqualTo(GamePhase.GameOver), $"semilla {controller.Seed}: la partida no terminó a tiempo");
            Assert.That(Object.FindFirstObjectByType<TablePresenter>().Orientation, Is.EqualTo(UiOrientation.Portrait));
        }

        [UnityTest]
        public IEnumerator Portrait_CardsAndControlsFitWithoutOverlapping([ValueSource(nameof(PortraitConfigurations))] int[] configuration)
        {
            yield return EnsureAppContext();
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy, configuration[0], configuration[1] == 1), false, 40f, c => { });
            var watcher = Object.FindFirstObjectByType<ScreenOrientationWatcher>();
            watcher.ForceOrientation(UiOrientation.Portrait);
            var table = Object.FindFirstObjectByType<TablePresenter>();
            yield return WaitFor(() => table.IsWaitingForHuman, 20f);
            Assert.That(table.IsWaitingForHuman, Is.True);
            CardView[] cards = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None).Where(v => v.gameObject.activeInHierarchy).ToArray();
            yield return WaitFor(() => cards.All(v => !v.IsMoving), 5f);
            yield return null;

            Rect safe = ScreenRect(Object.FindFirstObjectByType<SafeArea>().transform);
            Rect tableArea = ScreenRect(GameObject.Find("TableArea").transform);
            var controls = new[] { "PlayButton", "UndoButton", "MenuButton", "Scoreboard", "DeckBack" }
                .Select(name => (name, rect: ScreenRect(GameObject.Find(name).transform)))
                .Concat(Object.FindObjectsByType<SeatPanelView>(FindObjectsSortMode.None).Select(panel => (panel.name, rect: ScreenRect(panel.transform))))
                .ToArray();
            Assert.That(controls.Count(c => c.name.StartsWith("SeatPanel_")), Is.EqualTo(configuration[0]), "una ficha por jugador");

            Assert.That(Contains(safe, tableArea), Is.True, "la mesa cabe en la zona segura");
            foreach ((string name, Rect rect) in controls)
            {
                Assert.That(Contains(safe, rect), Is.True, $"{name} cabe en la zona segura");
                Assert.That(rect.Overlaps(tableArea), Is.False, $"{name} pisa la mesa");
                foreach ((string other, Rect otherRect) in controls)
                {
                    Assert.That(other == name || !rect.Overlaps(otherRect), Is.True, $"{name} pisa {other}");
                }
            }

            // Los rivales van en fila arriba: sus manos, en horizontal y por encima de la mesa.
            foreach (CardView back in cards.Where(v => !v.Card.HasValue))
            {
                Assert.That(ScreenRect(back.Rect).yMin, Is.GreaterThanOrEqualTo(tableArea.yMax - 0.5f), "dorso rival por encima de la mesa");
            }

            Assert.That(cards.Length, Is.GreaterThan(0));
            foreach (CardView card in cards)
            {
                Rect rect = ScreenRect(card.Rect);
                string label = card.Card.HasValue ? card.Card.Value.ToString() : "dorso";
                Assert.That(Contains(safe, rect), Is.True, $"{label} cabe en la zona segura");
                Assert.That(Contains(tableArea, rect) || !rect.Overlaps(tableArea), Is.True, $"{label}: o está en la mesa o fuera de ella");
                foreach ((string name, Rect control) in controls)
                {
                    Assert.That(rect.Overlaps(control), Is.False, $"{label} pisa {name}");
                }
            }

            // Volver a horizontal recoloca la mesa con el perfil de siempre.
            watcher.ForceOrientation(UiOrientation.Landscape);
            yield return null;
            Assert.That(table.Layout.MaxTableCardsPerRow, Is.EqualTo(TableLayoutProfile.Landscape.MaxTableCardsPerRow));
        }

        [UnityTest]
        public IEnumerator Rotation_DuringDealsAndCaptures_TableStaysConsistentAndOnScreen()
        {
            yield return EnsureAppContext();
            GameController controller = null;
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy, 3), true, 1f, c => controller = c);
            var watcher = Object.FindFirstObjectByType<ScreenOrientationWatcher>();
            Transform safeArea = Object.FindFirstObjectByType<SafeArea>().transform;

            // Giros a velocidad normal (reparto y primeras jugadas con cartas en vuelo) y luego
            // rápida hasta el final. Si la mesa deja de coincidir con el motor, GameController
            // escribe un error y el test falla.
            int rotations = 0;
            float start = Time.realtimeSinceStartup;
            while (controller.State == null || controller.State.Phase != GamePhase.GameOver)
            {
                if (rotations == 30)
                {
                    controller.SetDebugSpeed(40f);
                }

                UiOrientation next = rotations % 2 == 0 ? UiOrientation.Portrait : UiOrientation.Landscape;
                watcher.ForceOrientation(next);
                rotations++;
                yield return null;

                // Tras recolocar, ninguna carta queda fuera de la pantalla (ni camino de una baza
                // que estaba en otro sitio).
                Rect safe = ScreenRect(safeArea);
                foreach (CardView card in Object.FindObjectsByType<CardView>(FindObjectsSortMode.None))
                {
                    Assert.That(Contains(safe, ScreenRect(card.Rect)), Is.True,
                        $"giro {rotations} ({next}): {(card.Card.HasValue ? card.Card.Value.ToString() : "dorso")} fuera de la pantalla " +
                        $"(carta {ScreenRect(card.Rect)}, pantalla {safe}, pos {card.Rect.anchoredPosition}, destino {card.Destination}, moviéndose {card.IsMoving})");
                }

                yield return new WaitForSecondsRealtime(rotations < 30 ? 0.11f : 0.03f);
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(GameTimeoutSeconds), $"semilla {controller.Seed}: la partida no terminó a tiempo");
            }

            Assert.That(rotations, Is.GreaterThan(30));
        }

        [UnityTest]
        public IEnumerator Rotation_WhileDragging_CancelsDragAndKeepsSelection()
        {
            yield return EnsureAppContext();
            GameController controller = null;
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy, 2), false, 40f, c => controller = c);
            var watcher = Object.FindFirstObjectByType<ScreenOrientationWatcher>();
            var table = Object.FindFirstObjectByType<TablePresenter>();
            yield return WaitFor(() => table.IsWaitingForHuman, 20f);
            Assert.That(table.IsWaitingForHuman, Is.True);

            IReadOnlyList<Card> hand = controller.ViewFor(table.ViewerSeat).Hand;
            CardView[] views = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None)
                .Where(v => v.Card.HasValue && hand.Contains(v.Card.Value)).ToArray();
            yield return WaitFor(() => views.All(v => !v.IsMoving), 5f);
            CardView dragged = views[0];
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = dragged.Rect.position };

            dragged.OnBeginDrag(pointer);
            Assert.That(dragged.IsDragging, Is.True);
            Assert.That(dragged.Highlight, Is.EqualTo(CardHighlight.Selected), "arrastrar elige la carta");
            pointer.delta = new Vector2(0f, 200f);
            dragged.OnDrag(pointer);

            watcher.ForceOrientation(UiOrientation.Portrait);
            yield return null;
            yield return null;

            Assert.That(dragged.IsDragging, Is.False, "el giro corta el arrastre");
            Vector2 placed = dragged.Rect.anchoredPosition;
            dragged.OnDrag(pointer);
            Assert.That(dragged.Rect.anchoredPosition, Is.EqualTo(placed), "el resto del arrastre se ignora");
            dragged.OnEndDrag(pointer);
            Assert.That(table.IsWaitingForHuman, Is.True, "soltar tras el giro no juega la carta");

            Assert.That(dragged.Highlight, Is.EqualTo(CardHighlight.Selected), "la selección se conserva");
            Assert.That(dragged.Rect.anchoredPosition, Is.EqualTo(dragged.Destination));
            foreach (CardView other in views.Where(v => v != dragged))
            {
                Assert.That(dragged.Destination.y, Is.GreaterThan(other.Destination.y), "la elegida sigue subida");
                Assert.That(other.IsMoving, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator Portrait_Overlays_FitOnScreen()
        {
            yield return EnsureAppContext();
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy, 4, true), false, 40f, c => { });
            Object.FindFirstObjectByType<ScreenOrientationWatcher>().ForceOrientation(UiOrientation.Portrait);
            yield return null;
            Rect safe = ScreenRect(Object.FindFirstObjectByType<SafeArea>().transform);

            var panels = new (Component overlay, string panel)[]
            {
                (Object.FindFirstObjectByType<RoundSummaryPanel>(FindObjectsInactive.Include), "Panel"),
                (Object.FindFirstObjectByType<GameOverPanel>(FindObjectsInactive.Include), "Panel"),
                (Object.FindFirstObjectByType<PassScreenPanel>(FindObjectsInactive.Include), "Panel"),
                (Object.FindFirstObjectByType<PausePanel>(FindObjectsInactive.Include), "Content"),
                (Object.FindFirstObjectByType<TutorialPanel>(FindObjectsInactive.Include), "Content"),
            };

            foreach ((Component overlay, string panelName) in panels)
            {
                Assert.That(overlay, Is.Not.Null);
                Transform panel = overlay.transform.Find(panelName);
                Rect panelRect = ScreenRect(panel);
                Assert.That(Contains(safe, panelRect), Is.True, $"{overlay.name}/{panelName} cabe en la zona segura");
                foreach (Transform child in overlay.transform.GetComponentsInChildren<Transform>(true))
                {
                    if (child == overlay.transform || child == panel || child.parent != overlay.transform && child.parent != panel)
                    {
                        continue;
                    }

                    if (child.GetComponent<TMP_Text>() != null || child.GetComponent<UnityEngine.UI.Button>() != null)
                    {
                        Assert.That(Contains(panelRect, ScreenRect(child)), Is.True, $"{overlay.name}/{child.name} dentro de su panel");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator Portrait_Menus_FitOnScreenWithoutOverlapping()
        {
            yield return EnsureAppContext();
            SceneManager.LoadScene(SceneNames.MainMenu);
            yield return null;
            yield return null;
            Object.FindFirstObjectByType<ScreenOrientationWatcher>().ForceOrientation(UiOrientation.Portrait);
            yield return null;
            Rect safe = ScreenRect(Object.FindFirstObjectByType<SafeArea>().transform);

            // Paneles (activos o no: la colocación vertical se aplica a todos) y, dentro de cada
            // uno, los contenedores cuyos controles no deben pisarse entre sí.
            var panels = new (string panel, string[] groups)[]
            {
                ("MainPanel", new[] { "" }),
                ("SetupPanel", new[] { "", "SeatRow0", "SeatRow1", "SeatRow2", "SeatRow3" }),
                ("SettingsPanel", new[] { "", "FullscreenRow" }),
                ("HowToPlayPanel", new[] { "" }),
                ("CreditsPanel", new[] { "" }),
                ("OnlinePanel", new[] { "EntryView", "RoomView", "RoomView/HostControls" }),
            };

            Transform root = Object.FindFirstObjectByType<SafeArea>().transform;
            foreach ((string panelName, string[] groups) in panels)
            {
                Transform panel = root.Find(panelName);
                Assert.That(panel, Is.Not.Null, panelName);
                Rect panelRect = ScreenRect(panel);
                Assert.That(Contains(safe, panelRect), Is.True, $"{panelName} cabe en la zona segura");

                foreach (UnityEngine.UI.Graphic graphic in panel.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                {
                    if (graphic.transform == panel || graphic.GetComponentInParent<UnityEngine.UI.Selectable>(true) is UnityEngine.UI.Slider)
                    {
                        continue;
                    }

                    Assert.That(Contains(panelRect, ScreenRect(graphic.transform)), Is.True, $"{panelName}: {graphic.name} ({graphic.transform.parent.name}) dentro del panel");
                }

                foreach (string group in groups)
                {
                    Transform container = group.Length == 0 ? panel : panel.Find(group);
                    Assert.That(container, Is.Not.Null, $"{panelName}/{group}");
                    var controls = container.Cast<Transform>()
                        .Where(t => t.gameObject.activeSelf && t.GetComponent<UnityEngine.UI.Selectable>() != null)
                        .Select(t => (t.name, rect: ScreenRect(t))).ToArray();
                    for (int i = 0; i < controls.Length; i++)
                    {
                        for (int j = i + 1; j < controls.Length; j++)
                        {
                            Assert.That(controls[i].rect.Overlaps(controls[j].rect), Is.False, $"{panelName}: {controls[i].name} pisa {controls[j].name}");
                        }
                    }
                }
            }

            // Cómo se juega: en cada página, las cartas del ejemplo caben en el panel sin pisarse.
            var howTo = Object.FindFirstObjectByType<HowToPlayPanel>(FindObjectsInactive.Include);
            howTo.Open();
            yield return null;
            Rect howToRect = ScreenRect(howTo.transform);
            for (int page = 0; page < howTo.PageCount; page++)
            {
                howTo.ShowPage(page);
                Rect[] cards = howTo.transform.Find("Example").Cast<Transform>()
                    .Where(t => t.gameObject.activeSelf && t.name.StartsWith("Card")).Select(ScreenRect).ToArray();
                for (int i = 0; i < cards.Length; i++)
                {
                    Assert.That(Contains(howToRect, cards[i]), Is.True, $"página {page}: carta {i} dentro del panel");
                    for (int j = i + 1; j < cards.Length; j++)
                    {
                        Assert.That(cards[i].Overlaps(cards[j]), Is.False, $"página {page}: cartas {i} y {j} se pisan");
                    }
                }
            }

            howTo.Close();
        }

        private static Rect ScreenRect(Transform transform)
        {
            var corners = new Vector3[4];
            ((RectTransform)transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static bool Contains(Rect outer, Rect inner)
        {
            const float tolerance = 0.5f;
            return inner.xMin >= outer.xMin - tolerance && inner.yMin >= outer.yMin - tolerance
                && inner.xMax <= outer.xMax + tolerance && inner.yMax <= outer.yMax + tolerance;
        }

        [UnityTest]
        public IEnumerator CardHover_PointerEnterExit_LiftsVisualOnly()
        {
            yield return EnsureAppContext();
            GameController controller = null;
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy), false, 40f, c => controller = c);
            var table = Object.FindFirstObjectByType<TablePresenter>();
            yield return WaitFor(() => table.IsWaitingForHuman, 20f);
            Assert.That(table.IsWaitingForHuman, Is.True);

            Card first = controller.ViewFor(table.ViewerSeat).Hand[0];
            CardView card = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None).First(v => v.Card.HasValue && v.Card.Value == first);
            yield return WaitFor(() => !card.IsMoving, 5f);
            Vector2 rootPosition = card.Rect.anchoredPosition;
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);

            card.OnPointerEnter(pointer);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(card.Lifted, Is.True, "la carta de la mano se eleva al pasar el ratón");
            Assert.That(card.Visual.anchoredPosition.y, Is.GreaterThan(0f));
            Assert.That(card.Rect.anchoredPosition, Is.EqualTo(rootPosition), "la carta (y su zona de toque) no se mueve");

            card.OnPointerExit(pointer);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(card.Lifted, Is.False);
            Assert.That(card.Visual.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator Scoreboard_PointsGoUp_CountsUpToTheNewScore()
        {
            yield return EnsureAppContext();
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy), false, 40f, c => { });
            // Con el reparto ya pintado: el juego no vuelve a tocar el marcador hasta la jugada.
            var table = Object.FindFirstObjectByType<TablePresenter>();
            yield return WaitFor(() => table.IsWaitingForHuman, 20f);
            var hud = Object.FindFirstObjectByType<HudView>();
            string[] names = { "A", "B" };
            hud.SetScores(names, new[] { 0, 0 });
            Assert.That(hud.ScoreText(0), Is.EqualTo("0"));

            hud.SetScores(names, new[] { 6, 0 });
            yield return null;
            Assert.That(int.Parse(hud.ScoreText(0)), Is.LessThan(6), "el número cuenta hacia arriba");
            yield return new WaitForSeconds(0.8f);
            Assert.That(hud.ScoreText(0), Is.EqualTo("6"));

            hud.SetScores(names, new[] { 0, 0 });
            Assert.That(hud.ScoreText(0), Is.EqualTo("0"), "al bajar (partida nueva) cambia al momento");
            yield return null;
        }

        [UnityTest]
        public IEnumerator CardTilt_DuringFlight_LeansAndEndsStraight()
        {
            yield return EnsureAppContext();
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy), false, 40f, c => { });
            var table = Object.FindFirstObjectByType<TablePresenter>();
            yield return WaitFor(() => table.IsWaitingForHuman, 20f);
            CardView card = Object.FindObjectsByType<CardView>(FindObjectsSortMode.None).First(v => v.FaceUp);

            card.Tilt(10f, 0.4f);
            yield return new WaitForSeconds(0.2f);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, card.transform.localEulerAngles.z)), Is.GreaterThan(2f), "se inclina a mitad del vuelo");
            yield return new WaitForSeconds(0.4f);
            Assert.That(card.transform.localRotation, Is.EqualTo(Quaternion.identity), "llega recta");
        }

        private static void AssertNoMissingTexts()
        {
            foreach (TMP_Text text in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                Assert.That(text.text, Does.Not.StartWith("["), $"texto sin traducir en {text.name}: {text.text}");
                Assert.That(text.text, Does.Not.Contain("{0}"), $"texto sin parámetros en {text.name}: {text.text}");
            }
        }

        /// <summary>Pulsa "Menú" (abre la pausa) y después "Salir al menú".</summary>
        private static void ClickMenuButton()
        {
            var menuButton = Object.FindFirstObjectByType<GameMenuButton>();
            Assert.That(menuButton, Is.Not.Null);
            menuButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            var pause = Object.FindFirstObjectByType<PausePanel>(FindObjectsInactive.Include);
            Assert.That(pause.IsOpen, Is.True, "el botón Menú abre la pausa");
            Assert.That(Time.timeScale, Is.EqualTo(0f), "la pausa detiene el tiempo de juego");
            pause.QuitToMenu();
        }

        [UnityTest]
        public IEnumerator Settings_ChangesApplyAndPersist_PauseFreezesAndResumes()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
            yield return null;
            yield return null;

            var menu = Object.FindFirstObjectByType<MainMenuController>();
            menu.OpenSettings();
            yield return null;
            var settings = Object.FindFirstObjectByType<SettingsPanel>();
            Assert.That(settings != null && settings.IsOpen, Is.True, "el panel de Ajustes se abre desde el menú");

            UserSettings user = AppContext.User;
            string previousLanguage = user.Language;
            float previousMusic = user.MusicVolume;
            AnimationSpeedLevel previousSpeed = user.Speed;
            user.SetMusicVolume(0.5f);
            Assert.That(AppContext.Audio.CurrentMusic, Is.EqualTo(AppContext.Settings.Audio.MenuMusic), "en el menú suena su tema");
            user.SetLanguage("en");
            user.SetSpeed(AnimationSpeedLevel.Fast);
            user.SetMusicVolume(0f);
            yield return null;
            Assert.That(Localization.Service.CurrentLanguage, Is.EqualTo("en"));
            Assert.That(PlayerPrefs.GetString("escoba.language"), Is.EqualTo("en"), "el idioma se guarda");
            Assert.That(PlayerPrefs.GetInt("escoba.settings.animationSpeed"), Is.EqualTo((int)AnimationSpeedLevel.Fast));
            Assert.That(AppContext.Audio.IsMusicPlaying, Is.False, "con volumen 0 la música se detiene");
            foreach (TMP_Text text in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                Assert.That(text.text, Does.Not.StartWith("["), $"texto sin traducir en {text.name}: {text.text}");
            }

            settings.Close();
            Assert.That(settings.IsOpen, Is.False);
            user.SetMusicVolume(0.5f);

            // En partida: la velocidad elegida se aplica y la pausa congela y reanuda el juego.
            yield return LoadGame(MatchConfig.Versus(DefaultPreset(), BotDifficulty.Easy), false, 1f, c => { });
            var table = Object.FindFirstObjectByType<TablePresenter>();
            Assert.That(table.Speed, Is.EqualTo(AppContext.Settings.AnimationSpeed * UserSettings.SpeedMultiplierOf(AnimationSpeedLevel.Fast)).Within(0.001f));
            Assert.That(System.Linq.Enumerable.Contains(AppContext.Settings.Audio.GameMusic, AppContext.Audio.CurrentMusic), Is.True,
                "en partida suena una de las pistas de partida");

            Object.FindFirstObjectByType<GameMenuButton>().GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            var pause = Object.FindFirstObjectByType<PausePanel>(FindObjectsInactive.Include);
            Assert.That(pause.IsOpen, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            user.SetSpeed(AnimationSpeedLevel.Slow);
            Assert.That(table.Speed, Is.EqualTo(AppContext.Settings.AnimationSpeed * UserSettings.SpeedMultiplierOf(AnimationSpeedLevel.Slow)).Within(0.001f),
                "el cambio de velocidad se aplica en la partida en curso");
            pause.Resume();
            Assert.That(pause.IsOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // Deja la sesión como estaba (las preferencias guardadas las restaura TearDown).
            user.SetLanguage(previousLanguage);
            user.SetMusicVolume(previousMusic);
            user.SetSpeed(previousSpeed);
        }

        private static TMP_InputField FindInput(string name)
        {
            foreach (TMP_InputField input in Object.FindObjectsByType<TMP_InputField>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (input.name == name)
                {
                    return input;
                }
            }

            Assert.Fail($"No se encontró el campo {name}");
            return null;
        }

        private static Dictionary<string, string> BackupPrefs(IEnumerable<string> keys)
        {
            var backup = new Dictionary<string, string>();
            foreach (string key in keys)
            {
                if (PlayerPrefs.HasKey(key))
                {
                    backup[key] = PlayerPrefs.GetString(key, null) ?? PlayerPrefs.GetInt(key).ToString();
                }
                else
                {
                    backup[key] = null;
                }
            }

            return backup;
        }

        private static void RestorePrefs(Dictionary<string, string> backup)
        {
            foreach (KeyValuePair<string, string> entry in backup)
            {
                if (entry.Value == null)
                {
                    PlayerPrefs.DeleteKey(entry.Key);
                }
                else if (int.TryParse(entry.Value, out int number) && !entry.Key.Contains("seats") && !entry.Key.Contains("name"))
                {
                    PlayerPrefs.SetInt(entry.Key, number);
                }
                else
                {
                    PlayerPrefs.SetString(entry.Key, entry.Value);
                }
            }

            PlayerPrefs.Save();
        }

        private static bool SummaryVisible() => Object.FindFirstObjectByType<RoundSummaryPanel>() != null;
    }
}
