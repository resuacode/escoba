using UnityEngine;
using UnityEngine.UI;

namespace Escoba.Presentation
{
    /// <summary>
    /// Escala el Canvas para que el diseño de referencia (1920×1080) más un margen quepa siempre
    /// entero dentro de la zona segura de la pantalla, sea cual sea su proporción: en pantallas
    /// muy panorámicas (móviles 20:9, navegador con barras) manda la altura y sobra ancho; en
    /// pantallas más cuadradas (tablets 4:3) manda el ancho y sobra alto. El espacio sobrante
    /// queda en los bordes, donde se anclan marcador, menú y créditos.
    /// Sustituye al modo "Scale With Screen Size" (que con mezcla 0,5 dejaba menos de 1080 de alto
    /// en pantallas panorámicas y pegaba los botones a los bordes).
    /// En vertical (<see cref="ScreenOrientationWatcher"/>) usa el diseño de referencia 1080×1920.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class SafeCanvasScaler : MonoBehaviour
    {
        [SerializeField] private Vector2 _referenceResolution = new Vector2(1920f, 1080f);
        [SerializeField] private Vector2 _portraitReferenceResolution = new Vector2(1080f, 1920f);

        [Tooltip("Orientación de la interfaz; sin él se usa siempre el diseño horizontal.")]
        [SerializeField] private ScreenOrientationWatcher _watcher;

        [Tooltip("Margen mínimo (unidades de referencia) entre el diseño y el borde de la zona segura.")]
        [SerializeField, Min(0f)] private float _margin = 24f;

        private CanvasScaler _scaler;
        private Canvas _canvas;
        private Rect _lastSafe;
        private Vector2Int _lastScreen;
        private UiOrientation _lastOrientation;

        /// <summary>Margen mínimo en unidades de referencia.</summary>
        public float Margin => _margin;

        /// <summary>Diseño de referencia de <paramref name="orientation"/>.</summary>
        public Vector2 ReferenceFor(UiOrientation orientation)
        {
            return orientation == UiOrientation.Portrait ? _portraitReferenceResolution : _referenceResolution;
        }

        /// <summary>
        /// Factor de escala para que <paramref name="reference"/> + 2·<paramref name="margin"/>
        /// quepa en <paramref name="safeSizePixels"/>.
        /// </summary>
        public static float ComputeScale(Vector2 safeSizePixels, Vector2 reference, float margin)
        {
            float width = reference.x + (2f * margin);
            float height = reference.y + (2f * margin);
            if (safeSizePixels.x <= 0f || safeSizePixels.y <= 0f || width <= 0f || height <= 0f)
            {
                return 1f;
            }

            return Mathf.Min(safeSizePixels.x / width, safeSizePixels.y / height);
        }

        private void OnEnable()
        {
            _scaler = GetComponent<CanvasScaler>();
            _canvas = GetComponent<Canvas>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            if (_watcher != null)
            {
                _watcher.Changed += OnOrientationChanged;
            }

            Apply();
        }

        private void OnDisable()
        {
            if (_watcher != null)
            {
                _watcher.Changed -= OnOrientationChanged;
            }
        }

        private void OnOrientationChanged(UiOrientation orientation)
        {
            // En el mismo fotograma del giro: así la mesa se recoloca ya con la escala nueva.
            Apply();
        }

        private void Update()
        {
            if (_lastSafe != Screen.safeArea || _lastScreen.x != Screen.width || _lastScreen.y != Screen.height
                || _lastOrientation != CurrentOrientation)
            {
                Apply();
            }
        }

        private UiOrientation CurrentOrientation => _watcher != null ? _watcher.Current : UiOrientation.Landscape;

        private void Apply()
        {
            _lastSafe = Screen.safeArea;
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            _lastOrientation = CurrentOrientation;
            if (_scaler == null)
            {
                return;
            }

            Vector2 reference = ReferenceFor(_lastOrientation);
            _scaler.referenceResolution = reference;
            float scale = Mathf.Max(0.01f, ComputeScale(_lastSafe.size, reference, _margin));
            _scaler.scaleFactor = scale;
            if (_canvas != null)
            {
                // CanvasScaler lo aplicaría en su Update, quizá un fotograma después.
                _canvas.scaleFactor = scale;
            }
        }
    }
}
