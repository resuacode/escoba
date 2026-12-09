using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Escoba.Presentation
{
    /// <summary>
    /// Tema visual de la interfaz: paleta (docs/escoba_palette.gpl), sprites pixel art 9-slice de
    /// paneles y botones (<c>Art/UI</c>) y fuentes. Lo rellena <c>Escoba/Build/Rebuild All</c> y lo
    /// usan el constructor de escenas y los paneles que marcan una opción elegida.
    /// </summary>
    [CreateAssetMenu(menuName = "Escoba/UI Theme", fileName = "UiTheme")]
    public sealed class UiTheme : ScriptableObject
    {
        [Header("Paleta")]
        [SerializeField] private Color _textLight = new Color32(244, 234, 210, 255);
        [SerializeField] private Color _textDark = new Color32(27, 20, 32, 255);
        [SerializeField] private Color _gold = new Color32(246, 211, 91, 255);
        [SerializeField] private Color _goldDark = new Color32(168, 104, 26, 255);
        [SerializeField] private Color _felt = new Color32(22, 66, 40, 255);
        [SerializeField] private Color _overlay = new Color(0.03f, 0.05f, 0.04f, 0.72f);

        [Header("Paneles")]
        [SerializeField] private Sprite _panel;
        [SerializeField] private Sprite _panelSmall;
        [SerializeField] private Sprite _tableSlot;
        [SerializeField] private Sprite _frame;
        [SerializeField] private Sprite _divider;
        [SerializeField] private Sprite _cardShadow;

        [Header("Botones")]
        [SerializeField] private Sprite _button;
        [SerializeField] private Sprite _buttonHover;
        [SerializeField] private Sprite _buttonPressed;
        [SerializeField] private Sprite _buttonDisabled;
        [SerializeField] private Sprite _buttonSelected;
        [SerializeField] private Sprite _buttonPrimary;
        [SerializeField] private Sprite _buttonPrimaryHover;
        [SerializeField] private Sprite _buttonPrimaryPressed;

        [Header("Controles")]
        [SerializeField] private Sprite _inputField;
        [SerializeField] private Sprite _sliderTrack;
        [SerializeField] private Sprite _sliderFill;
        [SerializeField] private Sprite _sliderHandle;

        [Header("Fuentes")]
        [SerializeField] private TMP_FontAsset _titleFont;
        [SerializeField] private Material _titleMaterial;
        [SerializeField] private TMP_FontAsset _bodyFont;
        [SerializeField] private TMP_FontAsset _buttonFont;

        [Tooltip("Unidades del Canvas de referencia por píxel de los sprites de UI (escala pixel art).")]
        [SerializeField] private float _pixelScale = 3f;

        public Color TextLight => _textLight;
        public Color TextDark => _textDark;
        public Color Gold => _gold;
        public Color GoldDark => _goldDark;
        public Color Felt => _felt;
        public Color Overlay => _overlay;

        public Sprite Panel => _panel;
        public Sprite PanelSmall => _panelSmall;
        public Sprite TableSlot => _tableSlot;
        public Sprite Frame => _frame;
        public Sprite Divider => _divider;
        public Sprite CardShadow => _cardShadow;

        public Sprite Button => _button;
        public Sprite ButtonHover => _buttonHover;
        public Sprite ButtonPressed => _buttonPressed;
        public Sprite ButtonDisabled => _buttonDisabled;
        public Sprite ButtonSelected => _buttonSelected;
        public Sprite ButtonPrimary => _buttonPrimary;
        public Sprite ButtonPrimaryHover => _buttonPrimaryHover;
        public Sprite ButtonPrimaryPressed => _buttonPrimaryPressed;

        public Sprite InputField => _inputField;
        public Sprite SliderTrack => _sliderTrack;
        public Sprite SliderFill => _sliderFill;
        public Sprite SliderHandle => _sliderHandle;

        public TMP_FontAsset TitleFont => _titleFont;
        public Material TitleMaterial => _titleMaterial;
        public TMP_FontAsset BodyFont => _bodyFont;
        public TMP_FontAsset ButtonFont => _buttonFont;

        public float PixelScale => _pixelScale;

        /// <summary>
        /// Marca un botón de opción con <paramref name="theme"/>; sin tema (escenas antiguas o
        /// pruebas) lo tiñe de dorado.
        /// </summary>
        public static void MarkChoice(UiTheme theme, Button button, bool selected)
        {
            if (theme != null)
            {
                theme.ApplyChoice(button, selected);
            }
            else if (button != null)
            {
                button.image.color = selected ? new Color(0.95f, 0.78f, 0.25f, 1f) : Color.white;
            }
        }

        /// <summary>
        /// Marca un botón de opción como elegido o no: el elegido lleva marco dorado (no depende
        /// solo del color, ver accesibilidad en el GDD).
        /// </summary>
        public void ApplyChoice(Button button, bool selected)
        {
            if (button == null || button.image == null)
            {
                return;
            }

            button.image.color = Color.white;
            button.image.sprite = selected ? _buttonSelected : _button;
            SpriteState state = button.spriteState;
            state.highlightedSprite = selected ? _buttonSelected : _buttonHover;
            state.selectedSprite = null;
            button.spriteState = state;
        }

#if UNITY_EDITOR
        /// <summary>Configura el tema desde el editor (constructor de assets).</summary>
        public void EditorConfigure(Sprites sprites, TMP_FontAsset titleFont, Material titleMaterial, TMP_FontAsset bodyFont, TMP_FontAsset buttonFont, float pixelScale)
        {
            _panel = sprites.Panel;
            _panelSmall = sprites.PanelSmall;
            _tableSlot = sprites.TableSlot;
            _frame = sprites.Frame;
            _divider = sprites.Divider;
            _cardShadow = sprites.CardShadow;
            _button = sprites.Button;
            _buttonHover = sprites.ButtonHover;
            _buttonPressed = sprites.ButtonPressed;
            _buttonDisabled = sprites.ButtonDisabled;
            _buttonSelected = sprites.ButtonSelected;
            _buttonPrimary = sprites.ButtonPrimary;
            _buttonPrimaryHover = sprites.ButtonPrimaryHover;
            _buttonPrimaryPressed = sprites.ButtonPrimaryPressed;
            _inputField = sprites.InputField;
            _sliderTrack = sprites.SliderTrack;
            _sliderFill = sprites.SliderFill;
            _sliderHandle = sprites.SliderHandle;
            _titleFont = titleFont;
            _titleMaterial = titleMaterial;
            _bodyFont = bodyFont;
            _buttonFont = buttonFont;
            _pixelScale = pixelScale;
        }

        /// <summary>Sprites del tema (solo para configurarlo desde el editor).</summary>
        public struct Sprites
        {
            public Sprite Panel;
            public Sprite PanelSmall;
            public Sprite TableSlot;
            public Sprite Frame;
            public Sprite Divider;
            public Sprite CardShadow;
            public Sprite Button;
            public Sprite ButtonHover;
            public Sprite ButtonPressed;
            public Sprite ButtonDisabled;
            public Sprite ButtonSelected;
            public Sprite ButtonPrimary;
            public Sprite ButtonPrimaryHover;
            public Sprite ButtonPrimaryPressed;
            public Sprite InputField;
            public Sprite SliderTrack;
            public Sprite SliderFill;
            public Sprite SliderHandle;
        }
#endif
    }
}
