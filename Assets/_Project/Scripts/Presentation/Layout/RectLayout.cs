using System;
using UnityEngine;

namespace Escoba.Presentation
{
    /// <summary>
    /// Colocación de un RectTransform en una orientación: anclas, pivote, posición, tamaño,
    /// visibilidad y, opcionalmente, tamaño de letra (0 = no se toca). La usa
    /// <see cref="OrientationLayout"/>.
    /// </summary>
    [Serializable]
    public struct RectLayout
    {
        public Vector2 AnchorMin;
        public Vector2 AnchorMax;
        public Vector2 Pivot;
        public Vector2 AnchoredPosition;
        public Vector2 SizeDelta;
        public bool Visible;

        [Tooltip("Tamaño de letra del TMP_Text del mismo objeto; 0 = sin cambios.")]
        public float FontSize;

        /// <summary>Copia la colocación actual de <paramref name="rect"/> (visible, sin tamaño de letra).</summary>
        public static RectLayout From(RectTransform rect)
        {
            return new RectLayout
            {
                AnchorMin = rect.anchorMin,
                AnchorMax = rect.anchorMax,
                Pivot = rect.pivot,
                AnchoredPosition = rect.anchoredPosition,
                SizeDelta = rect.sizeDelta,
                Visible = true,
                FontSize = 0f,
            };
        }

        /// <summary>Aplica anclas, pivote, posición y tamaño a <paramref name="rect"/>.</summary>
        public readonly void ApplyTo(RectTransform rect)
        {
            rect.anchorMin = AnchorMin;
            rect.anchorMax = AnchorMax;
            rect.pivot = Pivot;
            rect.sizeDelta = SizeDelta;
            rect.anchoredPosition = AnchoredPosition;
        }
    }
}
