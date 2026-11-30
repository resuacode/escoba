using System;
using Escoba.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Escoba.App
{
    /// <summary>
    /// Cuadro de mensajes del tutorial guiado (columna izquierda de la mesa): paso actual, texto,
    /// botón "Siguiente" en los pasos informativos, aviso si se toca una carta no permitida y botón
    /// para salir al menú. Solo muestra y avisa: la lógica del guion vive en <see cref="TutorialRunner"/>.
    /// </summary>
    public sealed class TutorialPanel : MonoBehaviour
    {
        private const float NoticeSeconds = 2.5f;

        [SerializeField] private GameObject _content;
        [SerializeField] private LocalizedText _progress;
        [SerializeField] private LocalizedText _body;
        [SerializeField] private GameObject _notice;
        [SerializeField] private Button _nextButton;
        [SerializeField] private LocalizedText _nextLabel;
        [SerializeField] private Button _exitButton;

        private Action _onNext;
        private float _noticeUntil;

        private void Awake()
        {
            _nextButton.onClick.AddListener(OnNextClicked);
            _exitButton.onClick.AddListener(ExitToMenu);
        }

        private void Update()
        {
            if (_notice.activeSelf && Time.unscaledTime >= _noticeUntil)
            {
                _notice.SetActive(false);
            }
        }

        /// <summary>Muestra un paso informativo con botón; <paramref name="onNext"/> se llama al pulsarlo.</summary>
        public void ShowInfo(int step, int total, string messageKey, string buttonKey, Action onNext)
        {
            Show(step, total, messageKey);
            _onNext = onNext;
            _nextLabel.Set(buttonKey);
            _nextButton.gameObject.SetActive(true);
        }

        /// <summary>Muestra una instrucción de jugada (sin botón: avanza al hacer la jugada).</summary>
        public void ShowInstruction(int step, int total, string messageKey)
        {
            Show(step, total, messageKey);
            _onNext = null;
            _nextButton.gameObject.SetActive(false);
        }

        /// <summary>Aviso breve: "haz la jugada que se indica".</summary>
        public void ShowBlockedNotice()
        {
            _notice.SetActive(true);
            _noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        /// <summary>Oculta el cuadro.</summary>
        public void Hide()
        {
            _onNext = null;
            _notice.SetActive(false);
            _content.SetActive(false);
        }

        private void Show(int step, int total, string messageKey)
        {
            _content.SetActive(true);
            _notice.SetActive(false);
            _progress.Set("tutorial.progress", step, total);
            _body.Set(messageKey);
        }

        private void OnNextClicked()
        {
            Action next = _onNext;
            _onNext = null;
            next?.Invoke();
        }

        private static void ExitToMenu()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
        }
    }
}
