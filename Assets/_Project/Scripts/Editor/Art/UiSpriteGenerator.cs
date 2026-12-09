using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Escoba.Editor.Art
{
    /// <summary>
    /// Genera los sprites pixel art de la interfaz (<c>Art/UI/*.png</c>: paneles de madera, botones
    /// de papel, campos, deslizadores, adornos) y un tapete por defecto
    /// (<c>Art/Table/table_background.png</c>) con la paleta de docs/escoba_palette.gpl.
    /// Los PNG se commitean y pueden retocarse o sustituirse a mano: este menú los sobrescribe
    /// (salvo el tapete, que solo se crea si no existe). Bordes 9-slice: <see cref="Borders"/>.
    /// </summary>
    public static class UiSpriteGenerator
    {
        public const string UiFolder = "Assets/_Project/Art/UI";
        public const string TableBackgroundPath = "Assets/_Project/Art/Table/table_background.png";

        /// <summary>Unidades del Canvas de referencia por píxel de dibujo (igual que las cartas en mano).</summary>
        public const float PixelScale = 3f;

        /// <summary>Bordes 9-slice (izquierda, abajo, derecha, arriba) en píxeles por nombre de sprite.</summary>
        public static readonly IReadOnlyDictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "panel", new Vector4(9, 9, 9, 9) },
            { "panel_small", new Vector4(7, 7, 7, 7) },
            { "button", new Vector4(4, 6, 4, 4) },
            { "button_hover", new Vector4(4, 6, 4, 4) },
            { "button_pressed", new Vector4(4, 6, 4, 4) },
            { "button_disabled", new Vector4(4, 6, 4, 4) },
            { "button_selected", new Vector4(4, 6, 4, 4) },
            { "button_primary", new Vector4(4, 6, 4, 4) },
            { "button_primary_hover", new Vector4(4, 6, 4, 4) },
            { "button_primary_pressed", new Vector4(4, 6, 4, 4) },
            { "input_field", new Vector4(4, 4, 4, 4) },
            { "frame", new Vector4(4, 4, 4, 4) },
            { "table_slot", new Vector4(5, 5, 5, 5) },
            { "card_shadow", new Vector4(5, 5, 5, 5) },
            { "slider_track", new Vector4(4, 4, 4, 4) },
            { "slider_fill", new Vector4(4, 4, 4, 4) },
            { "slider_handle", Vector4.zero },
            { "divider", Vector4.zero },
        };

        // Paleta (docs/escoba_palette.gpl) y tonos intermedios.
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Ink = new Color32(27, 20, 32, 255);
        private static readonly Color32 Paper = new Color32(244, 234, 210, 255);
        private static readonly Color32 PaperLight = new Color32(255, 250, 236, 255);
        private static readonly Color32 PaperShade = new Color32(217, 201, 163, 255);
        private static readonly Color32 PaperDepth = new Color32(170, 140, 100, 255);
        private static readonly Color32 Gold = new Color32(224, 165, 38, 255);
        private static readonly Color32 GoldLight = new Color32(246, 211, 91, 255);
        private static readonly Color32 GoldDark = new Color32(168, 104, 26, 255);
        private static readonly Color32 GoldDeep = new Color32(118, 70, 20, 255);
        private static readonly Color32 WoodLight = new Color32(184, 146, 98, 255);
        private static readonly Color32 Wood = new Color32(138, 111, 77, 255);
        private static readonly Color32 WoodGrain = new Color32(108, 82, 55, 255);
        private static readonly Color32 WoodShadow = new Color32(80, 58, 40, 255);
        private static readonly Color32 FeltDark = new Color32(12, 34, 22, 255);
        private static readonly Color32 FeltPanel = new Color32(20, 54, 34, 255);
        private static readonly Color32 FeltBase = new Color32(31, 82, 51, 255);
        private static readonly Color32 FeltLight = new Color32(38, 94, 59, 255);
        private static readonly Color32 FeltShade = new Color32(26, 72, 45, 255);
        private static readonly Color32 GreenLight = new Color32(127, 196, 106, 255);

        [MenuItem("Escoba/Build/Generate UI Sprites")]
        public static void GenerateAll()
        {
            Directory.CreateDirectory(UiFolder);
            Save("panel", Panel());
            Save("panel_small", PanelSmall());
            Save("button", Button(PaperLight, Paper, PaperShade, PaperDepth, Ink, false));
            Save("button_hover", Button(Color.white, new Color32(252, 246, 228, 255), PaperShade, PaperDepth, Ink, false));
            Save("button_pressed", Button(PaperShade, new Color32(234, 222, 194, 255), PaperShade, PaperDepth, Ink, true));
            Save("button_disabled", Button(new Color32(190, 186, 178, 255), new Color32(170, 166, 158, 255), new Color32(140, 136, 130, 255),
                new Color32(110, 106, 102, 255), new Color32(80, 76, 74, 255), false));
            Save("button_selected", SelectedButton());
            Save("button_primary", Button(new Color32(252, 230, 140, 255), new Color32(236, 184, 60, 255), GoldDark, GoldDeep, Ink, false));
            Save("button_primary_hover", Button(new Color32(255, 240, 170, 255), new Color32(246, 200, 80, 255), GoldDark, GoldDeep, Ink, false));
            Save("button_primary_pressed", Button(GoldDark, new Color32(214, 160, 44, 255), GoldDark, GoldDeep, Ink, true));
            Save("input_field", InputField());
            Save("frame", Frame());
            Save("table_slot", TableSlot());
            Save("card_shadow", CardShadow());
            Save("slider_track", SliderTrack());
            Save("slider_fill", SliderFill());
            Save("slider_handle", SliderHandle());
            Save("divider", Divider());

            if (!File.Exists(TableBackgroundPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(TableBackgroundPath));
                WritePng(TableBackgroundPath, TableBackground());
            }

            AssetDatabase.Refresh();
            Debug.Log("[Escoba] Sprites de UI generados en " + UiFolder);
        }

        [MenuItem("Escoba/Build/Regenerate Table Background (overwrite)")]
        public static void RegenerateTableBackground()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(TableBackgroundPath));
            WritePng(TableBackgroundPath, TableBackground());
            AssetDatabase.Refresh();
        }

        // ---------------------------------------------------------------- Formas

        /// <summary>Madera con veta, filete dorado y fondo de tapete oscuro.</summary>
        private static Pixels Panel()
        {
            Color32[] bands = { Ink, WoodLight, Wood, WoodGrain, WoodShadow, Gold, GoldDark, FeltDark };
            return Banded(32, 32, 3, bands, FeltPanel);
        }

        private static Pixels PanelSmall()
        {
            Color32[] bands = { Ink, WoodLight, Wood, WoodShadow, Gold, FeltDark };
            return Banded(24, 24, 2, bands, FeltPanel);
        }

        /// <summary>Botón con bisel: fila clara arriba, cuerpo y 2 filas de canto abajo (o hundido).</summary>
        private static Pixels Button(Color32 light, Color32 body, Color32 shade, Color32 depth, Color32 outline, bool pressed)
        {
            const int w = 16;
            const int h = 18;
            var p = new Pixels(w, h);
            p.FillRounded(0, 0, w, h, 2, outline);
            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    if (!p.Inside(x, y, w, h, 2) || p.IsEdge(x, y, w, h, 2))
                    {
                        continue;
                    }

                    Color32 color;
                    if (pressed)
                    {
                        color = y == 1 ? depth : y == 2 ? shade : body;
                    }
                    else
                    {
                        color = y == 1 ? light : y >= h - 3 ? (y == h - 2 ? depth : shade) : body;
                    }

                    p.Set(x, y, color);
                }
            }

            return p;
        }

        /// <summary>Botón de opción elegida: papel cálido con doble filete dorado.</summary>
        private static Pixels SelectedButton()
        {
            Pixels p = Button(PaperLight, new Color32(250, 228, 158, 255), PaperShade, PaperDepth, Ink, false);
            const int w = 16;
            const int h = 18;
            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    if (!p.Inside(x, y, w, h, 2) || p.IsEdge(x, y, w, h, 2))
                    {
                        continue;
                    }

                    int d = Math.Min(Math.Min(x - 1, w - 2 - x), Math.Min(y - 1, h - 2 - y));
                    if (d == 0)
                    {
                        p.Set(x, y, GoldDark);
                    }
                    else if (d == 1)
                    {
                        p.Set(x, y, Gold);
                    }
                }
            }

            return p;
        }

        private static Pixels InputField()
        {
            const int w = 16;
            const int h = 16;
            var p = new Pixels(w, h);
            p.FillRounded(0, 0, w, h, 2, WoodShadow);
            p.FillRounded(1, 1, w - 2, h - 2, 1, new Color32(252, 247, 233, 255));
            for (int x = 2; x < w - 2; x++)
            {
                p.Set(x, 1, PaperShade);
            }

            return p;
        }

        /// <summary>Placa blanca con contorno gris: se tiñe (resaltado de carta, turno).</summary>
        private static Pixels Frame()
        {
            Color32[] bands = { new Color32(96, 96, 96, 255), Color.white, Color.white, new Color32(225, 225, 225, 255) };
            return Banded(16, 16, 2, bands, Color.white);
        }

        /// <summary>Hueco hundido en el tapete (zona de mesa, filas de salas).</summary>
        private static Pixels TableSlot()
        {
            Color32[] bands =
            {
                new Color32(GreenLight.r, GreenLight.g, GreenLight.b, 80),
                new Color32(0, 0, 0, 90),
                new Color32(0, 0, 0, 60),
                new Color32(0, 0, 0, 45),
            };
            return Banded(16, 16, 3, bands, new Color32(0, 0, 0, 38));
        }

        private static Pixels CardShadow()
        {
            Color32[] bands = { new Color32(0, 0, 0, 30), new Color32(0, 0, 0, 60), new Color32(0, 0, 0, 90), new Color32(0, 0, 0, 115) };
            return Banded(12, 12, 2, bands, new Color32(0, 0, 0, 130));
        }

        private static Pixels SliderTrack()
        {
            Color32[] bands = { Ink, new Color32(8, 22, 14, 255), new Color32(14, 34, 22, 255) };
            return Banded(12, 10, 1, bands, new Color32(16, 40, 26, 255));
        }

        private static Pixels SliderFill()
        {
            const int w = 12;
            const int h = 10;
            var p = new Pixels(w, h);
            p.FillRounded(0, 0, w, h, 1, Ink);
            p.FillRounded(1, 1, w - 2, h - 2, 0, Gold);
            for (int x = 1; x < w - 1; x++)
            {
                p.Set(x, 1, GoldLight);
                p.Set(x, h - 2, GoldDark);
            }

            return p;
        }

        private static Pixels SliderHandle()
        {
            const int w = 10;
            const int h = 12;
            var p = new Pixels(w, h);
            p.FillRounded(0, 0, w, h, 2, Ink);
            p.FillRounded(1, 1, w - 2, h - 2, 1, Paper);
            for (int x = 2; x < w - 2; x++)
            {
                p.Set(x, 1, PaperLight);
                p.Set(x, h - 2, PaperDepth);
            }

            for (int y = 3; y < h - 3; y++)
            {
                p.Set(4, y, PaperShade);
                p.Set(5, y, PaperShade);
            }

            return p;
        }

        /// <summary>Adorno bajo los títulos: filete dorado con un rombo central y remates.</summary>
        private static Pixels Divider()
        {
            const int w = 72;
            const int h = 9;
            const int cx = 35;
            const int cy = 4;
            var p = new Pixels(w, h);
            for (int x = 6; x < w - 6; x++)
            {
                p.Set(x, cy, Gold);
                p.Set(x, cy + 1, GoldDark);
            }

            foreach (int ex in new[] { 3, w - 4 })
            {
                p.Set(ex, cy, GoldLight);
                p.Set(ex - 1, cy, Gold);
                p.Set(ex + 1, cy, Gold);
                p.Set(ex, cy - 1, Gold);
                p.Set(ex, cy + 1, GoldDark);
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = cx - 5; x <= cx + 6; x++)
                {
                    float dx = Math.Abs(x - (cx + 0.5f));
                    int dy = Math.Abs(y - cy);
                    float d = dx + dy;
                    if (d <= 3.5f)
                    {
                        p.Set(x, y, d <= 1.5f ? GoldLight : Gold);
                    }
                    else if (d <= 4.5f)
                    {
                        p.Set(x, y, Ink);
                    }
                }
            }

            return p;
        }

        /// <summary>
        /// Tapete 720×360: verde con grano tramado y viñeta escalonada (trama ordenada), sin
        /// detalles en los bordes (se recortan según la pantalla, ver docs/ART_GUIDE.md).
        /// </summary>
        private static Pixels TableBackground()
        {
            const int w = 720;
            const int h = 360;
            int[,] bayer = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
            var p = new Pixels(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    uint hash = Hash((uint)x, (uint)y);
                    int grain = (int)(hash % 100);
                    Color32 color = grain < 12 ? FeltShade : grain < 22 ? FeltLight : FeltBase;

                    float dx = (x - (w / 2f)) / (w / 2f);
                    float dy = (y - (h / 2f)) / (h / 2f);
                    float e = (dx * dx * 0.75f) + (dy * dy);
                    float darkness = Mathf.Clamp01((e - 0.35f) / 1.1f) * 4f;
                    int level = (int)darkness;
                    float fraction = darkness - level;
                    if (fraction * 16f > bayer[y & 3, x & 3])
                    {
                        level++;
                    }

                    p.Set(x, y, Darken(color, level * 0.11f));
                }
            }

            return p;
        }

        // ---------------------------------------------------------------- Utilidades

        /// <summary>Rectángulo achaflanado relleno por bandas concéntricas (la 0 es el contorno).</summary>
        private static Pixels Banded(int w, int h, int chamfer, Color32[] bands, Color32 center)
        {
            var p = new Pixels(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (!p.Inside(x, y, w, h, chamfer))
                    {
                        continue;
                    }

                    int d = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                    int cxDist = Math.Min(x, w - 1 - x);
                    int cyDist = Math.Min(y, h - 1 - y);
                    d = Math.Min(d, cxDist + cyDist - chamfer);
                    p.Set(x, y, d < bands.Length ? bands[d] : center);
                }
            }

            return p;
        }

        private static Color32 Darken(Color32 color, float amount)
        {
            float k = 1f - amount;
            return new Color32((byte)(color.r * k), (byte)(color.g * k), (byte)(color.b * k), color.a);
        }

        private static uint Hash(uint x, uint y)
        {
            uint h = (x * 374761393u) + (y * 668265263u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        private static void Save(string name, Pixels pixels)
        {
            WritePng($"{UiFolder}/{name}.png", pixels);
        }

        private static void WritePng(string path, Pixels pixels)
        {
            var texture = new Texture2D(pixels.Width, pixels.Height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels.ToBottomUp());
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        /// <summary>Lienzo de píxeles con origen arriba a la izquierda.</summary>
        private sealed class Pixels
        {
            private readonly Color32[] _data;

            public Pixels(int width, int height)
            {
                Width = width;
                Height = height;
                _data = new Color32[width * height];
                for (int i = 0; i < _data.Length; i++)
                {
                    _data[i] = Clear;
                }
            }

            public int Width { get; }

            public int Height { get; }

            public void Set(int x, int y, Color32 color)
            {
                if (x >= 0 && y >= 0 && x < Width && y < Height)
                {
                    _data[(y * Width) + x] = color;
                }
            }

            /// <summary>Si (x, y) cae dentro de un rectángulo w×h en el origen con esquinas achaflanadas.</summary>
            public bool Inside(int x, int y, int w, int h, int chamfer)
            {
                int cx = Math.Min(x, w - 1 - x);
                int cy = Math.Min(y, h - 1 - y);
                return cx >= 0 && cy >= 0 && cx + cy >= chamfer;
            }

            /// <summary>Si (x, y) es contorno (algún vecino a 4 queda fuera).</summary>
            public bool IsEdge(int x, int y, int w, int h, int chamfer)
            {
                return !Inside(x - 1, y, w, h, chamfer) || !Inside(x + 1, y, w, h, chamfer)
                       || !Inside(x, y - 1, w, h, chamfer) || !Inside(x, y + 1, w, h, chamfer);
            }

            public void FillRounded(int x0, int y0, int w, int h, int chamfer, Color32 color)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        if (Inside(x, y, w, h, chamfer))
                        {
                            Set(x0 + x, y0 + y, color);
                        }
                    }
                }
            }

            public Color32[] ToBottomUp()
            {
                var result = new Color32[_data.Length];
                for (int y = 0; y < Height; y++)
                {
                    Array.Copy(_data, y * Width, result, (Height - 1 - y) * Width, Width);
                }

                return result;
            }
        }
    }
}
