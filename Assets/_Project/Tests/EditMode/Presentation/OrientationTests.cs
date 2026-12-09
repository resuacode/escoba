using System.Collections.Generic;
using Escoba.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Escoba.Tests.EditMode
{
    public class OrientationTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _created)
            {
                Object.DestroyImmediate(go);
            }

            _created.Clear();
        }

        // ------------------------------------------------------------ UiOrientationRules

        [TestCase(1920f, 1080f, UiOrientation.Landscape)]
        [TestCase(1080f, 1920f, UiOrientation.Portrait)]
        [TestCase(1000f, 1000f, UiOrientation.Landscape)]
        [TestCase(1000f, 1001f, UiOrientation.Portrait)]
        public void Initial_ComparesHeightWithWidth(float width, float height, UiOrientation expected)
        {
            Assert.That(UiOrientationRules.Initial(width, height), Is.EqualTo(expected));
        }

        [Test]
        public void FromSize_ClearlyTaller_SwitchesToPortrait()
        {
            Assert.That(UiOrientationRules.FromSize(1080f, 2400f, UiOrientation.Landscape), Is.EqualTo(UiOrientation.Portrait));
            Assert.That(UiOrientationRules.FromSize(2400f, 1080f, UiOrientation.Portrait), Is.EqualTo(UiOrientation.Landscape));
        }

        [TestCase(1000f, 1040f, UiOrientation.Landscape)]
        [TestCase(1040f, 1000f, UiOrientation.Portrait)]
        [TestCase(1000f, 1000f, UiOrientation.Landscape)]
        [TestCase(1000f, 1000f, UiOrientation.Portrait)]
        public void FromSize_NearlySquare_KeepsCurrentOrientation(float width, float height, UiOrientation current)
        {
            Assert.That(UiOrientationRules.FromSize(width, height, current), Is.EqualTo(current));
        }

        [Test]
        public void FromSize_JustPastHysteresis_Switches()
        {
            Assert.That(UiOrientationRules.FromSize(1000f, 1060f, UiOrientation.Landscape), Is.EqualTo(UiOrientation.Portrait));
            Assert.That(UiOrientationRules.FromSize(1060f, 1000f, UiOrientation.Portrait), Is.EqualTo(UiOrientation.Landscape));
        }

        [Test]
        public void FromSize_InvalidSize_KeepsCurrentOrientation()
        {
            Assert.That(UiOrientationRules.FromSize(0f, 0f, UiOrientation.Portrait), Is.EqualTo(UiOrientation.Portrait));
        }

        // ------------------------------------------------------------ Escalado vertical

        [TestCase(1080f, 1920f)]
        [TestCase(1080f, 2400f)]
        [TestCase(1200f, 1920f)]
        [TestCase(390f, 760f)]
        public void ComputeScale_PortraitReference_FitsPhonesAndTablets(float width, float height)
        {
            var reference = new Vector2(1080f, 1920f);
            var safe = new Vector2(width, height);
            float scale = SafeCanvasScaler.ComputeScale(safe, reference, 24f);
            Vector2 needed = (reference + (48f * Vector2.one)) * scale;
            Assert.That(needed.x, Is.LessThanOrEqualTo(safe.x + 0.01f));
            Assert.That(needed.y, Is.LessThanOrEqualTo(safe.y + 0.01f));
        }

        [Test]
        public void ReferenceFor_EachOrientation_UsesItsDesign()
        {
            GameObject go = Create("Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            var scaler = go.AddComponent<SafeCanvasScaler>();
            Assert.That(scaler.ReferenceFor(UiOrientation.Landscape), Is.EqualTo(new Vector2(1920f, 1080f)));
            Assert.That(scaler.ReferenceFor(UiOrientation.Portrait), Is.EqualTo(new Vector2(1080f, 1920f)));
        }

        // ------------------------------------------------------------ OrientationLayout

        [Test]
        public void Apply_EachOrientation_PlacesRectAndFontSize()
        {
            GameObject go = Create("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = (RectTransform)go.transform;
            var text = go.GetComponent<TMP_Text>();
            text.fontSize = 40f;
            rect.anchoredPosition = new Vector2(10f, 20f);
            rect.sizeDelta = new Vector2(300f, 50f);

            RectLayout landscape = RectLayout.From(rect);
            landscape.FontSize = 40f;
            RectLayout portrait = landscape;
            portrait.AnchorMin = portrait.AnchorMax = new Vector2(0.5f, 1f);
            portrait.AnchoredPosition = new Vector2(0f, -100f);
            portrait.SizeDelta = new Vector2(900f, 80f);
            portrait.FontSize = 56f;

            var layout = go.AddComponent<OrientationLayout>();
            layout.EditorConfigure(landscape, portrait);

            layout.Apply(UiOrientation.Portrait);
            Assert.That(rect.anchorMin, Is.EqualTo(new Vector2(0.5f, 1f)));
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(0f, -100f)));
            Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(900f, 80f)));
            Assert.That(text.fontSize, Is.EqualTo(56f));

            layout.Apply(UiOrientation.Landscape);
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(10f, 20f)));
            Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(300f, 50f)));
            Assert.That(text.fontSize, Is.EqualTo(40f));
        }

        [Test]
        public void Apply_HiddenInPortrait_TogglesActive()
        {
            GameObject go = Create("Decoration", typeof(RectTransform));
            RectLayout landscape = RectLayout.From((RectTransform)go.transform);
            RectLayout portrait = landscape;
            portrait.Visible = false;
            var layout = go.AddComponent<OrientationLayout>();
            layout.EditorConfigure(landscape, portrait);

            layout.Apply(UiOrientation.Portrait);
            Assert.That(go.activeSelf, Is.False);
            layout.Apply(UiOrientation.Landscape);
            Assert.That(go.activeSelf, Is.True);
        }

        [Test]
        public void Apply_SameVisibilityInBoth_LeavesActiveStateToItsController()
        {
            GameObject go = Create("UndoButton", typeof(RectTransform));
            RectLayout landscape = RectLayout.From((RectTransform)go.transform);
            RectLayout portrait = landscape;
            portrait.AnchoredPosition = new Vector2(0f, -800f);
            var layout = go.AddComponent<OrientationLayout>();
            layout.EditorConfigure(landscape, portrait);
            go.SetActive(false);

            layout.Apply(UiOrientation.Portrait);
            Assert.That(go.activeSelf, Is.False, "lo ocultó su controlador y sigue oculto");
            Assert.That(((RectTransform)go.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, -800f)));
        }

        [Test]
        public void Apply_PortraitOnlyBehaviours_EnabledOnlyInPortrait()
        {
            GameObject go = Create("ScoreRows", typeof(RectTransform));
            var group = go.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            RectLayout landscape = RectLayout.From((RectTransform)go.transform);
            var layout = go.AddComponent<OrientationLayout>();
            layout.EditorConfigure(landscape, landscape, group);

            layout.Apply(UiOrientation.Portrait);
            Assert.That(group.enabled, Is.True);
            layout.Apply(UiOrientation.Landscape);
            Assert.That(group.enabled, Is.False);
        }

        [Test]
        public void ForceOrientation_AppliesLayoutsIncludingInactiveAndNotifies()
        {
            GameObject canvas = Create("Canvas", typeof(RectTransform));
            var watcher = canvas.AddComponent<ScreenOrientationWatcher>();
            var child = new GameObject("Panel", typeof(RectTransform));
            child.transform.SetParent(canvas.transform, false);
            RectLayout landscape = RectLayout.From((RectTransform)child.transform);
            landscape.Visible = false;
            RectLayout portrait = landscape;
            portrait.Visible = true;
            portrait.AnchoredPosition = new Vector2(0f, 500f);
            child.AddComponent<OrientationLayout>().EditorConfigure(landscape, portrait);
            child.SetActive(false);

            var received = new List<UiOrientation>();
            watcher.Changed += received.Add;

            watcher.ForceOrientation(UiOrientation.Portrait);
            Assert.That(watcher.Current, Is.EqualTo(UiOrientation.Portrait));
            Assert.That(child.activeSelf, Is.True);
            Assert.That(((RectTransform)child.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, 500f)));

            watcher.ForceOrientation(UiOrientation.Portrait);
            watcher.ForceOrientation(UiOrientation.Landscape);
            Assert.That(child.activeSelf, Is.False);
            Assert.That(received, Is.EqualTo(new[] { UiOrientation.Portrait, UiOrientation.Landscape }), "solo avisa cuando cambia");
        }

        // ------------------------------------------------------------ Escenas generadas

        private static readonly string[] Scenes = { "MainMenu", "Game" };

        [TestCaseSource(nameof(Scenes))]
        public void Scene_Canvas_HasWatcherWiredToScaler(string sceneName)
        {
            string path = $"Assets/_Project/Scenes/{sceneName}.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                Assert.Ignore($"No existe {path}");
            }

            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                int canvases = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (SafeCanvasScaler scaler in root.GetComponentsInChildren<SafeCanvasScaler>(true))
                    {
                        canvases++;
                        var watcher = scaler.GetComponent<ScreenOrientationWatcher>();
                        Assert.That(watcher, Is.Not.Null, $"{sceneName}: falta ScreenOrientationWatcher");
                        Assert.That(watcher.PortraitSupported, Is.True, $"{sceneName}: sin diseño vertical");
                        var serialized = new SerializedObject(scaler);
                        Assert.That(serialized.FindProperty("_watcher").objectReferenceValue, Is.SameAs(watcher), $"{sceneName}: escalado sin vigía");

                        foreach (OrientationLayout layout in scaler.GetComponentsInChildren<OrientationLayout>(true))
                        {
                            Assert.That(layout.Portrait.Equals(default(RectLayout)), Is.False, $"{sceneName}/{layout.name}: colocación vertical vacía");
                            Assert.That(layout.Landscape.Equals(default(RectLayout)), Is.False, $"{sceneName}/{layout.name}: colocación horizontal vacía");
                        }
                    }
                }

                if (canvases == 0)
                {
                    Assert.Ignore($"{sceneName} no tiene Canvas");
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private GameObject Create(string name, params System.Type[] components)
        {
            var go = new GameObject(name, components);
            _created.Add(go);
            return go;
        }
    }
}
