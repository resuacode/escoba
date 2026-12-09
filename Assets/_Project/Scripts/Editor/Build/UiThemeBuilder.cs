using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Escoba.Editor.Art;
using Escoba.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Escoba.Editor.Build
{
    /// <summary>
    /// Crea (o actualiza) el tema de interfaz <c>Data/UI/UiTheme.asset</c>: sprites de
    /// <c>Art/UI</c> (generados por <see cref="UiSpriteGenerator"/> si faltan) y fuentes TMP
    /// estáticas a partir de Alegreya SC (títulos) y Alegreya Sans (texto y botones), con
    /// LiberationSans como respaldo para caracteres que no estén en el atlas (p. ej. nombres).
    /// La fuente de texto pasa a ser la predeterminada de TMP.
    /// </summary>
    public static class UiThemeBuilder
    {
        public const string ThemePath = "Assets/_Project/Data/UI/UiTheme.asset";
        public const string FontsFolder = "Assets/_Project/Art/Fonts";
        public const string TitleFontPath = FontsFolder + "/AlegreyaSC-Bold SDF.asset";
        public const string BodyFontPath = FontsFolder + "/AlegreyaSans-Regular SDF.asset";
        public const string ButtonFontPath = FontsFolder + "/AlegreyaSans-Bold SDF.asset";
        public const string TitleMaterialPath = FontsFolder + "/AlegreyaSC-Bold SDF - Shadow.mat";
        private const string LiberationPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private const int SamplingSize = 56;
        private const int Padding = 6;
        private const int AtlasSize = 1024;

        /// <summary>Caracteres fijos del atlas además de los de los ficheros de idioma.</summary>
        private const string ExtraCharacters = "…–—“”‘’«»·•×→←↑↓€ºª¡¿";

        [MenuItem("Escoba/Build/Create UI Theme")]
        public static UiTheme CreateTheme()
        {
            if (!File.Exists($"{UiSpriteGenerator.UiFolder}/panel.png"))
            {
                UiSpriteGenerator.GenerateAll();
            }

            string characters = CharacterSet();
            TMP_FontAsset liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LiberationPath);
            TMP_FontAsset title = CreateFont($"{FontsFolder}/AlegreyaSC-Bold-LF.ttf", TitleFontPath, characters, liberation);
            TMP_FontAsset body = CreateFont($"{FontsFolder}/AlegreyaSans-Regular-LF.ttf", BodyFontPath, characters, liberation);
            TMP_FontAsset button = CreateFont($"{FontsFolder}/AlegreyaSans-Bold-LF.ttf", ButtonFontPath, characters, liberation);
            Material titleMaterial = CreateShadowMaterial(title, TitleMaterialPath);
            SetDefaultFont(body);

            var sprites = new UiTheme.Sprites
            {
                Panel = Sprite("panel"),
                PanelSmall = Sprite("panel_small"),
                TableSlot = Sprite("table_slot"),
                Frame = Sprite("frame"),
                Divider = Sprite("divider"),
                CardShadow = Sprite("card_shadow"),
                Button = Sprite("button"),
                ButtonHover = Sprite("button_hover"),
                ButtonPressed = Sprite("button_pressed"),
                ButtonDisabled = Sprite("button_disabled"),
                ButtonSelected = Sprite("button_selected"),
                ButtonPrimary = Sprite("button_primary"),
                ButtonPrimaryHover = Sprite("button_primary_hover"),
                ButtonPrimaryPressed = Sprite("button_primary_pressed"),
                InputField = Sprite("input_field"),
                SliderTrack = Sprite("slider_track"),
                SliderFill = Sprite("slider_fill"),
                SliderHandle = Sprite("slider_handle"),
            };

            Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
            UiTheme theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UiTheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }

            theme.EditorConfigure(sprites, title, titleMaterial, body, button, UiSpriteGenerator.PixelScale);
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }

        /// <summary>
        /// Regenera las fuentes TMP (p. ej. tras añadir textos con caracteres nuevos). Conserva los
        /// GUID: vacía y vuelve a llenar los atlas existentes.
        /// </summary>
        [MenuItem("Escoba/Build/Rebuild Font Atlases")]
        public static void RebuildFontAtlases()
        {
            string characters = CharacterSet();
            foreach (string path in new[] { TitleFontPath, BodyFontPath, ButtonFontPath })
            {
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (font != null)
                {
                    Fill(font, characters);
                }
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>ASCII, Latin-1, puntuación tipográfica y todos los caracteres de los idiomas.</summary>
        public static string CharacterSet()
        {
            var set = new SortedSet<char>();
            for (char c = (char)32; c < 127; c++)
            {
                set.Add(c);
            }

            for (char c = (char)160; c <= 255; c++)
            {
                set.Add(c);
            }

            foreach (char c in ExtraCharacters)
            {
                set.Add(c);
            }

            foreach (string file in Directory.GetFiles(DefaultAssetsBuilder.LocalizationFolder, "*.json"))
            {
                foreach (char c in File.ReadAllText(file, Encoding.UTF8))
                {
                    if (!char.IsControl(c) && !char.IsSurrogate(c))
                    {
                        set.Add(c);
                    }
                }
            }

            return new string(set.ToArray());
        }

        private static TMP_FontAsset CreateFont(string sourcePath, string assetPath, string characters, TMP_FontAsset fallback)
        {
            TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (asset != null)
            {
                return asset;
            }

            Font source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            if (source == null)
            {
                Debug.LogError($"[Escoba] Falta la fuente {sourcePath}.");
                return null;
            }

            asset = TMP_FontAsset.CreateFontAsset(source, SamplingSize, Padding, GlyphRenderMode.SDFAA, AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, false);
            asset.name = Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(asset, assetPath);
            asset.atlasTextures[0].name = asset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            if (fallback != null)
            {
                asset.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
            }

            Fill(asset, characters);
            return asset;
        }

        /// <summary>Rellena el atlas con <paramref name="characters"/> y lo deja estático (sin cambios al jugar).</summary>
        private static void Fill(TMP_FontAsset asset, string characters)
        {
            asset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            asset.ClearFontAssetData(true);
            if (!asset.TryAddCharacters(characters, out string missing) && !string.IsNullOrEmpty(missing))
            {
                Debug.LogWarning($"[Escoba] {asset.name}: caracteres sin glifo o sin sitio en el atlas: {missing}");
            }

            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(asset.atlasTexture);
        }

        /// <summary>Material con sombra (underlay) para títulos sobre el tapete.</summary>
        private static Material CreateShadowMaterial(TMP_FontAsset font, string path)
        {
            if (font == null)
            {
                return null;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(font.material);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = font.material.shader;
                material.CopyPropertiesFromMaterial(font.material);
            }

            material.EnableKeyword("UNDERLAY_ON");
            material.SetColor("_UnderlayColor", new Color(0.05f, 0.03f, 0.02f, 0.75f));
            material.SetFloat("_UnderlayOffsetX", 0.5f);
            material.SetFloat("_UnderlayOffsetY", -0.6f);
            material.SetFloat("_UnderlayDilate", 0.15f);
            material.SetFloat("_UnderlaySoftness", 0.05f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetDefaultFont(TMP_FontAsset font)
        {
            if (font == null)
            {
                return;
            }

            var settings = new SerializedObject(TMP_Settings.instance);
            settings.FindProperty("m_defaultFontAsset").objectReferenceValue = font;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(TMP_Settings.instance);
        }

        private static Sprite Sprite(string name)
        {
            string path = $"{UiSpriteGenerator.UiFolder}/{name}.png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogError($"[Escoba] Falta el sprite de UI {path}. Ejecuta Escoba/Build/Generate UI Sprites.");
            }

            return sprite;
        }
    }
}
