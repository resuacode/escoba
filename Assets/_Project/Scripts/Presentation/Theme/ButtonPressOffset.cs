using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Escoba.Presentation
{
    /// <summary>
    /// Hunde la etiqueta de un botón unos píxeles mientras se pulsa (acompaña al sprite "pulsado",
    /// que pierde el canto inferior). No usa escala para no chocar con <see cref="ScalableButton"/>.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public sealed class ButtonPressOffset : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private RectTransform _content;
        [SerializeField] private float _offset = 4f;

        private Selectable _selectable;
        private bool _pressed;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            if (_selectable == null)
            {
                _selectable = GetComponent<Selectable>();
            }

            if (_selectable.IsInteractable())
            {
                SetPressed(true);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            SetPressed(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetPressed(false);
        }

        private void OnDisable()
        {
            SetPressed(false);
        }

        private void SetPressed(bool pressed)
        {
            if (_content == null || pressed == _pressed)
            {
                return;
            }

            _pressed = pressed;
            _content.anchoredPosition += new Vector2(0f, pressed ? -_offset : _offset);
        }
    }
}
