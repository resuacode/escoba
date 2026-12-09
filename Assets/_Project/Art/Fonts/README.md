# Fuentes de la interfaz

| Fichero | Uso | Origen |
|---|---|---|
| `AlegreyaSC-Bold-LF.ttf` | Títulos | [Alegreya SC](https://github.com/huertatipografica/Alegreya) (Huerta Tipográfica) |
| `AlegreyaSans-Regular-LF.ttf` | Textos | [Alegreya Sans](https://github.com/huertatipografica/Alegreya-Sans) (Huerta Tipográfica) |
| `AlegreyaSans-Bold-LF.ttf` | Botones | Alegreya Sans |

Licencia: **SIL Open Font License 1.1** (`OFL.txt`). Descargadas de [google/fonts](https://github.com/google/fonts/tree/main/ofl).

**Versión modificada:** las cifras 0‑9 de la tabla `cmap` apuntan a las cifras de caja alta
(característica OpenType `lnum`) en lugar de las cifras elzevirianas por defecto, que en
marcadores y recuentos se confundían con letras ("0" ≈ "o"). Se añadió el sufijo "LF" al nombre
de familia. Se hizo con [fontTools](https://github.com/fonttools/fonttools): para cada cifra se
sustituye el glifo por su sustituto `lnum` del GSUB.

Los assets TMP (`* SDF.asset`, atlas estáticos) y el material con sombra de los títulos los genera
`Escoba → Build → Rebuild All` (`Scripts/Editor/Build/UiThemeBuilder.cs`). Si se añaden textos
con caracteres nuevos, ejecuta `Escoba → Build → Rebuild Font Atlases`.
