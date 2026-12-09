using TMPro;
using UnityEngine;

namespace Escoba.Presentation
{
    /// <summary>
    /// Guarda dos colocaciones de este elemento (horizontal y vertical) y aplica la que toca cuando
    /// <see cref="ScreenOrientationWatcher"/> cambia de orientación. Las crea <c>SceneBuilder</c>.
    /// Solo activa o desactiva el objeto si su visibilidad cambia entre orientaciones (los demás
    /// los sigue mostrando u ocultando su controlador). Puede además encender componentes solo en
    /// vertical (p. ej. un <c>HorizontalLayoutGroup</c> que pone en fila lo que en horizontal va en
    /// columna).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [DisallowMultipleComponent]
    public sealed class OrientationLayout : MonoBehaviour
    {
        [SerializeField] private RectLayout _landscape;
        [SerializeField] private RectLayout _portrait;
        [Tooltip("Si la visibilidad cambia entre orientaciones (si no, no se toca).")]
        [SerializeField] private bool _controlVisibility;
        [Tooltip("Componentes que solo están activos en vertical.")]
        [SerializeField] private Behaviour[] _portraitOnly = System.Array.Empty<Behaviour>();

        /// <summary>Colocación horizontal.</summary>
        public RectLayout Landscape => _landscape;

        /// <summary>Colocación vertical.</summary>
        public RectLayout Portrait => _portrait;

        /// <summary>Colocación de <paramref name="orientation"/>.</summary>
        public RectLayout For(UiOrientation orientation)
        {
            return orientation == UiOrientation.Portrait ? _portrait : _landscape;
        }

        /// <summary>Aplica la colocación de <paramref name="orientation"/> a este elemento.</summary>
        public void Apply(UiOrientation orientation)
        {
            RectLayout layout = For(orientation);
            layout.ApplyTo((RectTransform)transform);
            if (TryGetComponent(out ScalableButton button))
            {
                button.SetBasePosition(layout.AnchoredPosition);
            }

            if (layout.FontSize > 0f && TryGetComponent(out TMP_Text text))
            {
                if (TryGetComponent(out ScalableText scalable))
                {
                    scalable.SetBaseSize(layout.FontSize);
                }
                else
                {
                    text.fontSize = layout.FontSize;
                }
            }

            foreach (Behaviour behaviour in _portraitOnly)
            {
                if (behaviour != null)
                {
                    behaviour.enabled = orientation == UiOrientation.Portrait;
                }
            }

            if (_controlVisibility && gameObject.activeSelf != layout.Visible)
            {
                gameObject.SetActive(layout.Visible);
            }
        }

#if UNITY_EDITOR
        /// <summary>Solo editor: fija las dos colocaciones (lo usa el constructor de escenas).</summary>
        public void EditorConfigure(RectLayout landscape, RectLayout portrait, params Behaviour[] portraitOnly)
        {
            _landscape = landscape;
            _portrait = portrait;
            _controlVisibility = landscape.Visible != portrait.Visible;
            _portraitOnly = portraitOnly ?? System.Array.Empty<Behaviour>();
        }
#endif
    }
}
