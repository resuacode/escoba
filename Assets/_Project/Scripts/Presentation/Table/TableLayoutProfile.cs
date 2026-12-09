using System;
using UnityEngine;

namespace Escoba.Presentation
{
    /// <summary>
    /// Tamaños y separaciones de las cartas en la mesa para una orientación (unidades del Canvas de
    /// referencia: 1920×1080 en horizontal, 1080×1920 en vertical). <see cref="TablePresenter"/>
    /// usa el de la orientación actual.
    /// </summary>
    [Serializable]
    public struct TableLayoutProfile
    {
        [Tooltip("Altura de las cartas de la mano propia y de la mesa.")]
        public float CardHeight;
        [Tooltip("Altura de los dorsos de las manos rivales.")]
        public float OpponentCardHeight;
        public float CardSpacing;
        [Tooltip("Separación entre dorsos rivales en fila (negativa = se solapan).")]
        public float OpponentCardSpacing;
        [Tooltip("Separación entre dorsos rivales en columna (huecos laterales).")]
        public float SideCardSpacing;
        public float RowSpacing;
        public float SelectedLift;
        [Min(1)] public int MaxTableCardsPerRow;

        /// <summary>Perfil horizontal (el de siempre).</summary>
        public static TableLayoutProfile Landscape => new TableLayoutProfile
        {
            CardHeight = 180f,
            OpponentCardHeight = 110f,
            CardSpacing = 14f,
            OpponentCardSpacing = -30f,
            SideCardSpacing = -60f,
            RowSpacing = 16f,
            SelectedLift = 36f,
            MaxTableCardsPerRow = 7,
        };

        /// <summary>Perfil vertical: mano propia más grande y mesa de 4 cartas por fila.</summary>
        public static TableLayoutProfile Portrait => new TableLayoutProfile
        {
            CardHeight = 240f,
            OpponentCardHeight = 110f,
            CardSpacing = 14f,
            OpponentCardSpacing = -30f,
            SideCardSpacing = -60f,
            RowSpacing = 16f,
            SelectedLift = 40f,
            MaxTableCardsPerRow = 4,
        };

        /// <summary>
        /// Altura de las cartas de la mesa según cuántas filas ocupan: enteras hasta 2 filas, a dos
        /// tercios con 3 y algo más pequeñas con 4 o más (solo pasa en vertical, con 13 o más cartas).
        /// </summary>
        public readonly float TableCardHeight(int rows) => rows > 3 ? CardHeight * 0.55f : rows > 2 ? CardHeight * 2f / 3f : CardHeight;

        /// <summary>Filas que ocupan <paramref name="count"/> cartas en la mesa.</summary>
        public readonly int TableRows(int count) => Mathf.CeilToInt(count / (float)Mathf.Max(1, MaxTableCardsPerRow));
    }
}
