using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Escoba.Presentation
{
    /// <summary>
    /// Información general de la mesa: marcador (hasta 4 bandos), objetivo, ronda, turno, mazo,
    /// indicaciones, suma, botones de jugada y aviso grande ("¡Escoba!"). Solo muestra datos.
    /// La información de cada asiento (nombre, baza, escobas) está en <see cref="SeatPanelView"/>.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        [Header("Marcador (una fila por bando)")]
        [SerializeField] private GameObject[] _scoreRows = new GameObject[4];
        [SerializeField] private TMP_Text[] _scoreNames = new TMP_Text[4];
        [SerializeField] private TMP_Text[] _scoreValues = new TMP_Text[4];
        [Tooltip("Duración del contador al subir los puntos de un bando (s).")]
        [SerializeField] private float _scoreCountDuration = 0.5f;
        [Tooltip("Escala máxima del número en cada paso del contador.")]
        [SerializeField] private float _scorePopScale = 1.35f;

        [Header("Mesa")]
        [SerializeField] private TMP_Text _target;
        [SerializeField] private TMP_Text _round;
        [SerializeField] private TMP_Text _turn;
        [SerializeField] private TMP_Text _deckCount;
        [SerializeField] private Image _deckBack;

        [Header("Jugada")]
        [SerializeField] private TMP_Text _hint;
        [SerializeField] private TMP_Text _sum;
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _undoButton;
        [SerializeField] private Button _menuButton;

        [Header("Aviso")]
        [SerializeField] private CanvasGroup _bannerGroup;
        [SerializeField] private TMP_Text _banner;

        private readonly int[] _shownScores = { -1, -1, -1, -1 };
        private readonly Coroutine[] _scoreCounters = new Coroutine[4];

        /// <summary>Botón de confirmar jugada.</summary>
        public Button PlayButton => _playButton;

        /// <summary>Botón de deshacer selección.</summary>
        public Button UndoButton => _undoButton;

        /// <summary>Botón de menú.</summary>
        public Button MenuButton => _menuButton;

        /// <summary>Dorso del mazo.</summary>
        public void SetBackSprite(Sprite back)
        {
            if (_deckBack != null)
            {
                _deckBack.sprite = back;
                _deckBack.preserveAspect = true;
            }
        }

        /// <summary>Muestra las filas del marcador (nombre y puntos por bando).</summary>
        public void SetScores(System.Collections.Generic.IReadOnlyList<string> names, System.Collections.Generic.IReadOnlyList<int> scores)
        {
            for (int i = 0; i < _scoreRows.Length; i++)
            {
                bool visible = i < names.Count;
                if (_scoreRows[i] != null)
                {
                    _scoreRows[i].SetActive(visible);
                }

                if (!visible)
                {
                    continue;
                }

                if (_scoreNames[i] != null)
                {
                    _scoreNames[i].text = names[i];
                }

                if (_scoreValues[i] != null)
                {
                    SetScore(i, i < scores.Count ? scores[i] : 0);
                }
            }
        }

        /// <summary>Puntos que muestra ahora el marcador para un bando (pruebas).</summary>
        public string ScoreText(int side) => side >= 0 && side < _scoreValues.Length && _scoreValues[side] != null ? _scoreValues[side].text : null;

        /// <summary>
        /// Si los puntos suben, el número cuenta hacia arriba con un pequeño latido por paso
        /// (<see cref="_scoreCountDuration"/> en total); si bajan o es la primera vez, cambia al momento.
        /// </summary>
        private void SetScore(int side, int score)
        {
            if (_scoreCounters[side] != null)
            {
                StopCoroutine(_scoreCounters[side]);
                _scoreCounters[side] = null;
                _scoreValues[side].transform.localScale = Vector3.one;
            }

            int from = _shownScores[side];
            _shownScores[side] = score;
            if (from < 0 || score <= from || !isActiveAndEnabled || _scoreCountDuration <= 0f)
            {
                _scoreValues[side].text = score.ToString();
                return;
            }

            _scoreCounters[side] = StartCoroutine(CountScore(side, from, score));
        }

        private IEnumerator CountScore(int side, int from, int to)
        {
            TMP_Text label = _scoreValues[side];
            Transform target = label.transform;
            int steps = to - from;
            float stepTime = _scoreCountDuration / steps;
            for (int value = from + 1; value <= to; value++)
            {
                label.text = value.ToString();
                Sounds.Play(SoundCue.ScoreTick);
                float time = 0f;
                while (time < stepTime)
                {
                    time += Time.deltaTime;
                    float t = Mathf.Clamp01(time / stepTime);
                    target.localScale = Vector3.one * Mathf.Lerp(_scorePopScale, 1f, t * t);
                    yield return null;
                }
            }

            target.localScale = Vector3.one;
            label.text = to.ToString();
            _scoreCounters[side] = null;
        }

        private void OnDisable()
        {
            for (int i = 0; i < _scoreCounters.Length; i++)
            {
                if (_scoreCounters[i] != null && _scoreValues[i] != null)
                {
                    _scoreValues[i].text = _shownScores[i].ToString();
                    _scoreValues[i].transform.localScale = Vector3.one;
                }

                _scoreCounters[i] = null;
            }
        }

        public void SetDeckCount(int count)
        {
            if (_deckCount != null)
            {
                _deckCount.text = count.ToString();
            }

            if (_deckBack != null)
            {
                _deckBack.enabled = count > 0;
            }
        }

        public void SetTarget(int target) => SetSingle(_target, Localization.Get("game.target", target));

        public void SetRound(int round) => SetSingle(_round, Localization.Get("game.round", round));

        public void SetTurn(string text) => SetSingle(_turn, text);

        /// <summary>Muestra u oculta la indicación al jugador.</summary>
        public void SetHint(string text)
        {
            if (_hint == null)
            {
                return;
            }

            _hint.text = text ?? string.Empty;
            _hint.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        /// <summary>Muestra u oculta la suma de la selección.</summary>
        public void SetSum(string text)
        {
            if (_sum == null)
            {
                return;
            }

            _sum.text = text ?? string.Empty;
            _sum.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        /// <summary>Muestra u oculta los botones de jugada.</summary>
        public void SetPlayControls(bool visible, bool canPlay, bool canUndo)
        {
            if (_playButton != null)
            {
                _playButton.gameObject.SetActive(visible);
                _playButton.interactable = canPlay;
            }

            if (_undoButton != null)
            {
                _undoButton.gameObject.SetActive(visible);
                _undoButton.interactable = canUndo;
            }
        }

        /// <summary>
        /// Muestra un aviso grande durante un tiempo, con fundido y entrada con rebote. Con
        /// <paramref name="emphasis"/> (escoba) el rebote es mayor y el texto late mientras se ve.
        /// </summary>
        public IEnumerator ShowBanner(string text, float duration, bool emphasis = false)
        {
            if (_bannerGroup == null || _banner == null || duration <= 0f)
            {
                yield break;
            }

            _banner.text = text;
            _bannerGroup.gameObject.SetActive(true);
            Transform target = _bannerGroup.transform;
            const float fade = 0.15f;
            float popTime = Mathf.Min(0.35f, duration * 0.4f);
            float from = emphasis ? 0.35f : 0.8f;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float alpha = Mathf.Min(1f, Mathf.Min(time / fade, (duration - time) / fade));
                _bannerGroup.alpha = Mathf.Clamp01(alpha);
                float scale = time < popTime
                    ? Mathf.LerpUnclamped(from, 1f, EaseOutBack(time / popTime))
                    : 1f + (emphasis ? 0.03f * Mathf.Sin((time - popTime) * 9f) : 0f);
                target.localScale = Vector3.one * scale;
                yield return null;
            }

            target.localScale = Vector3.one;
            _bannerGroup.alpha = 0f;
            _bannerGroup.gameObject.SetActive(false);
        }

        /// <summary>Curva con rebote al final (sobrepasa 1 y vuelve).</summary>
        public static float EaseOutBack(float t)
        {
            const float c1 = 1.9f;
            const float c3 = c1 + 1f;
            t = Mathf.Clamp01(t) - 1f;
            return 1f + (c3 * t * t * t) + (c1 * t * t);
        }

        private void Awake()
        {
            if (_bannerGroup != null)
            {
                _bannerGroup.alpha = 0f;
                _bannerGroup.gameObject.SetActive(false);
            }

            SetHint(null);
            SetSum(null);
            SetPlayControls(false, false, false);
        }

        private static void SetSingle(TMP_Text text, string value)
        {
            if (text != null)
            {
                text.text = value;
            }
        }
    }
}
