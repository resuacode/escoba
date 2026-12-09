namespace Escoba.Presentation
{
    /// <summary>
    /// Regla pura para decidir la orientación de la interfaz a partir del tamaño de la pantalla.
    /// No usa <c>Screen.orientation</c> (poco fiable en WebGL y en ventanas de escritorio): compara
    /// ancho y alto con histéresis, para que una ventana casi cuadrada no oscile entre diseños.
    /// </summary>
    public static class UiOrientationRules
    {
        /// <summary>Cuánto tiene que superar un lado al otro para cambiar de orientación.</summary>
        public const float Hysteresis = 1.05f;

        /// <summary>Orientación inicial, sin histéresis: vertical solo si el alto supera al ancho.</summary>
        public static UiOrientation Initial(float width, float height)
        {
            return height > width ? UiOrientation.Portrait : UiOrientation.Landscape;
        }

        /// <summary>
        /// Orientación para <paramref name="width"/>×<paramref name="height"/> partiendo de
        /// <paramref name="current"/>: pasa a vertical si el alto supera al ancho en un 5 %, vuelve a
        /// horizontal si el ancho supera al alto en un 5 %; entre medias se queda como estaba.
        /// </summary>
        public static UiOrientation FromSize(float width, float height, UiOrientation current)
        {
            if (width <= 0f || height <= 0f)
            {
                return current;
            }

            if (current == UiOrientation.Landscape)
            {
                return height > width * Hysteresis ? UiOrientation.Portrait : UiOrientation.Landscape;
            }

            return width > height * Hysteresis ? UiOrientation.Landscape : UiOrientation.Portrait;
        }
    }
}
