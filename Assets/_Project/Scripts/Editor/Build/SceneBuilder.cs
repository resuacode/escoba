using System;
using Escoba.App;
using Escoba.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Escoba.Editor.Build.UiFactory;
using Object = UnityEngine.Object;

namespace Escoba.Editor.Build
{
    /// <summary>
    /// Construye las escenas Boot, MainMenu y Game y el prefab de carta de forma reproducible
    /// (menú <c>Escoba/Build/...</c>). Sobrescribe las escenas: los ajustes visuales que deban
    /// conservarse se hacen aquí, no a mano en la escena.
    /// Coordenadas en unidades del Canvas de referencia 1920×1080, con origen en el centro.
    /// </summary>
    public static class SceneBuilder
    {
        public const string ScenesFolder = "Assets/_Project/Scenes";
        public const string CardPrefabPath = "Assets/_Project/Prefabs/CardView.prefab";

        private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
        private static Color FeltColor => Theme.Felt;

        // Huecos de asiento en el orden de SeatLayout: abajo, derecha, arriba, izquierda.
        private static readonly Vector2[] HandPositions = { new Vector2(0f, -400f), new Vector2(720f, 20f), new Vector2(0f, 420f), new Vector2(-720f, 20f) };
        private static readonly Vector2[] SeatPanelPositions = { new Vector2(-470f, -430f), new Vector2(820f, -230f), new Vector2(-470f, 430f), new Vector2(-820f, 230f) };
        private static readonly string[] SlotNames = { "Bottom", "Right", "Top", "Left" };

        // En vertical (referencia 1080×1920): los rivales van en fila arriba (derecha, enfrente e
        // izquierda pasan a arriba a la derecha, arriba al centro y arriba a la izquierda), cada uno
        // con su ficha encima de su mano.
        private static readonly Vector2[] PortraitHandPositions = { new Vector2(0f, -500f), new Vector2(340f, 520f), new Vector2(0f, 520f), new Vector2(-340f, 520f) };
        private static readonly Vector2[] PortraitSeatPanelPositions = { new Vector2(-380f, -790f), new Vector2(340f, 700f), new Vector2(0f, 700f), new Vector2(-340f, 700f) };

        [MenuItem("Escoba/Build/Rebuild All (assets + scenes)")]
        public static void RebuildAll()
        {
            GameSettings settings = DefaultAssetsBuilder.CreateAll();
            CardView cardPrefab = BuildCardPrefab();
            BuildBoot(settings);
            BuildMainMenu(settings);
            BuildGame(settings, cardPrefab);
            EditorSceneManager.OpenScene($"{ScenesFolder}/{SceneNames.Boot}.unity");
            Debug.Log("[Escoba] Escenas reconstruidas.");
        }

        [MenuItem("Escoba/Build/Rebuild Game Scene")]
        public static void RebuildGame()
        {
            GameSettings settings = DefaultAssetsBuilder.CreateAll();
            BuildGame(settings, BuildCardPrefab());
        }

        [MenuItem("Escoba/Build/Rebuild Main Menu Scene")]
        public static void RebuildMainMenu()
        {
            BuildMainMenu(DefaultAssetsBuilder.CreateAll());
        }

        // ---------------------------------------------------------------- Prefab de carta

        public static CardView BuildCardPrefab()
        {
            var root = new GameObject("CardView", typeof(RectTransform));
            root.layer = LayerMask.NameToLayer("UI");
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(126f, 180f);

            // Zona de toque fija (no se mueve al elevar la carta: sin parpadeo en el borde).
            Image hitArea = CreateImage(root.transform, "HitArea", Color.clear, null, true);
            Stretch(hitArea.rectTransform);

            // Sombra sobre la mesa: se queda abajo cuando la parte visual se eleva.
            Image shadow = CreateImage(root.transform, "Shadow", new Color(1f, 1f, 1f, 0.8f), Theme.CardShadow);
            Stretch(shadow.rectTransform, -3f);
            shadow.rectTransform.anchoredPosition = new Vector2(4f, -6f);

            RectTransform visual = CreateRect("Visual", root.transform);
            Stretch(visual);

            Image highlight = CreateImage(visual, "Highlight", Gold, Theme.Frame);
            Stretch(highlight.rectTransform, -8f);
            highlight.enabled = false;

            Image face = CreateImage(visual, "Face", Color.white);
            Stretch(face.rectTransform);

            Image shade = CreateImage(visual, "Shade", new Color(0f, 0f, 0f, 0.45f));
            Stretch(shade.rectTransform);
            shade.enabled = false;

            var view = root.AddComponent<CardView>();
            SetField(view, "_image", face);
            SetField(view, "_highlight", highlight);
            SetField(view, "_shade", shade);
            SetField(view, "_visual", visual);
            SetField(view, "_shadow", shadow);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, CardPrefabPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<CardView>();
        }

        // ---------------------------------------------------------------- Boot

        private static void BuildBoot(GameSettings settings)
        {
            Scene scene = NewScene();
            // Crear una escena nueva descarga los assets no usados: recargar referencias por ruta.
            settings = AssetDatabase.LoadAssetAtPath<GameSettings>(DefaultAssetsBuilder.GameSettingsPath);
            CreateCommon(settings, false);
            new GameObject("BootLoader").AddComponent<BootLoader>();
            Save(scene, SceneNames.Boot);
        }

        // ---------------------------------------------------------------- Menú principal

        private static void BuildMainMenu(GameSettings settings)
        {
            Scene scene = NewScene();
            settings = AssetDatabase.LoadAssetAtPath<GameSettings>(DefaultAssetsBuilder.GameSettingsPath);
            RectTransform safe = CreateCommon(settings, true);

            TextMeshProUGUI title = CreateText(safe, "Title", "app.title", 160f, TextAlignmentOptions.Center, Gold);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -165f), new Vector2(1200f, 200f));
            // En vertical, anclado al centro como la botonera: en móviles más alargados que 9:16
            // título y botonera bajan juntos en lugar de separarse.
            Portrait(title.rectTransform, Center, new Vector2(0f, 770f), new Vector2(1000f, 200f));
            TitleStyle(title);
            AddDivider(title, 0f).rectTransform.sizeDelta *= 1.5f;

            // Menú principal: botonera sobre un panel de madera.
            Image mainBackground = CreateImage(safe, "MainPanel", Color.white, PanelSprite);
            RectTransform main = mainBackground.rectTransform;
            Place(main, Center, new Vector2(0f, -120f), new Vector2(780f, 704f));
            VerticalLayout(main, 14f);
            main.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, 44, 44);
            // En vertical, botonera casi a lo ancho y botones más altos (a la medida del pulgar).
            PortraitMove(main, new Vector2(0f, -40f), new Vector2(940f, 900f));

            Vector2 menuButton = new Vector2(660f, 76f);
            Button playAi = CreateButton(main, "PlayAiButton", "menu.play_ai", menuButton);
            MakePrimary(playAi);
            Button playLocal = CreateButton(main, "PlayLocalButton", "menu.play_local", menuButton);
            Button playOnline = CreateButton(main, "PlayOnlineButton", "menu.play_online", menuButton);
            Button tutorial = CreateButton(main, "TutorialButton", "menu.tutorial", menuButton);
            Button howTo = CreateButton(main, "HowToPlayButton", "menu.how_to_play", menuButton);
            Button settingsButton = CreateButton(main, "SettingsButton", "menu.settings", menuButton);
            Button quit = CreateButton(main, "QuitButton", "menu.quit", menuButton);
            foreach (Button button in new[] { playAi, playLocal, playOnline, tutorial, howTo, settingsButton, quit })
            {
                var rect = (RectTransform)button.transform;
                PortraitMove(rect, rect.anchoredPosition, new Vector2(820f, 98f));
            }

            TextMeshProUGUI version = CreateText(safe, "Version", null, 24f, TextAlignmentOptions.BottomRight, new Color(1f, 1f, 1f, 0.6f));
            Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(-220f, 30f), new Vector2(420f, 40f));
            version.gameObject.AddComponent<VersionLabel>();
            version.raycastTarget = true;

            Button credits = CreateButton(safe, "CreditsButton", "menu.credits", new Vector2(240f, 64f), 30f);
            Place((RectTransform)credits.transform, new Vector2(0f, 0f), new Vector2(150f, 62f), new Vector2(240f, 64f));

            // Nueva partida (dos columnas)
            Image setupBackground = CreateImage(safe, "SetupPanel", Color.white, PanelSprite, true);
            RectTransform setup = setupBackground.rectTransform;
            Place(setup, Center, new Vector2(0f, -10f), new Vector2(1640f, 960f));

            // En vertical, una sola columna: jugadores, modo y asientos; luego reglas y dificultad.
            PortraitMove(setup, Vector2.zero, new Vector2(1000f, 1600f));
            TextMeshProUGUI setupTitle = PanelTitle(setup, "setup.title", 60f, new Vector2(0f, -60f), new Vector2(1000f, 80f));
            PortraitMove(setupTitle.rectTransform, new Vector2(0f, -60f), new Vector2(900f, 80f));

            // Columna izquierda: jugadores, modo y asientos
            const float leftX = -400f;
            Label(setup, "PlayersLabel", "setup.players", 38f, new Vector2(leftX, -150f), new Vector2(700f, 56f), TextLight);
            Button[] counts = ButtonRow(setup, "PlayerCount", new[] { (string)null, null, null }, new Vector2(leftX, -230f), new Vector2(150f, 80f), 20f);
            for (int i = 0; i < counts.Length; i++)
            {
                counts[i].GetComponentInChildren<TMP_Text>().text = (i + 2).ToString();
            }

            Button[] modes = ButtonRow(setup, "Mode", new[] { "setup.mode.individual", "setup.mode.teams" }, new Vector2(leftX, -330f), new Vector2(300f, 80f), 30f);
            PortraitMove(setup, "PlayersLabel", new Vector2(0f, -150f));
            PortraitRow(counts, -leftX, -230f);
            PortraitRow(modes, -leftX, -330f);

            var seatRows = new Object[4];
            var nameInputs = new Object[4];
            var namePlaceholders = new Object[4];
            var botLabels = new Object[4];
            var seatButtons = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                RectTransform row = CreateRect($"SeatRow{i}", setup);
                Place(row, new Vector2(0.5f, 1f), new Vector2(leftX, -430f - (i * 82f)), new Vector2(640f, 72f));
                PortraitMove(row, new Vector2(0f, -430f - (i * 82f)));

                TMP_InputField nameInput = CreateInputField(row, $"NameInput{i}", "player.human", new Vector2(320f, 64f), 32f);
                Place((RectTransform)nameInput.transform, Center, new Vector2(-150f, 0f), new Vector2(320f, 64f));
                TextMeshProUGUI botLabel = CreateText(row, "BotLabel", "player.bot", 34f, TextAlignmentOptions.Left, TextLight);
                Place(botLabel.rectTransform, Center, new Vector2(-150f, 0f), new Vector2(320f, 64f));

                Button seatButton = CreateButton(row, "SeatButton", "setup.seat.human", new Vector2(260f, 68f), 32f);
                Place((RectTransform)seatButton.transform, Center, new Vector2(180f, 0f), new Vector2(260f, 68f));
                seatRows[i] = row.gameObject;
                nameInputs[i] = nameInput;
                namePlaceholders[i] = nameInput.placeholder.GetComponent<LocalizedText>();
                botLabels[i] = botLabel.GetComponent<LocalizedText>();
                seatButtons[i] = seatButton;
            }

            // Columna derecha: reglas y dificultad
            const float rightX = 400f;
            Label(setup, "RulesLabel", "setup.rules", 38f, new Vector2(rightX, -150f), new Vector2(700f, 56f), TextLight);
            var presets = new Object[3];
            string[] presetKeys = { "setup.preset.classic21", "setup.preset.quick15", "setup.preset.long31" };
            for (int i = 0; i < presets.Length; i++)
            {
                Button preset = CreateButton(setup, $"Preset{i}", presetKeys[i], new Vector2(560f, 78f), 34f);
                Place((RectTransform)preset.transform, new Vector2(0.5f, 1f), new Vector2(rightX, -230f - (i * 92f)), new Vector2(560f, 78f));
                PortraitMove((RectTransform)preset.transform, new Vector2(0f, -870f - (i * 92f)));
                presets[i] = preset;
            }

            PortraitMove(setup, "RulesLabel", new Vector2(0f, -790f));

            Label(setup, "DifficultyLabel", "setup.difficulty", 38f, new Vector2(rightX, -520f), new Vector2(700f, 56f), TextLight);
            Button[] difficulties = ButtonRow(setup, "Difficulty", new[] { "setup.difficulty.easy", "setup.difficulty.medium", "setup.difficulty.hard" },
                new Vector2(rightX, -600f), new Vector2(180f, 78f), 16f);
            PortraitMove(setup, "DifficultyLabel", new Vector2(0f, -1160f));
            PortraitRow(difficulties, -rightX, -1240f);

            TextMeshProUGUI needHuman = CreateText(setup, "NeedHuman", "setup.need_human", 30f, TextAlignmentOptions.Center, Gold);
            Place(needHuman.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(1200f, 50f));
            PortraitMove(needHuman.rectTransform, new Vector2(0f, 180f), new Vector2(900f, 70f));

            Button back = CreateButton(setup, "BackButton", "common.back", new Vector2(320f, 96f));
            Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(-220f, 85f), new Vector2(320f, 96f));
            Button start = CreateButton(setup, "StartButton", "setup.start", new Vector2(320f, 96f));
            Place((RectTransform)start.transform, new Vector2(0.5f, 0f), new Vector2(220f, 85f), new Vector2(320f, 96f));
            MakePrimary(start);

            SettingsPanel settingsPanel = BuildSettingsPanel(safe);
            HowToPlayPanel howToPlayPanel = BuildHowToPlayPanel(safe);
            CreditsPanel creditsPanel = BuildCreditsPanel(safe);
            OnlineLobbyPanel onlinePanel = BuildOnlinePanel(safe);

            var controller = new GameObject("MainMenuController").AddComponent<MainMenuController>();
            SetField(controller, "_title", title.gameObject);
            SetField(controller, "_mainPanel", main.gameObject);
            SetField(controller, "_playAiButton", playAi);
            SetField(controller, "_playLocalButton", playLocal);
            SetField(controller, "_playOnlineButton", playOnline);
            SetField(controller, "_onlinePanel", onlinePanel);
            SetField(controller, "_tutorialButton", tutorial);
            SetField(controller, "_howToPlayButton", howTo);
            SetField(controller, "_howToPlayPanel", howToPlayPanel);
            SetField(controller, "_creditsButton", credits);
            SetField(controller, "_creditsPanel", creditsPanel);
            SetField(controller, "_settingsButton", settingsButton);
            SetField(controller, "_settingsPanel", settingsPanel);
            SetField(controller, "_quitButton", quit);
            SetField(controller, "_setupPanel", setup.gameObject);
            SetField(controller, "_playerCountButtons", counts);
            SetField(controller, "_modeButtons", modes);
            SetField(controller, "_seatRows", seatRows);
            SetField(controller, "_nameInputs", nameInputs);
            SetField(controller, "_namePlaceholders", namePlaceholders);
            SetField(controller, "_botLabels", botLabels);
            SetField(controller, "_seatButtons", seatButtons);
            SetField(controller, "_presetButtons", presets);
            SetField(controller, "_difficultyButtons", difficulties);
            SetField(controller, "_needHumanMessage", needHuman.gameObject);
            SetField(controller, "_startButton", start);
            SetField(controller, "_backButton", back);
            SetField(controller, "_theme", Theme);

            Save(scene, SceneNames.MainMenu);
        }

        // ---------------------------------------------------------------- Mesa

        private static void BuildGame(GameSettings settings, CardView cardPrefab)
        {
            Scene scene = NewScene();
            settings = AssetDatabase.LoadAssetAtPath<GameSettings>(DefaultAssetsBuilder.GameSettingsPath);
            cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CardPrefabPath).GetComponent<CardView>();
            RectTransform safe = CreateCommon(settings, true);

            // Zona de mesa (también es la zona donde soltar cartas arrastradas).
            Image tableArea = CreateImage(safe, "TableArea", Color.white, Theme.TableSlot);
            Place(tableArea.rectTransform, Center, new Vector2(0f, 20f), new Vector2(1000f, 440f));
            Portrait(tableArea.rectTransform, Center, new Vector2(0f, 110f), new Vector2(1000f, 640f));
            RectTransform tableAnchor = Anchor(safe, "TableAnchor", new Vector2(0f, 20f));
            Portrait(tableAnchor, Center, new Vector2(0f, 110f), Vector2.zero);

            // Mazo (abajo a la izquierda)
            Vector2 deckPosition = new Vector2(-820f, -330f);
            RectTransform deckAnchor = Anchor(safe, "DeckAnchor", deckPosition);
            Image deckBack = CreateImage(safe, "DeckBack", Color.white);
            Place(deckBack.rectTransform, Center, deckPosition, new Vector2(126f, 180f));
            TextMeshProUGUI deckLabel = CreateText(safe, "DeckLabel", "game.deck", 28f, TextAlignmentOptions.Center, TextLight);
            Place(deckLabel.rectTransform, Center, deckPosition + new Vector2(0f, 115f), new Vector2(220f, 44f));
            TextMeshProUGUI deckCount = CreateText(safe, "DeckCount", null, 34f, TextAlignmentOptions.Center, TextLight);
            Place(deckCount.rectTransform, Center, deckPosition + new Vector2(0f, -118f), new Vector2(200f, 50f));
            // En vertical, a la izquierda de la mano propia.
            Vector2 portraitDeck = new Vector2(-430f, -500f);
            Portrait(deckAnchor, Center, portraitDeck, Vector2.zero);
            Portrait(deckBack.rectTransform, Center, portraitDeck, new Vector2(126f, 180f));
            Portrait(deckLabel.rectTransform, Center, portraitDeck + new Vector2(0f, 115f), new Vector2(220f, 44f));
            Portrait(deckCount.rectTransform, Center, portraitDeck + new Vector2(0f, -118f), new Vector2(200f, 50f));

            // Huecos de asiento: ancla de mano + ficha (nombre, baza, escobas, repartidor, turno)
            var handAnchors = new Object[4];
            var seatPanels = new Object[4];
            for (int slot = 0; slot < 4; slot++)
            {
                RectTransform handAnchor = Anchor(safe, $"HandAnchor_{SlotNames[slot]}", HandPositions[slot]);
                SeatPanelView seatPanel = BuildSeatPanel(safe, $"SeatPanel_{SlotNames[slot]}", SeatPanelPositions[slot]);
                Portrait(handAnchor, Center, PortraitHandPositions[slot], Vector2.zero);
                var panelRect = (RectTransform)seatPanel.transform;
                Portrait(panelRect, Center, PortraitSeatPanelPositions[slot], panelRect.sizeDelta);

                handAnchors[slot] = handAnchor;
                seatPanels[slot] = seatPanel;
            }

            // Capa de cartas (por encima de la mesa y por debajo del HUD)
            RectTransform cardLayer = CreateRect("CardLayer", safe);
            Stretch(cardLayer);

            // Marcador (arriba a la derecha)
            Image board = CreateImage(safe, "Scoreboard", Color.white, SmallPanelSprite);
            Place(board.rectTransform, new Vector2(1f, 1f), new Vector2(-240f, -200f), new Vector2(440f, 360f));
            TextMeshProUGUI target = BoardText(board.transform, "Target", -42f, 26f, TextLight);
            TextMeshProUGUI round = BoardText(board.transform, "Round", -78f, 26f, TextLight);
            TextMeshProUGUI turn = BoardText(board.transform, "Turn", -116f, 28f, Gold);
            // En vertical, barra de tres líneas a lo ancho junto al botón Menú: objetivo y ronda,
            // turno, y los bandos en fila (HorizontalLayoutGroup solo en vertical).
            var top = new Vector2(0.5f, 1f);
            Portrait(board.rectTransform, new Vector2(1f, 1f), new Vector2(-410f, -80f), new Vector2(820f, 160f));
            Portrait(target.rectTransform, top, new Vector2(-170f, -34f), new Vector2(420f, 36f), 24f);
            Portrait(round.rectTransform, top, new Vector2(230f, -34f), new Vector2(300f, 36f), 24f);
            Portrait(turn.rectTransform, top, new Vector2(0f, -74f), new Vector2(740f, 36f), 26f);
            RectTransform rows = CreateRect("ScoreRows", board.transform);
            Stretch(rows);
            var rowsLayout = rows.gameObject.AddComponent<HorizontalLayoutGroup>();
            rowsLayout.childAlignment = TextAnchor.MiddleCenter;
            // Los bandos visibles se reparten el ancho: con 2, filas anchas; con 4, estrechas.
            rowsLayout.spacing = 24f;
            rowsLayout.childControlWidth = true;
            rowsLayout.childForceExpandWidth = true;
            rowsLayout.childControlHeight = rowsLayout.childForceExpandHeight = false;
            rowsLayout.enabled = false;
            RectLayout rowsPortrait = RectLayout.From(rows);
            rowsPortrait.AnchorMin = rowsPortrait.AnchorMax = top;
            rowsPortrait.Pivot = Center;
            rowsPortrait.AnchoredPosition = new Vector2(0f, -118f);
            rowsPortrait.SizeDelta = new Vector2(760f, 44f);
            Portrait(rows, rowsPortrait, rowsLayout);

            var scoreRows = new Object[4];
            var scoreNames = new Object[4];
            var scoreValues = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                RectTransform row = CreateRect($"ScoreRow{i}", rows);
                Place(row, new Vector2(0.5f, 1f), new Vector2(0f, -170f - (i * 46f)), new Vector2(400f, 44f));
                Portrait(row, top, Vector2.zero, new Vector2(170f, 44f));
                TextMeshProUGUI rowName = CreateText(row, "Name", null, 28f, TextAlignmentOptions.Left, TextLight);
                Place(rowName.rectTransform, Center, new Vector2(-40f, 0f), new Vector2(320f, 44f));
                RectLayout namePortrait = RectLayout.From(rowName.rectTransform);
                namePortrait.AnchorMin = Vector2.zero;
                namePortrait.AnchorMax = Vector2.one;
                namePortrait.Pivot = Center;
                namePortrait.AnchoredPosition = new Vector2(-30f, 0f);
                namePortrait.SizeDelta = new Vector2(-60f, 0f);
                namePortrait.FontSize = 24f;
                Portrait(rowName.rectTransform, namePortrait);
                rowName.textWrappingMode = TextWrappingModes.NoWrap;
                rowName.overflowMode = TextOverflowModes.Ellipsis;
                TextMeshProUGUI rowScore = CreateText(row, "Score", null, 34f, TextAlignmentOptions.Right, Gold);
                Place(rowScore.rectTransform, Center, new Vector2(160f, 0f), new Vector2(80f, 44f));
                Portrait(rowScore.rectTransform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(56f, 44f), 30f);
                scoreRows[i] = row.gameObject;
                scoreNames[i] = rowName;
                scoreValues[i] = rowScore;
            }

            // Indicaciones y botones de jugada
            TextMeshProUGUI hint = CreateText(safe, "Hint", null, 30f, TextAlignmentOptions.Center, TextLight);
            Place(hint.rectTransform, Center, new Vector2(0f, -248f), new Vector2(1100f, 50f));
            Portrait(hint.rectTransform, Center, new Vector2(0f, -250f), new Vector2(1000f, 50f));
            TextMeshProUGUI sum = CreateText(safe, "Sum", null, 34f, TextAlignmentOptions.Center, Gold);
            Place(sum.rectTransform, Center, new Vector2(420f, -330f), new Vector2(240f, 56f));
            Portrait(sum.rectTransform, Center, new Vector2(400f, -500f), new Vector2(200f, 56f));
            Button undo = CreateButton(safe, "UndoButton", "game.undo", new Vector2(220f, 84f), 36f);
            Place((RectTransform)undo.transform, Center, new Vector2(580f, -470f), new Vector2(220f, 84f));
            LargeButton(undo, new Vector2(-80f, 10f));
            // En vertical, abajo a la derecha, a la altura del pulgar.
            Portrait((RectTransform)undo.transform, Center, new Vector2(150f, -800f), new Vector2(220f, 84f));
            Button play = CreateButton(safe, "PlayButton", "game.play", new Vector2(220f, 84f), 36f);
            Place((RectTransform)play.transform, Center, new Vector2(820f, -470f), new Vector2(220f, 84f));
            LargeButton(play, new Vector2(-30f, 10f));
            Portrait((RectTransform)play.transform, Center, new Vector2(390f, -800f), new Vector2(220f, 84f));
            MakePrimary(play);
            Button menu = CreateButton(safe, "MenuButton", "game.menu", new Vector2(180f, 70f), 32f);
            Place((RectTransform)menu.transform, new Vector2(0f, 1f), new Vector2(110f, -55f), new Vector2(180f, 70f));
            LargeButton(menu, new Vector2(12f, -6f));
            var menuButton = menu.gameObject.AddComponent<GameMenuButton>();

            // Aviso grande
            Image bannerBackground = CreateImage(safe, "Banner", Color.white, PanelSprite);
            Place(bannerBackground.rectTransform, Center, new Vector2(0f, 20f), new Vector2(1100f, 200f));
            Portrait(bannerBackground.rectTransform, Center, new Vector2(0f, 110f), new Vector2(1000f, 200f));
            CanvasGroup bannerGroup = bannerBackground.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;
            TextMeshProUGUI bannerText = CreateText(bannerBackground.transform, "Text", null, 90f, TextAlignmentOptions.Center, Gold);
            Stretch(bannerText.rectTransform, 36f);
            TitleStyle(bannerText);
            bannerText.enableAutoSizing = true;
            bannerText.fontSizeMin = 30f;
            bannerText.fontSizeMax = 90f;

            // HUD
            var hud = new GameObject("Hud").AddComponent<HudView>();
            SetField(hud, "_scoreRows", scoreRows);
            SetField(hud, "_scoreNames", scoreNames);
            SetField(hud, "_scoreValues", scoreValues);
            SetField(hud, "_target", target);
            SetField(hud, "_round", round);
            SetField(hud, "_turn", turn);
            SetField(hud, "_deckCount", deckCount);
            SetField(hud, "_deckBack", deckBack);
            SetField(hud, "_hint", hint);
            SetField(hud, "_sum", sum);
            SetField(hud, "_playButton", play);
            SetField(hud, "_undoButton", undo);
            SetField(hud, "_menuButton", menu);
            SetField(hud, "_bannerGroup", bannerGroup);
            SetField(hud, "_banner", bannerText);

            // Paneles superpuestos
            RoundSummaryPanel summary = BuildRoundSummary(safe);
            GameOverPanel gameOver = BuildGameOver(safe);
            PassScreenPanel passScreen = BuildPassScreen(safe);
            PausePanel pause = BuildPausePanel(safe);
            SetField(menuButton, "_pause", pause);
            TutorialPanel tutorialPanel = BuildTutorialPanel(safe);

            // Capa de partículas (escoba, siete de oros, confeti final); se pone delante al usarse.
            RectTransform effectsLayer = CreateRect("Effects", safe);
            Stretch(effectsLayer);
            var effects = effectsLayer.gameObject.AddComponent<UiParticles>();
            SetField(effects, "_sparkleSprite", KnobSprite);
            SetField(gameOver, "_effects", effects);

            // Mesa y controlador
            var table = new GameObject("Table").AddComponent<TablePresenter>();
            SetField(table, "_cardPrefab", cardPrefab);
            SetField(table, "_cardLayer", cardLayer);
            SetField(table, "_handAnchors", handAnchors);
            SetField(table, "_seatPanels", seatPanels);
            SetField(table, "_tableAnchor", tableAnchor);
            SetField(table, "_tableDropZone", tableArea.rectTransform);
            SetField(table, "_deckAnchor", deckAnchor);
            SetField(table, "_hud", hud);
            SetField(table, "_effects", effects);
            SetField(table, "_orientation", safe.GetComponentInParent<ScreenOrientationWatcher>());

            var controller = new GameObject("GameController").AddComponent<GameController>();
            SetField(controller, "_table", table);
            SetField(controller, "_roundSummary", summary);
            SetField(controller, "_gameOver", gameOver);
            SetField(controller, "_passScreen", passScreen);
            SetField(controller, "_tutorialPanel", tutorialPanel);

            Save(scene, SceneNames.Game);
        }

        /// <summary>Cuadro de mensajes del tutorial, en la columna izquierda (libre con 2 jugadores).</summary>
        private static TutorialPanel BuildTutorialPanel(RectTransform parent)
        {
            RectTransform root = CreateRect("TutorialPanel", parent);
            Stretch(root);

            Image content = CreateImage(root, "Content", Color.white, PanelSprite);
            Place(content.rectTransform, Center, new Vector2(-735f, 75f), new Vector2(440f, 560f));
            // En vertical, franja arriba a lo ancho (encima del rival, que en el tutorial es uno solo):
            // texto a la izquierda y botones a la derecha. Deja ver mesa, mano y botones de jugada.
            var top = new Vector2(0.5f, 1f);
            Portrait(content.rectTransform, top, new Vector2(0f, -185f), new Vector2(1080f, 360f));

            TextMeshProUGUI progress = CreateText(content.transform, "Progress", "tutorial.progress", 26f, TextAlignmentOptions.Center, Gold);
            Place(progress.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(340f, 40f));
            Portrait(progress.rectTransform, top, new Vector2(-160f, -48f), new Vector2(660f, 40f));
            TextMeshProUGUI body = CreateText(content.transform, "Body", "tutorial.intro", 30f, TextAlignmentOptions.TopLeft, TextLight);
            Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(340f, 250f));
            Portrait(body.rectTransform, top, new Vector2(-160f, -190f), new Vector2(680f, 230f));
            AutoSize(body, 20f, 30f);

            Button next = CreateButton(content.transform, "NextButton", "tutorial.next", new Vector2(340f, 76f), 32f);
            Place((RectTransform)next.transform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(340f, 76f));
            Portrait((RectTransform)next.transform, top, new Vector2(355f, -120f), new Vector2(270f, 76f));
            MakePrimary(next);
            Button exit = CreateButton(content.transform, "ExitButton", "tutorial.exit", new Vector2(340f, 64f), 26f);
            Place((RectTransform)exit.transform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(340f, 64f));
            Portrait((RectTransform)exit.transform, top, new Vector2(355f, -225f), new Vector2(270f, 64f));

            // Aviso al tocar una carta no permitida (sobre el texto del paso).
            Image notice = CreateImage(content.transform, "Notice", Color.white, Theme.ButtonPrimary);
            Place(notice.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 232f), new Vector2(380f, 60f));
            Portrait(notice.rectTransform, new Vector2(0.5f, 0f), new Vector2(-160f, 50f), new Vector2(680f, 60f));
            TextMeshProUGUI noticeText = CreateText(notice.transform, "Text", "tutorial.blocked", 24f, TextAlignmentOptions.Center, TextDark);
            Stretch(noticeText.rectTransform, 8f);
            AutoSize(noticeText, 16f, 24f);
            notice.gameObject.SetActive(false);

            var panel = root.gameObject.AddComponent<TutorialPanel>();
            SetField(panel, "_content", content.gameObject);
            SetField(panel, "_progress", progress.GetComponent<LocalizedText>());
            SetField(panel, "_body", body.GetComponent<LocalizedText>());
            SetField(panel, "_notice", notice.gameObject);
            SetField(panel, "_nextButton", next);
            SetField(panel, "_nextLabel", next.GetComponentInChildren<LocalizedText>());
            SetField(panel, "_exitButton", exit);
            return panel;
        }

        private static SeatPanelView BuildSeatPanel(RectTransform parent, string name, Vector2 position)
        {
            Image highlight = CreateImage(parent, name, Gold, Theme.Frame);
            Place(highlight.rectTransform, Center, position, new Vector2(272f, 162f));
            Image background = CreateImage(highlight.transform, "Background", Color.white, SmallPanelSprite);
            Stretch(background.rectTransform, 9f);

            TextMeshProUGUI playerName = CreateText(highlight.transform, "Name", null, 30f, TextAlignmentOptions.Left, TextLight);
            Place(playerName.rectTransform, new Vector2(0.5f, 1f), new Vector2(-22f, -46f), new Vector2(160f, 40f));
            playerName.textWrappingMode = TextWrappingModes.NoWrap;
            playerName.overflowMode = TextOverflowModes.Ellipsis;

            Image dealer = CreateImage(highlight.transform, "DealerBadge", Color.white, Theme.ButtonPrimary);
            Place(dealer.rectTransform, new Vector2(1f, 1f), new Vector2(-50f, -46f), new Vector2(76f, 34f));
            TextMeshProUGUI dealerLabel = CreateText(dealer.transform, "Label", "game.dealer", 18f, TextAlignmentOptions.Center, TextDark);
            Stretch(dealerLabel.rectTransform, 4f);
            dealerLabel.rectTransform.offsetMin += new Vector2(0f, 4f);
            dealerLabel.font = Theme.ButtonFont;
            dealerLabel.enableAutoSizing = true;
            dealerLabel.fontSizeMin = 10f;
            dealerLabel.fontSizeMax = 20f;

            Image pileBack = CreateImage(highlight.transform, "PileBack", Color.white);
            Place(pileBack.rectTransform, new Vector2(0f, 0f), new Vector2(62f, 62f), new Vector2(42f, 60f));
            pileBack.preserveAspect = true;
            TextMeshProUGUI pileCount = CreateText(highlight.transform, "PileCount", null, 26f, TextAlignmentOptions.Left, TextLight);
            Place(pileCount.rectTransform, new Vector2(0f, 0f), new Vector2(165f, 80f), new Vector2(140f, 34f));
            TextMeshProUGUI escobas = CreateText(highlight.transform, "Escobas", null, 26f, TextAlignmentOptions.Left, Gold);
            Place(escobas.rectTransform, new Vector2(0f, 0f), new Vector2(165f, 46f), new Vector2(140f, 34f));

            var panel = highlight.gameObject.AddComponent<SeatPanelView>();
            SetField(panel, "_name", playerName);
            SetField(panel, "_pileBack", pileBack);
            SetField(panel, "_pileCount", pileCount);
            SetField(panel, "_escobas", escobas);
            SetField(panel, "_dealerBadge", dealer.gameObject);
            SetField(panel, "_turnHighlight", highlight);
            highlight.enabled = false;
            return panel;
        }

        private static RoundSummaryPanel BuildRoundSummary(RectTransform parent)
        {
            Image overlay = CreateImage(parent, "RoundSummary", OverlayColor, null, true);
            Stretch(overlay.rectTransform);
            Image panel = CreateImage(overlay.transform, "Panel", Color.white, PanelSprite);
            Place(panel.rectTransform, Center, Vector2.zero, new Vector2(1440f, 860f));
            // En vertical: panel más estrecho y alto, conceptos a la izquierda y columnas estrechas
            // (RoundSummaryPanel las centra con la separación vertical).
            var top = new Vector2(0.5f, 1f);
            Portrait(panel.rectTransform, Center, Vector2.zero, new Vector2(1000f, 900f));

            TextMeshProUGUI title = CreateText(panel.transform, "Title", null, 60f, TextAlignmentOptions.Center, Gold);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(1200f, 80f));
            Portrait(title.rectTransform, top, new Vector2(0f, -66f), new Vector2(880f, 80f), 54f);
            TitleStyle(title);
            AddDivider(title);

            TextMeshProUGUI labels = CreateText(panel.transform, "Labels", null, 36f, TextAlignmentOptions.TopLeft, TextLight);
            Place(labels.rectTransform, new Vector2(0.5f, 1f), new Vector2(-400f, -470f), new Vector2(540f, 580f));
            Portrait(labels.rectTransform, top, new Vector2(-310f, -510f), new Vector2(320f, 600f), 30f);
            labels.lineSpacing = 10f;

            var headers = new Object[4];
            var columns = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                TextMeshProUGUI header = CreateText(panel.transform, $"Header{i}", null, 30f, TextAlignmentOptions.Center, Gold);
                Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(285f, -140f), new Vector2(185f, 70f));
                header.enableAutoSizing = true;
                header.fontSizeMin = 18f;
                header.fontSizeMax = 30f;
                Portrait(header.rectTransform, top, new Vector2(200f, -160f), new Vector2(118f, 90f));
                TextMeshProUGUI column = CreateText(panel.transform, $"Column{i}", null, 36f, TextAlignmentOptions.Top, TextLight);
                Place(column.rectTransform, new Vector2(0.5f, 1f), new Vector2(285f, -470f), new Vector2(185f, 580f));
                Portrait(column.rectTransform, top, new Vector2(200f, -510f), new Vector2(118f, 600f), 30f);
                column.lineSpacing = 10f;
                headers[i] = header;
                columns[i] = column;
            }

            Button next = CreateButton(panel.transform, "NextButton", "summary.next", new Vector2(420f, 90f));
            Place((RectTransform)next.transform, new Vector2(0.5f, 0f), new Vector2(0f, 75f), new Vector2(420f, 90f));
            MakePrimary(next);

            CanvasGroup summaryGroup = overlay.gameObject.AddComponent<CanvasGroup>();
            var summary = overlay.gameObject.AddComponent<RoundSummaryPanel>();
            SetField(summary, "_panel", panel.rectTransform);
            SetField(summary, "_group", summaryGroup);
            SetField(summary, "_title", title);
            SetField(summary, "_labels", labels);
            SetField(summary, "_headers", headers);
            SetField(summary, "_columns", columns);
            SetField(summary, "_nextButton", next);
            SetField(summary, "_orientation", parent.GetComponentInParent<ScreenOrientationWatcher>());
            overlay.gameObject.SetActive(false);
            return summary;
        }

        private static GameOverPanel BuildGameOver(RectTransform parent)
        {
            Image overlay = CreateImage(parent, "GameOver", OverlayColor, null, true);
            Stretch(overlay.rectTransform);
            Image panel = CreateImage(overlay.transform, "Panel", Color.white, PanelSprite);
            Place(panel.rectTransform, Center, Vector2.zero, new Vector2(1000f, 680f));

            TextMeshProUGUI title = CreateText(panel.transform, "Title", null, 76f, TextAlignmentOptions.Center, Gold);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(920f, 120f));
            TitleStyle(title);
            AddDivider(title);
            title.enableAutoSizing = true;
            title.fontSizeMin = 40f;
            title.fontSizeMax = 76f;
            TextMeshProUGUI scores = CreateText(panel.transform, "Scores", null, 40f, TextAlignmentOptions.Center, TextLight);
            Place(scores.rectTransform, Center, new Vector2(0f, 20f), new Vector2(900f, 260f));

            Button menu = CreateButton(panel.transform, "MenuButton", "gameover.main_menu", new Vector2(340f, 90f));
            Place((RectTransform)menu.transform, new Vector2(0.5f, 0f), new Vector2(-200f, 80f), new Vector2(340f, 90f));
            Button rematch = CreateButton(panel.transform, "RematchButton", "gameover.rematch", new Vector2(340f, 90f));
            Place((RectTransform)rematch.transform, new Vector2(0.5f, 0f), new Vector2(200f, 80f), new Vector2(340f, 90f));
            MakePrimary(rematch);

            var gameOver = overlay.gameObject.AddComponent<GameOverPanel>();
            SetField(gameOver, "_title", title);
            SetField(gameOver, "_scores", scores);
            SetField(gameOver, "_rematchButton", rematch);
            SetField(gameOver, "_menuButton", menu);
            overlay.gameObject.SetActive(false);
            return gameOver;
        }

        private static PassScreenPanel BuildPassScreen(RectTransform parent)
        {
            // Opaco: no debe dejar ver ninguna carta mientras se pasa el dispositivo.
            Image overlay = CreateImage(parent, "PassScreen", FeltColor, null, true);
            Stretch(overlay.rectTransform);
            Image card = CreateImage(overlay.transform, "Panel", Color.white, PanelSprite);
            Place(card.rectTransform, Center, new Vector2(0f, 30f), new Vector2(1700f, 660f));
            Portrait(card.rectTransform, Center, new Vector2(0f, 30f), new Vector2(1000f, 900f));

            TextMeshProUGUI title = CreateText(overlay.transform, "Title", null, 72f, TextAlignmentOptions.Center, Gold);
            Place(title.rectTransform, Center, new Vector2(0f, 210f), new Vector2(1560f, 120f));
            Portrait(title.rectTransform, Center, new Vector2(0f, 300f), new Vector2(900f, 180f));
            TitleStyle(title);
            title.enableAutoSizing = true;
            title.fontSizeMin = 36f;
            title.fontSizeMax = 72f;

            TextMeshProUGUI lastPlay = CreateText(overlay.transform, "LastPlay", null, 40f, TextAlignmentOptions.Center, TextLight);
            Place(lastPlay.rectTransform, Center, new Vector2(0f, 60f), new Vector2(1500f, 120f));
            Portrait(lastPlay.rectTransform, Center, new Vector2(0f, 90f), new Vector2(900f, 200f));

            TextMeshProUGUI hint = CreateText(overlay.transform, "Hint", "pass.hint", 30f, TextAlignmentOptions.Center, TextLight);
            Place(hint.rectTransform, Center, new Vector2(0f, -40f), new Vector2(1200f, 50f));
            Portrait(hint.rectTransform, Center, new Vector2(0f, -70f), new Vector2(900f, 90f));

            Button confirm = CreateButton(overlay.transform, "ConfirmButton", "pass.confirm", new Vector2(760f, 110f), 40f);
            Place((RectTransform)confirm.transform, Center, new Vector2(0f, -200f), new Vector2(760f, 110f));
            Portrait((RectTransform)confirm.transform, Center, new Vector2(0f, -260f), new Vector2(760f, 110f));
            MakePrimary(confirm);

            var pass = overlay.gameObject.AddComponent<PassScreenPanel>();
            SetField(pass, "_title", title);
            SetField(pass, "_lastPlay", lastPlay);
            SetField(pass, "_confirmButton", confirm);
            SetField(pass, "_confirmLabel", confirm.GetComponentInChildren<LocalizedText>());
            overlay.gameObject.SetActive(false);
            return pass;
        }

        private static PausePanel BuildPausePanel(RectTransform parent)
        {
            Image overlay = CreateImage(parent, "Pause", OverlayColor, null, true);
            Stretch(overlay.rectTransform);

            Image content = CreateImage(overlay.transform, "Content", Color.white, PanelSprite, true);
            Place(content.rectTransform, Center, Vector2.zero, new Vector2(900f, 800f));
            PanelTitle(content.rectTransform, "pause.title", 64f, new Vector2(0f, -80f), new Vector2(800f, 90f));

            Button resume = CreateButton(content.transform, "ResumeButton", "pause.resume", new Vector2(560f, 96f));
            Place((RectTransform)resume.transform, Center, new Vector2(0f, 175f), new Vector2(560f, 96f));
            MakePrimary(resume);
            Button howTo = CreateButton(content.transform, "HowToPlayButton", "menu.how_to_play", new Vector2(560f, 96f));
            Place((RectTransform)howTo.transform, Center, new Vector2(0f, 60f), new Vector2(560f, 96f));
            Button settings = CreateButton(content.transform, "SettingsButton", "menu.settings", new Vector2(560f, 96f));
            Place((RectTransform)settings.transform, Center, new Vector2(0f, -55f), new Vector2(560f, 96f));
            Button quit = CreateButton(content.transform, "QuitButton", "pause.quit", new Vector2(560f, 96f));
            Place((RectTransform)quit.transform, Center, new Vector2(0f, -170f), new Vector2(560f, 96f));

            TextMeshProUGUI warning = CreateText(content.transform, "Warning", "pause.quit_warning", 28f, TextAlignmentOptions.Center, TextLight);
            Place(warning.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(800f, 50f));

            SettingsPanel settingsPanel = BuildSettingsPanel((RectTransform)overlay.transform);
            HowToPlayPanel howToPlayPanel = BuildHowToPlayPanel((RectTransform)overlay.transform);

            var pause = overlay.gameObject.AddComponent<PausePanel>();
            SetField(pause, "_content", content.gameObject);
            SetField(pause, "_resumeButton", resume);
            SetField(pause, "_settingsButton", settings);
            SetField(pause, "_quitButton", quit);
            SetField(pause, "_settings", settingsPanel);
            SetField(pause, "_howToPlayButton", howTo);
            SetField(pause, "_howToPlay", howToPlayPanel);
            overlay.gameObject.SetActive(false);
            return pause;
        }

        /// <summary>Panel de Ajustes (idioma, volúmenes, velocidad, pantalla completa). Se crea oculto.</summary>
        private static SettingsPanel BuildSettingsPanel(RectTransform parent)
        {
            Image background = CreateImage(parent, "SettingsPanel", Color.white, PanelSprite, true);
            RectTransform panel = background.rectTransform;
            Place(panel, Center, Vector2.zero, new Vector2(1300f, 1000f));
            TextMeshProUGUI settingsTitle = PanelTitle(panel, "menu.settings", 60f, new Vector2(0f, -60f), new Vector2(1000f, 80f));
            PortraitMove(settingsTitle.rectTransform, new Vector2(0f, -60f), new Vector2(900f, 80f));

            const float labelX = -380f;
            const float controlX = 200f;
            const float controlWidth = 700f;

            SettingsLabel(panel, "LanguageLabel", "menu.language", labelX, -165f);
            Button[] languages = ButtonRow(panel, "Language", new[] { (string)null, null, null }, new Vector2(controlX, -165f), new Vector2(220f, 80f), 20f);

            SettingsLabel(panel, "MusicLabel", "settings.music", labelX, -262f);
            Slider music = CreateSlider(panel, "MusicSlider", new Vector2(controlWidth, 40f));
            Place((RectTransform)music.transform, new Vector2(0.5f, 1f), new Vector2(controlX, -262f), new Vector2(controlWidth, 40f));

            SettingsLabel(panel, "SfxLabel", "settings.sfx", labelX, -352f);
            Slider sfx = CreateSlider(panel, "SfxSlider", new Vector2(controlWidth, 40f));
            Place((RectTransform)sfx.transform, new Vector2(0.5f, 1f), new Vector2(controlX, -352f), new Vector2(controlWidth, 40f));

            SettingsLabel(panel, "SpeedLabel", "settings.speed", labelX, -450f);
            Button[] speeds = ButtonRow(panel, "Speed", new[] { "settings.speed.slow", "settings.speed.normal", "settings.speed.fast" },
                new Vector2(controlX, -450f), new Vector2(220f, 80f), 20f);

            Button highContrast = ToggleRow(panel, "HighContrast", "settings.high_contrast", labelX, controlX, -547f, controlWidth);
            Button largeUi = ToggleRow(panel, "LargeUi", "settings.large_ui", labelX, controlX, -644f, controlWidth);

            Button hideNames = ToggleRow(panel, "HideNames", "settings.hide_names", labelX, controlX, -838f, controlWidth);

            RectTransform fullscreenRow = CreateRect("FullscreenRow", panel);
            Place(fullscreenRow, new Vector2(0.5f, 1f), new Vector2(0f, -741f), new Vector2(1200f, 90f));
            TextMeshProUGUI fullscreenText = CreateText(fullscreenRow, "Label", "settings.fullscreen", 36f, TextAlignmentOptions.Left, TextLight);
            Place(fullscreenText.rectTransform, Center, new Vector2(labelX, 0f), new Vector2(440f, 80f));
            AutoSize(fullscreenText, 22f, 36f);
            Button fullscreen = CreateButton(fullscreenRow, "FullscreenButton", "settings.off", new Vector2(controlWidth, 80f), 34f);
            Place((RectTransform)fullscreen.transform, Center, new Vector2(controlX, 0f), new Vector2(controlWidth, 80f));

            Button close = CreateButton(panel, "CloseButton", "common.back", new Vector2(360f, 90f));
            Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(360f, 90f));
            MakePrimary(close);

            // En vertical, cada etiqueta encima de su control, en una columna.
            PortraitMove(panel, Vector2.zero, new Vector2(1000f, 1560f));
            var labelSize = new Vector2(700f, 60f);
            PortraitMove(panel, "LanguageLabel", new Vector2(0f, -150f), labelSize);
            PortraitRow(languages, -controlX, -220f);
            PortraitMove(panel, "MusicLabel", new Vector2(0f, -310f), labelSize);
            PortraitMove((RectTransform)music.transform, new Vector2(0f, -370f));
            PortraitMove(panel, "SfxLabel", new Vector2(0f, -450f), labelSize);
            PortraitMove((RectTransform)sfx.transform, new Vector2(0f, -510f));
            PortraitMove(panel, "SpeedLabel", new Vector2(0f, -590f), labelSize);
            PortraitRow(speeds, -controlX, -660f);
            PortraitMove(panel, "HighContrastLabel", new Vector2(0f, -750f), labelSize);
            PortraitMove((RectTransform)highContrast.transform, new Vector2(0f, -820f));
            PortraitMove(panel, "LargeUiLabel", new Vector2(0f, -910f), labelSize);
            PortraitMove((RectTransform)largeUi.transform, new Vector2(0f, -980f));
            PortraitMove(fullscreenRow, new Vector2(0f, -1105f), new Vector2(1000f, 160f));
            PortraitMove(fullscreenText.rectTransform, new Vector2(0f, 40f), labelSize);
            PortraitMove((RectTransform)fullscreen.transform, new Vector2(0f, -35f));
            PortraitMove(panel, "HideNamesLabel", new Vector2(0f, -1230f), labelSize);
            PortraitMove((RectTransform)hideNames.transform, new Vector2(0f, -1300f));

            var settingsPanel = background.gameObject.AddComponent<SettingsPanel>();
            SetField(settingsPanel, "_highContrastButton", highContrast);
            SetField(settingsPanel, "_highContrastLabel", highContrast.GetComponentInChildren<LocalizedText>());
            SetField(settingsPanel, "_largeUiButton", largeUi);
            SetField(settingsPanel, "_largeUiLabel", largeUi.GetComponentInChildren<LocalizedText>());
            SetField(settingsPanel, "_languageButtons", languages);
            SetField(settingsPanel, "_musicSlider", music);
            SetField(settingsPanel, "_sfxSlider", sfx);
            SetField(settingsPanel, "_speedButtons", speeds);
            SetField(settingsPanel, "_hideNamesButton", hideNames);
            SetField(settingsPanel, "_hideNamesLabel", hideNames.GetComponentInChildren<LocalizedText>());
            SetField(settingsPanel, "_fullscreenRow", fullscreenRow.gameObject);
            SetField(settingsPanel, "_fullscreenButton", fullscreen);
            SetField(settingsPanel, "_fullscreenLabel", fullscreen.GetComponentInChildren<LocalizedText>());
            SetField(settingsPanel, "_closeButton", close);
            SetField(settingsPanel, "_theme", Theme);
            background.gameObject.SetActive(false);
            return settingsPanel;
        }

        /// <summary>Panel "Cómo se juega": título, texto, ejemplo con cartas y navegación. Se crea oculto.</summary>
        private static HowToPlayPanel BuildHowToPlayPanel(RectTransform parent)
        {
            Image background = CreateImage(parent, "HowToPlayPanel", Color.white, PanelSprite, true);
            RectTransform panel = background.rectTransform;
            Place(panel, Center, Vector2.zero, new Vector2(1640f, 980f));
            // En vertical: texto arriba, ejemplo de cartas en medio (HowToPlayPanel encoge las cartas
            // al ancho del ejemplo) y navegación abajo en dos filas.
            PortraitMove(panel, Vector2.zero, new Vector2(1000f, 1500f));

            TextMeshProUGUI title = PanelTitle(panel, "howto.goal.title", 58f, new Vector2(0f, -65f), new Vector2(1400f, 80f));
            PortraitMove(title.rectTransform, new Vector2(0f, -65f), new Vector2(900f, 80f), 50f);
            TextMeshProUGUI body = CreateText(panel, "Body", "howto.goal.body", 36f, TextAlignmentOptions.Top, TextLight);
            Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -235f), new Vector2(1440f, 230f));
            PortraitMove(body.rectTransform, new Vector2(0f, -320f), new Vector2(900f, 400f));
            AutoSize(body, 24f, 36f);

            // El ejemplo se estira a lo ancho del panel (con margen) para que sus cartas quepan.
            RectTransform example = CreateRect("Example", panel);
            Place(example, Center, new Vector2(0f, -70f), new Vector2(1400f, 300f));
            example.anchorMin = new Vector2(0f, 0.5f);
            example.anchorMax = new Vector2(1f, 0.5f);
            example.sizeDelta = new Vector2(-240f, 300f);
            PortraitMove(example, new Vector2(0f, -80f));
            var slots = new Object[6];
            for (int i = 0; i < slots.Length; i++)
            {
                Image slot = CreateImage(example, $"Card{i}", Color.white);
                Place(slot.rectTransform, Center, Vector2.zero, new Vector2(154f, 220f));
                slot.preserveAspect = true;
                slots[i] = slot;
            }

            TextMeshProUGUI playedLabel = CreateText(example, "PlayedLabel", "howto.your_card", 30f, TextAlignmentOptions.Center, Gold);
            Place(playedLabel.rectTransform, Center, new Vector2(-200f, 145f), new Vector2(360f, 44f));
            TextMeshProUGUI tableLabel = CreateText(example, "TableLabel", "howto.on_table", 30f, TextAlignmentOptions.Center, Gold);
            Place(tableLabel.rectTransform, Center, new Vector2(200f, 145f), new Vector2(360f, 44f));

            TextMeshProUGUI caption = CreateText(panel, "Caption", "howto.goal.caption", 34f, TextAlignmentOptions.Center, Gold);
            Place(caption.rectTransform, Center, new Vector2(0f, -275f), new Vector2(1440f, 70f));
            PortraitMove(caption.rectTransform, new Vector2(0f, -330f), new Vector2(900f, 140f));
            AutoSize(caption, 22f, 34f);

            TextMeshProUGUI page = CreateText(panel, "Page", "howto.page", 28f, TextAlignmentOptions.Center, TextLight);
            Place(page.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 85f), new Vector2(240f, 50f));

            Button previous = CreateButton(panel, "PreviousButton", "howto.previous", new Vector2(320f, 96f));
            Place((RectTransform)previous.transform, new Vector2(0.5f, 0f), new Vector2(-560f, 85f), new Vector2(320f, 96f));
            Button close = CreateButton(panel, "CloseButton", "common.back", new Vector2(320f, 96f));
            Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(-200f, 85f), new Vector2(320f, 96f));
            Button next = CreateButton(panel, "NextButton", "howto.next", new Vector2(320f, 96f));
            Place((RectTransform)next.transform, new Vector2(0.5f, 0f), new Vector2(560f, 85f), new Vector2(320f, 96f));
            MakePrimary(next);
            Place(page.rectTransform, new Vector2(0.5f, 0f), new Vector2(180f, 85f), new Vector2(240f, 50f));
            PortraitMove((RectTransform)previous.transform, new Vector2(-220f, 200f));
            PortraitMove((RectTransform)next.transform, new Vector2(220f, 200f));
            PortraitMove((RectTransform)close.transform, new Vector2(-220f, 85f));
            PortraitMove(page.rectTransform, new Vector2(220f, 85f));

            var howTo = background.gameObject.AddComponent<HowToPlayPanel>();
            SetField(howTo, "_title", title.GetComponent<LocalizedText>());
            SetField(howTo, "_body", body.GetComponent<LocalizedText>());
            SetField(howTo, "_caption", caption.GetComponent<LocalizedText>());
            SetField(howTo, "_pageLabel", page.GetComponent<LocalizedText>());
            SetField(howTo, "_exampleArea", example);
            SetField(howTo, "_cardSlots", slots);
            SetField(howTo, "_playedLabel", playedLabel.rectTransform);
            SetField(howTo, "_tableLabel", tableLabel.rectTransform);
            SetField(howTo, "_previousButton", previous);
            SetField(howTo, "_nextButton", next);
            SetField(howTo, "_closeButton", close);
            background.gameObject.SetActive(false);
            return howTo;
        }

        /// <summary>Panel de créditos (texto <c>credits.body</c>). Se crea oculto.</summary>
        /// <summary>
        /// Panel "Jugar online": entrada (nombre, crear sala, unirse con código) y sala de espera. El
        /// estado (conectando, errores) es común a ambas vistas.
        /// </summary>
        private static OnlineLobbyPanel BuildOnlinePanel(RectTransform parent)
        {
            Image background = CreateImage(parent, "OnlinePanel", Color.white, PanelSprite, true);
            RectTransform panel = background.rectTransform;
            Place(panel, Center, Vector2.zero, new Vector2(1640f, 960f));
            // En vertical, entrada en una columna: nombre y partida rápida, crear, unirse y salas.
            PortraitMove(panel, Vector2.zero, new Vector2(1000f, 1840f));
            TextMeshProUGUI onlineTitle = PanelTitle(panel, "online.title", 60f, new Vector2(0f, -50f), new Vector2(1200f, 76f));
            PortraitMove(onlineTitle.rectTransform, new Vector2(0f, -50f), new Vector2(900f, 76f));
            TextMeshProUGUI status = CreateText(panel, "Status", "online.connecting", 32f, TextAlignmentOptions.Center, Gold);
            Place(status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(1500f, 48f));
            PortraitMove(status.rectTransform, new Vector2(0f, -112f), new Vector2(900f, 48f));

            // Entrada
            RectTransform entry = CreateRect("EntryView", panel);
            Stretch(entry, 0f);

            Label(entry, "NameLabel", "online.name", 34f, new Vector2(-360f, -175f), new Vector2(380f, 56f), TextLight);
            TMP_InputField nameInput = CreateInputField(entry, "NameInput", "online.name_placeholder", new Vector2(420f, 64f), 32f);
            Place((RectTransform)nameInput.transform, new Vector2(0.5f, 1f), new Vector2(40f, -175f), new Vector2(420f, 64f));

            Button quick = CreateButton(entry, "QuickButton", "online.quick", new Vector2(360f, 70f), 32f);
            Place((RectTransform)quick.transform, new Vector2(0.5f, 1f), new Vector2(600f, -175f), new Vector2(360f, 70f));
            MakePrimary(quick);
            PortraitMove(entry, "NameLabel", new Vector2(0f, -180f), new Vector2(700f, 50f));
            PortraitMove((RectTransform)nameInput.transform, new Vector2(0f, -245f), new Vector2(700f, 64f));
            PortraitMove((RectTransform)quick.transform, new Vector2(0f, -330f), new Vector2(700f, 76f));

            const float leftX = -400f;
            Label(entry, "CreateTitle", "online.create_title", 42f, new Vector2(leftX, -265f), new Vector2(700f, 56f), Gold);
            Button[] counts = ButtonRow(entry, "PlayerCount", new[] { (string)null, null, null }, new Vector2(leftX, -345f), new Vector2(150f, 76f), 20f);
            for (int i = 0; i < counts.Length; i++)
            {
                counts[i].GetComponentInChildren<TMP_Text>().text = (i + 2).ToString();
            }

            Button[] modes = ButtonRow(entry, "Mode", new[] { "setup.mode.individual", "setup.mode.teams" }, new Vector2(leftX, -430f), new Vector2(300f, 76f), 30f);
            PortraitMove(entry, "CreateTitle", new Vector2(0f, -420f));
            PortraitRow(counts, -leftX, -490f);
            PortraitRow(modes, -leftX, -575f);
            var presets = new Object[3];
            string[] presetKeys = { "setup.preset.classic21", "setup.preset.quick15", "setup.preset.long31" };
            for (int i = 0; i < presets.Length; i++)
            {
                Button preset = CreateButton(entry, $"Preset{i}", presetKeys[i], new Vector2(560f, 70f), 32f);
                Place((RectTransform)preset.transform, new Vector2(0.5f, 1f), new Vector2(leftX, -515f - (i * 80f)), new Vector2(560f, 70f));
                PortraitMove((RectTransform)preset.transform, new Vector2(0f, -660f - (i * 80f)));
                presets[i] = preset;
            }

            Button create = CreateButton(entry, "CreateButton", "online.create", new Vector2(420f, 90f));
            Place((RectTransform)create.transform, new Vector2(0.5f, 1f), new Vector2(leftX, -775f), new Vector2(420f, 90f));
            PortraitMove((RectTransform)create.transform, new Vector2(0f, -915f));
            MakePrimary(create);

            const float rightX = 480f;
            Label(entry, "JoinTitle", "online.join_title", 42f, new Vector2(rightX, -265f), new Vector2(700f, 56f), Gold);
            TMP_InputField codeInput = CreateInputField(entry, "CodeInput", "online.code_placeholder", new Vector2(520f, 76f), 38f);
            Place((RectTransform)codeInput.transform, new Vector2(0.5f, 1f), new Vector2(rightX, -350f), new Vector2(520f, 76f));
            codeInput.characterLimit = 9;
            Button join = CreateButton(entry, "JoinButton", "online.join", new Vector2(420f, 80f));
            Place((RectTransform)join.transform, new Vector2(0.5f, 1f), new Vector2(rightX, -438f), new Vector2(420f, 80f));
            MakePrimary(join);
            PortraitMove(entry, "JoinTitle", new Vector2(0f, -1010f));
            PortraitMove((RectTransform)codeInput.transform, new Vector2(0f, -1085f));
            PortraitMove((RectTransform)join.transform, new Vector2(0f, -1170f));

            // Salas abiertas: hasta 4 filas (anfitrión, tipo de partida y botón Unirse).
            Label(entry, "RoomsTitle", "online.rooms.title", 34f, new Vector2(rightX, -520f), new Vector2(620f, 48f), Gold);
            const int roomRowCount = 4;
            var roomRows = new Object[roomRowCount];
            var roomRowTexts = new Object[roomRowCount];
            var roomRowButtons = new Object[roomRowCount];
            for (int i = 0; i < roomRowCount; i++)
            {
                Image rowBackground = CreateImage(entry, $"RoomRow{i}", Color.white, Theme.TableSlot);
                Place(rowBackground.rectTransform, new Vector2(0.5f, 1f), new Vector2(rightX, -595f - (i * 74f)), new Vector2(620f, 66f));
                PortraitMove(rowBackground.rectTransform, new Vector2(0f, -1325f - (i * 74f)), new Vector2(900f, 66f));
                TextMeshProUGUI rowText = CreateText(rowBackground.transform, "Text", null, 26f, TextAlignmentOptions.Left, TextLight);
                Place(rowText.rectTransform, new Vector2(0f, 0.5f), new Vector2(230f, 0f), new Vector2(440f, 62f));
                AutoSize(rowText, 15f, 26f);
                Button rowJoin = CreateButton(rowBackground.transform, "JoinRowButton", "online.join", new Vector2(150f, 52f), 28f);
                Place((RectTransform)rowJoin.transform, new Vector2(1f, 0.5f), new Vector2(-83f, 0f), new Vector2(150f, 52f));
                MakePrimary(rowJoin);
                roomRows[i] = rowBackground.gameObject;
                roomRowTexts[i] = rowText;
                roomRowButtons[i] = rowJoin;
            }

            TextMeshProUGUI roomsMessage = CreateText(entry, "RoomsMessage", "online.rooms.searching", 28f, TextAlignmentOptions.Center, TextLight);
            Place(roomsMessage.rectTransform, new Vector2(0.5f, 1f), new Vector2(rightX, -640f), new Vector2(600f, 120f));
            PortraitMove(entry, "RoomsTitle", new Vector2(0f, -1255f));
            PortraitMove(roomsMessage.rectTransform, new Vector2(0f, -1370f), new Vector2(880f, 120f));

            Button back = CreateButton(entry, "BackButton", "common.back", new Vector2(320f, 80f));
            Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(320f, 80f));
            PortraitMove((RectTransform)back.transform, new Vector2(0f, 85f));

            // Sala de espera
            RectTransform room = CreateRect("RoomView", panel);
            Stretch(room, 0f);
            TextMeshProUGUI code = CreateText(room, "Code", "online.room_code", 80f, TextAlignmentOptions.Center, Gold);
            Place(code.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(1500f, 110f));
            PortraitMove(code.rectTransform, new Vector2(0f, -260f), new Vector2(900f, 110f), 64f);
            TitleStyle(code);
            TextMeshProUGUI share = CreateText(room, "ShareHint", "online.share_code", 32f, TextAlignmentOptions.Center, TextLight);
            Place(share.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(1400f, 48f));
            PortraitMove(share.rectTransform, new Vector2(0f, -370f), new Vector2(900f, 100f));
            var seatTexts = new Object[4];
            for (int i = 0; i < seatTexts.Length; i++)
            {
                TextMeshProUGUI seat = CreateText(room, $"Seat{i}", null, 46f, TextAlignmentOptions.Center, TextLight);
                Place(seat.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -430f - (i * 78f)), new Vector2(1000f, 64f));
                PortraitMove(seat.rectTransform, new Vector2(0f, -500f - (i * 78f)), new Vector2(900f, 64f));
                seatTexts[i] = seat;
            }

            RectTransform hostControls = CreateRect("HostControls", room);
            Stretch(hostControls, 0f);
            TextMeshProUGUI note = CreateText(hostControls, "EmptyNote", "online.empty_note", 30f, TextAlignmentOptions.Center, TextLight);
            Place(note.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -770f), new Vector2(1400f, 44f));
            PortraitMove(note.rectTransform, new Vector2(0f, -860f), new Vector2(900f, 90f));
            Button start = CreateButton(hostControls, "StartButton", "setup.start", new Vector2(360f, 96f));
            Place((RectTransform)start.transform, new Vector2(0.5f, 0f), new Vector2(220f, 85f), new Vector2(360f, 96f));
            MakePrimary(start);

            TextMeshProUGUI clientHint = CreateText(room, "ClientHint", "online.waiting_host", 34f, TextAlignmentOptions.Center, Gold);
            Place(clientHint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -770f), new Vector2(1400f, 50f));
            PortraitMove(clientHint.rectTransform, new Vector2(0f, -860f), new Vector2(900f, 90f));
            Button leave = CreateButton(room, "LeaveButton", "online.leave", new Vector2(360f, 96f));
            Place((RectTransform)leave.transform, new Vector2(0.5f, 0f), new Vector2(-220f, 85f), new Vector2(360f, 96f));

            var lobby = background.gameObject.AddComponent<OnlineLobbyPanel>();
            SetField(lobby, "_entryView", entry.gameObject);
            SetField(lobby, "_nameInput", nameInput);
            SetField(lobby, "_codeInput", codeInput);
            SetField(lobby, "_playerCountButtons", counts);
            SetField(lobby, "_modeButtons", modes);
            SetField(lobby, "_presetButtons", presets);
            SetField(lobby, "_createButton", create);
            SetField(lobby, "_joinButton", join);
            SetField(lobby, "_quickButton", quick);
            SetField(lobby, "_backButton", back);
            SetField(lobby, "_roomRows", roomRows);
            SetField(lobby, "_roomRowTexts", roomRowTexts);
            SetField(lobby, "_roomRowButtons", roomRowButtons);
            SetField(lobby, "_roomsMessage", roomsMessage.GetComponent<LocalizedText>());
            SetField(lobby, "_roomView", room.gameObject);
            SetField(lobby, "_codeLabel", code.GetComponent<LocalizedText>());
            SetField(lobby, "_shareHint", share.gameObject);
            SetField(lobby, "_seatTexts", seatTexts);
            SetField(lobby, "_hostControls", hostControls.gameObject);
            SetField(lobby, "_clientHint", clientHint.gameObject);
            SetField(lobby, "_startButton", start);
            SetField(lobby, "_leaveButton", leave);
            SetField(lobby, "_status", status.GetComponent<LocalizedText>());
            SetField(lobby, "_theme", Theme);
            background.gameObject.SetActive(false);
            return lobby;
        }

        private static CreditsPanel BuildCreditsPanel(RectTransform parent)
        {
            Image background = CreateImage(parent, "CreditsPanel", Color.white, PanelSprite, true);
            RectTransform panel = background.rectTransform;
            Place(panel, Center, Vector2.zero, new Vector2(1640f, 980f));
            PortraitMove(panel, Vector2.zero, new Vector2(1000f, 1700f));
            TextMeshProUGUI creditsTitle = PanelTitle(panel, "menu.credits", 58f, new Vector2(0f, -65f), new Vector2(1400f, 80f));
            PortraitMove(creditsTitle.rectTransform, new Vector2(0f, -65f), new Vector2(900f, 80f));

            TextMeshProUGUI body = CreateText(panel, "Body", "credits.body", 30f, TextAlignmentOptions.Top, TextLight);
            Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -490f), new Vector2(1480f, 700f));
            PortraitMove(body.rectTransform, new Vector2(0f, -780f), new Vector2(900f, 1300f));
            AutoSize(body, 18f, 30f);
            body.lineSpacing = 6f;

            Button close = CreateButton(panel, "CloseButton", "common.back", new Vector2(360f, 96f));
            Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0f, 85f), new Vector2(360f, 96f));
            MakePrimary(close);

            var credits = background.gameObject.AddComponent<CreditsPanel>();
            SetField(credits, "_closeButton", close);
            background.gameObject.SetActive(false);
            return credits;
        }

        private static void LargeButton(Button button, Vector2 offset)
        {
            var scalable = button.gameObject.AddComponent<ScalableButton>();
            SetField(scalable, "_largeOffset", offset);
        }

        /// <summary>Fila de Ajustes con un botón de activar/desactivar (texto "Sí"/"No").</summary>
        private static Button ToggleRow(RectTransform panel, string name, string labelKey, float labelX, float controlX, float y, float width)
        {
            SettingsLabel(panel, name + "Label", labelKey, labelX, y);
            Button button = CreateButton(panel, name + "Button", "settings.off", new Vector2(width, 80f), 34f);
            Place((RectTransform)button.transform, new Vector2(0.5f, 1f), new Vector2(controlX, y), new Vector2(width, 80f));
            return button;
        }

        private static void SettingsLabel(RectTransform parent, string name, string key, float x, float y)
        {
            TextMeshProUGUI text = CreateText(parent, name, key, 36f, TextAlignmentOptions.Left, TextLight);
            Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(440f, 80f));
            AutoSize(text, 22f, 36f);
        }

        private static void AutoSize(TextMeshProUGUI text, float min, float max)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = min;
            text.fontSizeMax = max;
        }

        // ---------------------------------------------------------------- Utilidades

        private static Vector2 Center => new Vector2(0.5f, 0.5f);

        /// <summary>
        /// Da a <paramref name="rect"/> una colocación vertical distinta: la horizontal es la que tiene
        /// ahora. <see cref="ScreenOrientationWatcher"/> aplica una u otra al girar la pantalla.
        /// </summary>
        private static OrientationLayout Portrait(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, float fontSize = 0f)
        {
            RectLayout portrait = RectLayout.From(rect);
            portrait.AnchorMin = portrait.AnchorMax = anchor;
            portrait.Pivot = Center;
            portrait.AnchoredPosition = position;
            portrait.SizeDelta = size;
            portrait.FontSize = fontSize;
            portrait.Visible = rect.gameObject.activeSelf;
            return Portrait(rect, portrait);
        }

        /// <summary>Colocación vertical con las mismas anclas: solo cambia posición y, si se da, tamaño y letra.</summary>
        private static OrientationLayout PortraitMove(RectTransform rect, Vector2 position, Vector2? size = null, float fontSize = 0f)
        {
            RectLayout portrait = RectLayout.From(rect);
            portrait.AnchoredPosition = position;
            portrait.SizeDelta = size ?? rect.sizeDelta;
            portrait.FontSize = fontSize;
            portrait.Visible = rect.gameObject.activeSelf;
            return Portrait(rect, portrait);
        }

        /// <summary>Recoloca en vertical una fila de botones: desplaza su x y les da otra altura (y).</summary>
        private static void PortraitRow(Button[] buttons, float dx, float y)
        {
            foreach (Button button in buttons)
            {
                var rect = (RectTransform)button.transform;
                PortraitMove(rect, new Vector2(rect.anchoredPosition.x + dx, y));
            }
        }

        /// <summary>Recoloca en vertical el hijo <paramref name="path"/> de <paramref name="parent"/>.</summary>
        private static void PortraitMove(Transform parent, string path, Vector2 position, Vector2? size = null, float fontSize = 0f)
        {
            Transform child = parent.Find(path) ?? throw new InvalidOperationException($"No existe {path} en {parent.name}.");
            PortraitMove((RectTransform)child, position, size, fontSize);
        }

        /// <summary>Variante con la colocación vertical completa (anclas estiradas, oculto…).</summary>
        private static OrientationLayout Portrait(RectTransform rect, RectLayout portrait, params Behaviour[] portraitOnly)
        {
            RectLayout landscape = RectLayout.From(rect);
            landscape.Visible = rect.gameObject.activeSelf;
            if (portrait.FontSize > 0f && rect.TryGetComponent(out TMP_Text text))
            {
                landscape.FontSize = text.fontSize;
            }

            OrientationLayout layout = rect.GetComponent<OrientationLayout>();
            if (layout == null)
            {
                layout = rect.gameObject.AddComponent<OrientationLayout>();
            }

            layout.EditorConfigure(landscape, portrait, portraitOnly);
            return layout;
        }

        private static Scene NewScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        private static void Save(Scene scene, string name)
        {
            if (!EditorSceneManager.SaveScene(scene, $"{ScenesFolder}/{name}.unity"))
            {
                throw new InvalidOperationException($"No se pudo guardar la escena {name}.");
            }
        }

        /// <summary>Cámara, bootstrap y, si hace falta, Canvas + EventSystem. Devuelve la zona segura.</summary>
        private static RectTransform CreateCommon(GameSettings settings, bool withCanvas)
        {
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = FeltColor;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            var bootstrap = new GameObject("SceneBootstrap").AddComponent<SceneBootstrap>();
            SetField(bootstrap, "_settings", settings);

            if (!withCanvas)
            {
                return null;
            }

            var canvasObject = new GameObject("Canvas", typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // El diseño de 1920×1080 + margen cabe siempre entero en la zona segura (SafeCanvasScaler).
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.referenceResolution = ReferenceResolution;
            // Orientación de la interfaz (horizontal/vertical); el escalado elige diseño de referencia
            // según ella. Todas las escenas con Canvas tienen diseño vertical (hito M7).
            var watcher = canvasObject.AddComponent<ScreenOrientationWatcher>();
            SetField(watcher, "_portraitSupported", true);
            var safeScaler = canvasObject.AddComponent<SafeCanvasScaler>();
            SetField(safeScaler, "_watcher", watcher);
            canvasObject.AddComponent<GraphicRaycaster>();

            // Fondo de mesa opcional (Art/Table/table_background.png): cubre toda la pantalla,
            // recortando lo que sobre; el contenido importante debe ir en el centro 16:9.
            if (settings != null && settings.TableBackground != null)
            {
                Image background = CreateImage(canvasObject.transform, "TableBackground", Color.white, settings.TableBackground);
                background.rectTransform.anchorMin = background.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                var fitter = background.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                Rect spriteRect = settings.TableBackground.rect;
                fitter.aspectRatio = spriteRect.width / Mathf.Max(1f, spriteRect.height);
            }

            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

            RectTransform safe = CreateRect("SafeArea", canvasObject.transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeArea>();

            // Medidor de rendimiento oculto (5 toques en la versión del menú). Por encima de todo.
            var perfObject = new GameObject("PerfOverlay", typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
            perfObject.transform.SetParent(canvasObject.transform, false);
            var perfText = perfObject.AddComponent<TextMeshProUGUI>();
            perfText.fontSize = 24f;
            perfText.alignment = TextAlignmentOptions.Top;
            perfText.color = new Color(1f, 1f, 0.6f, 0.9f);
            perfText.raycastTarget = false;
            perfText.text = string.Empty;
            Place((RectTransform)perfObject.transform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(1000f, 36f));
            perfObject.AddComponent<PerfOverlay>();
            return safe;
        }

        private static RectTransform Anchor(RectTransform parent, string name, Vector2 position)
        {
            return Place(CreateRect(name, parent), Center, position, new Vector2(10f, 10f));
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, string key, float size, Vector2 position, Vector2 dimensions, Color color)
        {
            TextMeshProUGUI text = CreateText(parent, name, key, size, TextAlignmentOptions.Center, color);
            Place(text.rectTransform, new Vector2(0.5f, 1f), position, dimensions);
            return text;
        }

        /// <summary>Título de panel: Alegreya SC dorada con sombra y adorno debajo.</summary>
        private static TextMeshProUGUI PanelTitle(RectTransform parent, string key, float size, Vector2 position, Vector2 dimensions)
        {
            TextMeshProUGUI text = Label(parent, "Title", key, size, position + new Vector2(0f, -6f), dimensions, Gold);
            TitleStyle(text);
            AddDivider(text);
            return text;
        }

        private static TextMeshProUGUI BoardText(Transform board, string name, float y, float size, Color color)
        {
            TextMeshProUGUI text = CreateText(board, name, null, size, TextAlignmentOptions.Left, color);
            Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(400f, 38f));
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        /// <summary>Fila de botones centrada en <paramref name="center"/> (anclada arriba del padre).</summary>
        private static Button[] ButtonRow(RectTransform parent, string prefix, string[] keys, Vector2 center, Vector2 size, float gap)
        {
            var buttons = new Button[keys.Length];
            float start = center.x - ((keys.Length - 1) * (size.x + gap) / 2f);
            for (int i = 0; i < keys.Length; i++)
            {
                buttons[i] = CreateButton(parent, $"{prefix}{i}", keys[i], size, 34f);
                Place((RectTransform)buttons[i].transform, new Vector2(0.5f, 1f), new Vector2(start + (i * (size.x + gap)), center.y), size);
            }

            return buttons;
        }

        private static void VerticalLayout(RectTransform rect, float spacing)
        {
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }
    }
}
