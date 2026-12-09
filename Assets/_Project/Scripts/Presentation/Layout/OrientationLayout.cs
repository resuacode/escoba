using TMPro;
using UnityEngine;

namespace Escoba.Presentation
{
    /// <summary>
    /// Guarda dos colocaciones de este elemento (horizontal y vertical) y aplica la que toca cuando
    /// <see cref="ScreenOrientationWatcher"/> cambia de orientación. Las crea <c>SceneBuilder</c>.
    /// La visibilidad solo debe usarse en elementos que ningún controlador activa o desactiva.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [DisallowMultipleComponent]
    public sealed class OrientationLayout : MonoBehaviour
    {
        [SerializeField] private RectLayout _landscape;
        [SerializeField] private RectLayout _portrait;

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

            if (gameObject.activeSelf != layout.Visible)
            {
                gameObject.SetActive(layout.Visible);
            }
        }

#if UNITY_EDITOR
        /// <summary>Solo editor: fija las dos colocaciones (lo usa el constructor de escenas).</summary>
        public void EditorConfigure(RectLayout landscape, RectLayout portrait)
        {
            _landscape = landscape;
            _portrait = portrait;
        }
#endif
    }
}
