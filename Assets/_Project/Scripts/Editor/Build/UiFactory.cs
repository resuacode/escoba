using Escoba.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Escoba.Editor.Build
{
    /// <summary>
    /// Utilidades para construir jerarquías uGUI desde código de editor con el aspecto del
    /// <see cref="UiTheme"/> (<c>Data/UI/UiTheme.asset</c>): paneles de madera, botones de papel,
    /// fuentes Alegreya.
    /// </summary>
    internal static class UiFactory
    {
        private static UiTheme _theme;

        /// <summary>Tema activo (se recarga si la escena nueva lo ha descargado).</summary>
        public static UiTheme Theme
        {
            get
            {
                if (_theme == null)
                {
                    _theme = AssetDatabase.LoadAssetAtPath<UiTheme>(UiThemeBuilder.ThemePath);
                    if (_theme == null)
                    {
                        _theme = UiThemeBuilder.CreateTheme();
                    }
                }

                return _theme;
            }
        }

        public static Color TextLight => Theme.TextLight;
        public static Color TextDark => Theme.TextDark;
        public static Color Gold => Theme.Gold;
        public static Color OverlayColor => Theme.Overlay;

        /// <summary>Panel grande: marco de madera con filete dorado y fondo de tapete.</summary>
        public static Sprite PanelSprite => Theme.Panel;

        /// <summary>Panel de marco fino (fichas de asiento, marcador).</summary>
        public static Sprite SmallPanelSprite => Theme.PanelSmall;

        private static int UiLayer => LayerMask.NameToLayer("UI");

        public static Sprite RoundedSprite => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UiLayer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Ancla un rect en un punto (0-1) del padre con posición y tamaño.</summary>
        public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>Estira un rect para ocupar todo el padre con un margen.</summary>
        public static RectTransform Stretch(RectTransform rect, float margin = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
            return rect;
        }

        public static Image CreateImage(Transform parent, string name, Color color, Sprite sprite = null, bool raycast = false)
        {
            RectTransform rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.raycastTarget = raycast;
            return image;
        }

        /// <summary>Texto TMP. Si <paramref name="key"/> no es null, añade <see cref="LocalizedText"/>.</summary>
        public static TextMeshProUGUI CreateText(Transform parent, string name, string key, float size, TextAlignmentOptions alignment, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (Theme.BodyFont != null)
            {
                text.font = Theme.BodyFont;
            }

            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = key != null ? $"[{key}]" : string.Empty;
            if (key != null)
            {
                var localized = rect.gameObject.AddComponent<LocalizedText>();
                SetField(localized, "_key", key);
            }

            rect.gameObject.AddComponent<ScalableText>();
            return text;
        }

        /// <summary>
        /// Botón de papel con bisel (sprites normal/encima/pulsado/desactivado) y texto localizado;
        /// la etiqueta se hunde al pulsar (<see cref="ButtonPressOffset"/>).
        /// </summary>
        public static Button CreateButton(Transform parent, string name, string key, Vector2 size, float fontSize = 40f)
        {
            Image background = CreateImage(parent, name, Color.white, Theme.Button, true);
            background.rectTransform.sizeDelta = size;
            var button = background.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = Theme.ButtonHover,
                pressedSprite = Theme.ButtonPressed,
                disabledSprite = Theme.ButtonDisabled,
            };

            TextMeshProUGUI label = CreateText(background.transform, "Label", key, fontSize, TextAlignmentOptions.Center, TextDark);
            Stretch(label.rectTransform, 8f);
            // Centrado óptico: el canto inferior del botón ocupa más que el filo superior.
            label.rectTransform.offsetMin += new Vector2(0f, 4f * Theme.PixelScale / 3f);
            if (Theme.ButtonFont != null)
            {
                label.font = Theme.ButtonFont;
            }

            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = fontSize;
            background.gameObject.AddComponent<ButtonClickSound>();
            var press = background.gameObject.AddComponent<ButtonPressOffset>();
            SetField(press, "_content", label.rectTransform);
            return button;
        }

        /// <summary>Botón principal de una pantalla (dorado).</summary>
        public static void MakePrimary(Button button)
        {
            button.image.sprite = Theme.ButtonPrimary;
            button.image.color = Color.white;
            SpriteState state = button.spriteState;
            state.highlightedSprite = Theme.ButtonPrimaryHover;
            state.pressedSprite = Theme.ButtonPrimaryPressed;
            button.spriteState = state;
        }

        /// <summary>Aplica el estilo de título (Alegreya SC con sombra).</summary>
        public static TextMeshProUGUI TitleStyle(TextMeshProUGUI text)
        {
            if (Theme.TitleFont != null)
            {
                text.font = Theme.TitleFont;
                if (Theme.TitleMaterial != null)
                {
                    text.fontSharedMaterial = Theme.TitleMaterial;
                }
            }

            text.fontStyle = FontStyles.Normal;
            return text;
        }

        /// <summary>Adorno dorado centrado bajo un texto (hijo suyo: se oculta con él).</summary>
        public static Image AddDivider(TMP_Text text, float offset = 4f)
        {
            Image divider = CreateImage(text.transform, "Divider", Color.white, Theme.Divider);
            Rect spriteRect = Theme.Divider != null ? Theme.Divider.rect : new Rect(0f, 0f, 72f, 9f);
            Vector2 size = spriteRect.size * Theme.PixelScale;
            Place(divider.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -offset), size);
            return divider;
        }

        /// <summary>Barra deslizante horizontal (fondo oscuro, relleno y tirador dorados).</summary>
        public static Slider CreateSlider(Transform parent, string name, Vector2 size)
        {
            var resources = new DefaultControls.Resources { standard = RoundedSprite, background = RoundedSprite, knob = KnobSprite };
            GameObject go = DefaultControls.CreateSlider(resources);
            go.name = name;
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = UiLayer;
            }

            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;
            var slider = go.GetComponent<Slider>();
            foreach (Image image in go.GetComponentsInChildren<Image>(true))
            {
                switch (image.name)
                {
                    case "Background":
                        SetSprite(image, Theme.SliderTrack);
                        break;
                    case "Fill":
                        SetSprite(image, Theme.SliderFill);
                        break;
                    case "Handle":
                        SetSprite(image, Theme.SliderHandle);
                        image.preserveAspect = true;
                        ((RectTransform)image.transform).sizeDelta = new Vector2(size.y * 1.1f, size.y * 0.5f);
                        break;
                }
            }

            return slider;
        }

        private static void SetSprite(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.color = Color.white;
            image.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        }

        public static Sprite KnobSprite => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        /// <summary>
        /// Campo de texto TMP de una línea. El texto de ayuda (placeholder) lleva
        /// <see cref="LocalizedText"/> con <paramref name="placeholderKey"/>.
        /// </summary>
        public static TMP_InputField CreateInputField(Transform parent, string name, string placeholderKey, Vector2 size, float fontSize)
        {
            var resources = new TMP_DefaultControls.Resources { inputField = Theme.InputField };
            GameObject go = TMP_DefaultControls.CreateInputField(resources);
            go.name = name;
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = UiLayer;
            }

            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;

            var input = go.GetComponent<TMP_InputField>();
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.image.color = Color.white;
            input.image.type = UnityEngine.UI.Image.Type.Sliced;

            var text = (TextMeshProUGUI)input.textComponent;
            var placeholderText = (TextMeshProUGUI)input.placeholder;
            if (Theme.BodyFont != null)
            {
                text.font = Theme.BodyFont;
                placeholderText.font = Theme.BodyFont;
            }

            text.fontSize = fontSize;
            text.color = TextDark;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.richText = false;

            var placeholder = (TextMeshProUGUI)input.placeholder;
            placeholder.fontSize = fontSize;
            placeholder.fontStyle = FontStyles.Italic;
            placeholder.color = new Color(0.35f, 0.33f, 0.3f, 0.8f);
            placeholder.alignment = TextAlignmentOptions.MidlineLeft;
            placeholder.text = $"[{placeholderKey}]";
            var localized = placeholder.gameObject.AddComponent<LocalizedText>();
            SetField(localized, "_key", placeholderKey);
            return input;
        }

        /// <summary>Asigna un campo serializado (referencia, cadena o array de referencias).</summary>
        public static void SetField(Object target, string field, object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new System.ArgumentException($"{target.GetType().Name} no tiene el campo '{field}'.");
            }

            switch (value)
            {
                case string s:
                    property.stringValue = s;
                    break;
                case bool b:
                    property.boolValue = b;
                    break;
                case Vector2 v:
                    property.vector2Value = v;
                    break;
                case float f:
                    property.floatValue = f;
                    break;
                case Object[] array:
                    property.arraySize = array.Length;
                    for (int i = 0; i < array.Length; i++)
                    {
                        property.GetArrayElementAtIndex(i).objectReferenceValue = array[i];
                    }

                    break;
                case Object reference:
                    property.objectReferenceValue = reference;
                    break;
                default:
                    property.objectReferenceValue = null;
                    break;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
