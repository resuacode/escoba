using System;
using System.Collections;
using Escoba.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Escoba.Presentation
{
    /// <summary>
    /// Carta en pantalla (uGUI). Muestra cara o dorso a través de un <see cref="CardSkin"/>,
    /// se resalta, se anima entre posiciones y notifica toques y arrastres. No conoce las reglas.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class CardView : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Image _image;
        [SerializeField] private Image _highlight;
        [SerializeField] private Image _shade;

        [Header("Elevación (hover o pulsación)")]
        [Tooltip("Parte visual que se eleva (cara, resaltado y sombreado). La zona de toque no se mueve.")]
        [SerializeField] private RectTransform _visual;
        [Tooltip("Sombra sobre la mesa; se queda abajo al elevar la carta.")]
        [SerializeField] private Image _shadow;
        [SerializeField] private float _liftHeight = 18f;
        [SerializeField] private float _liftScale = 1.04f;
        [SerializeField] private float _liftDuration = 0.1f;
        [SerializeField] private Vector2 _shadowOffset = new Vector2(4f, -6f);
        [SerializeField] private Vector2 _liftedShadowOffset = new Vector2(8f, -10f);
        [SerializeField] private float _shadowAlpha = 0.8f;
        [SerializeField] private float _liftedShadowAlpha = 0.55f;
        [SerializeField] private Color _candidateColor = new Color(0.35f, 0.85f, 1f, 0.9f);
        [SerializeField] private Color _selectedColor = new Color(1f, 0.85f, 0.2f, 1f);

        [Header("Alto contraste (no depende solo del color)")]
        [SerializeField] private Color _contrastCandidateColor = Color.white;
        [SerializeField] private Color _contrastSelectedColor = new Color(1f, 0.42f, 0f, 1f);
        [SerializeField] private float _borderWidth = 8f;
        [SerializeField] private float _contrastBorderWidth = 15f;
        [SerializeField] private float _shadeAlpha = 0.45f;
        [SerializeField] private float _contrastShadeAlpha = 0.72f;

        private CardHighlight _currentHighlight;

        private CardSkin _skin;
        private RectTransform _rect;
        private Coroutine _move;
        private Coroutine _lift;
        private Coroutine _tilt;
        private float _liftAmount;
        private Canvas _canvas;

        /// <summary>Toque o clic sobre la carta.</summary>
        public event Action<CardView, PointerEventData> Clicked;

        /// <summary>Empieza un arrastre.</summary>
        public event Action<CardView> DragStarted;

        /// <summary>Termina un arrastre.</summary>
        public event Action<CardView, PointerEventData> DragEnded;

        /// <summary>El puntero entra en la carta (ratón por encima, o inicio de un toque).</summary>
        public event Action<CardView, PointerEventData> PointerEntered;

        /// <summary>El puntero sale de la carta.</summary>
        public event Action<CardView, PointerEventData> PointerExited;

        /// <summary>Se pulsa la carta (botón del ratón o dedo).</summary>
        public event Action<CardView, PointerEventData> PointerPressed;

        /// <summary>Se suelta la pulsación que empezó en la carta.</summary>
        public event Action<CardView, PointerEventData> PointerReleased;

        /// <summary>Si la carta está (o va a quedar) elevada por hover o pulsación.</summary>
        public bool Lifted { get; private set; }

        /// <summary>Parte visual elevable (pruebas).</summary>
        public RectTransform Visual => _visual;

        /// <summary>RectTransform de la carta.</summary>
        public RectTransform Rect => _rect != null ? _rect : (_rect = (RectTransform)transform);

        /// <summary>Carta mostrada (null para dorsos anónimos, p. ej. la mano del rival).</summary>
        public Card? Card { get; private set; }

        /// <summary>Si muestra la cara.</summary>
        public bool FaceUp { get; private set; }

        /// <summary>Permite arrastrar la carta.</summary>
        public bool DragEnabled { get; set; }

        /// <summary>Destino del último movimiento (o posición fijada).</summary>
        public Vector2 Destination { get; private set; }

        /// <summary>Indica si está en movimiento animado.</summary>
        public bool IsMoving => _move != null;

        /// <summary>Configura la carta.</summary>
        public void Bind(CardSkin skin, Card? card, bool faceUp, float height)
        {
            _skin = skin;
            Card = card;
            Vector2 native = skin.NativeSize;
            Rect.sizeDelta = new Vector2(height * native.x / native.y, height);
            SetFaceUp(faceUp);
            SetHighlight(CardHighlight.None);
            SetDimmed(false);
            SetLifted(false, false);
            StopTilt();
            DragEnabled = false;
        }

        /// <summary>Cambia el tamaño manteniendo la proporción de la baraja.</summary>
        public void SetHeight(float height)
        {
            Vector2 native = _skin != null ? _skin.NativeSize : new Vector2(2f, 3f);
            Rect.sizeDelta = new Vector2(height * native.x / native.y, height);
        }

        /// <summary>Muestra cara o dorso.</summary>
        public void SetFaceUp(bool faceUp)
        {
            FaceUp = faceUp && Card.HasValue;
            if (_skin == null)
            {
                return;
            }

            _image.sprite = FaceUp ? _skin.GetFace(Card.Value) : _skin.Back;
        }

        /// <summary>Resaltado actual.</summary>
        public CardHighlight Highlight => _currentHighlight;

        /// <summary>Color del resaltado actual (pruebas).</summary>
        public Color HighlightColor => _highlight != null ? _highlight.color : Color.clear;

        /// <summary>
        /// Resalta la carta. En alto contraste (<see cref="AccessibilityOptions.HighContrast"/>) usa
        /// blanco para las candidatas y naranja intenso para la seleccionada, con un borde más grueso.
        /// </summary>
        public void SetHighlight(CardHighlight highlight)
        {
            _currentHighlight = highlight;
            if (_highlight == null)
            {
                return;
            }

            bool contrast = AccessibilityOptions.HighContrast;
            _highlight.enabled = highlight != CardHighlight.None;
            _highlight.color = highlight == CardHighlight.Selected
                ? (contrast ? _contrastSelectedColor : _selectedColor)
                : (contrast ? _contrastCandidateColor : _candidateColor);
            float border = contrast ? _contrastBorderWidth : _borderWidth;
            RectTransform rect = _highlight.rectTransform;
            rect.offsetMin = new Vector2(-border, -border);
            rect.offsetMax = new Vector2(border, border);
        }

        /// <summary>Oscurece la carta (no seleccionable).</summary>
        public void SetDimmed(bool dimmed)
        {
            if (_shade != null)
            {
                _shade.enabled = dimmed;
                Color color = _shade.color;
                color.a = AccessibilityOptions.HighContrast ? _contrastShadeAlpha : _shadeAlpha;
                _shade.color = color;
            }
        }

        /// <summary>Coloca la carta sin animación.</summary>
        public void SnapTo(Vector2 position)
        {
            StopMove();
            Destination = position;
            Rect.anchoredPosition = position;
        }

        /// <summary>Mueve la carta con animación (ease-out) tras un retraso opcional.</summary>
        public void MoveTo(Vector2 position, float duration, float delay = 0f)
        {
            StopMove();
            Destination = position;
            if (!isActiveAndEnabled || (duration <= 0f && delay <= 0f))
            {
                Rect.anchoredPosition = position;
                return;
            }

            _move = StartCoroutine(MoveRoutine(position, duration, delay));
        }

        /// <summary>
        /// Gira la carta en vuelo: se inclina hasta <paramref name="degrees"/> a mitad del
        /// recorrido y vuelve a quedar recta al llegar (p. ej. al jugarla a la mesa).
        /// </summary>
        public void Tilt(float degrees, float duration)
        {
            StopTilt();
            if (isActiveAndEnabled && duration > 0f && !Mathf.Approximately(degrees, 0f))
            {
                _tilt = StartCoroutine(TiltRoutine(degrees, duration));
            }
        }

        private IEnumerator TiltRoutine(float degrees, float duration)
        {
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / duration);
                transform.localRotation = Quaternion.Euler(0f, 0f, degrees * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }

            transform.localRotation = Quaternion.identity;
            _tilt = null;
        }

        private void StopTilt()
        {
            if (_tilt != null)
            {
                StopCoroutine(_tilt);
                _tilt = null;
            }

            transform.localRotation = Quaternion.identity;
        }

        /// <summary>Late una vez (crece y vuelve a su tamaño), p. ej. al capturar el siete de oros.</summary>
        public void Punch(float scale, float duration)
        {
            if (isActiveAndEnabled && duration > 0f)
            {
                StartCoroutine(PunchRoutine(scale, duration));
            }
        }

        private IEnumerator PunchRoutine(float scale, float duration)
        {
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / duration);
                transform.localScale = Vector3.one * (1f + ((scale - 1f) * Mathf.Sin(t * Mathf.PI)));
                yield return null;
            }

            transform.localScale = Vector3.one;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.dragging)
            {
                return;
            }

            Clicked?.Invoke(this, eventData);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            PointerEntered?.Invoke(this, eventData);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            PointerExited?.Invoke(this, eventData);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            PointerPressed?.Invoke(this, eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            PointerReleased?.Invoke(this, eventData);
        }

        /// <summary>
        /// Eleva la parte visual de la carta (sube, crece un poco y deja la sombra abajo) o la
        /// devuelve a su sitio. No mueve la carta ni su zona de toque: no interfiere con la
        /// colocación de la mano ni provoca parpadeos al pasar el ratón por el borde.
        /// </summary>
        public void SetLifted(bool lifted, bool animate = true)
        {
            if (Lifted == lifted && _lift == null && Mathf.Approximately(_liftAmount, lifted ? 1f : 0f))
            {
                return;
            }

            Lifted = lifted;
            if (_lift != null)
            {
                StopCoroutine(_lift);
                _lift = null;
            }

            if (!animate || !isActiveAndEnabled || _liftDuration <= 0f)
            {
                ApplyLift(lifted ? 1f : 0f);
                return;
            }

            _lift = StartCoroutine(LiftRoutine(lifted ? 1f : 0f));
        }

        private IEnumerator LiftRoutine(float target)
        {
            float start = _liftAmount;
            float time = 0f;
            float duration = _liftDuration * Mathf.Abs(target - start);
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(time / duration);
                float eased = 1f - ((1f - t) * (1f - t));
                ApplyLift(Mathf.Lerp(start, target, eased));
                yield return null;
            }

            ApplyLift(target);
            _lift = null;
        }

        private void ApplyLift(float amount)
        {
            _liftAmount = amount;
            if (_visual != null)
            {
                _visual.anchoredPosition = new Vector2(0f, _liftHeight * amount);
                _visual.localScale = Vector3.one * Mathf.Lerp(1f, _liftScale, amount);
            }

            if (_shadow != null)
            {
                _shadow.rectTransform.anchoredPosition = Vector2.Lerp(_shadowOffset, _liftedShadowOffset, amount);
                Color color = _shadow.color;
                color.a = Mathf.Lerp(_shadowAlpha, _liftedShadowAlpha, amount);
                _shadow.color = color;
            }
        }

        /// <summary>Indica si la carta se está arrastrando ahora.</summary>
        public bool IsDragging { get; private set; }

        /// <summary>
        /// Corta un arrastre en curso (p. ej. al girar la pantalla): el resto de eventos de ese
        /// arrastre se ignoran y la carta queda donde la coloque la mesa.
        /// </summary>
        public void CancelDrag()
        {
            IsDragging = false;
        }

        /// <summary>
        /// Vuelve a la postura de reposo al momento: sin movimiento en curso, sin giro y sin
        /// elevación (la colocación la decide luego la mesa).
        /// </summary>
        public void ResetPose()
        {
            StopMove();
            StopTilt();
            if (Lifted)
            {
                SetLifted(false, false);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!DragEnabled)
            {
                return;
            }

            IsDragging = true;

            StopMove();
            transform.SetAsLastSibling();
            DragStarted?.Invoke(this);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!DragEnabled || !IsDragging)
            {
                return;
            }

            if (_canvas == null)
            {
                _canvas = GetComponentInParent<Canvas>();
            }

            float scale = _canvas != null ? _canvas.scaleFactor : 1f;
            Rect.anchoredPosition += eventData.delta / scale;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!DragEnabled || !IsDragging)
            {
                return;
            }

            IsDragging = false;

            DragEnded?.Invoke(this, eventData);
        }

        private void OnEnable()
        {
            AccessibilityOptions.Changed += ApplyAccessibility;
        }

        private void OnDisable()
        {
            IsDragging = false;
            _move = null;
            _tilt = null;
            transform.localRotation = Quaternion.identity;
            if (_lift != null)
            {
                _lift = null;
                ApplyLift(Lifted ? 1f : 0f);
            }

            AccessibilityOptions.Changed -= ApplyAccessibility;
        }

        private void ApplyAccessibility()
        {
            SetHighlight(_currentHighlight);
            if (_shade != null)
            {
                SetDimmed(_shade.enabled);
            }
        }

        private void StopMove()
        {
            if (_move != null)
            {
                StopCoroutine(_move);
                _move = null;
            }
        }

        private IEnumerator MoveRoutine(Vector2 target, float duration, float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            Vector2 start = Rect.anchoredPosition;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float t = Mathf.Clamp01(time / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                Rect.anchoredPosition = Vector2.LerpUnclamped(start, target, eased);
                yield return null;
            }

            Rect.anchoredPosition = target;
            _move = null;
        }
    }
}
