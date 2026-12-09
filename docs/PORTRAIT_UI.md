# Interfaz vertical (móvil en portrait)

Plan del hito **M7**: que el juego se vea y se juegue bien con el móvil en vertical, en **Android** y en la **versión web**, y que se adapte al girar el móvil **en cualquier momento**, también en mitad de una partida. Decisiones tomadas con el autor (2026-12-09):

- **Giro libre siempre**: menús y partida se reacomodan al girar.
- **Alcance**: mesa vertical para **2, 3 y 4 jugadores** (parejas incluidas).
- Sin cambios en Core, AI ni Net: es trabajo de Presentation, App y del constructor de escenas.

## 1. Detección de la orientación

- Componente `ScreenOrientationWatcher` (Presentation/Layout) en el Canvas de cada escena. En cada fotograma compara el ancho y el alto de la pantalla. **No** usa `Screen.orientation`, que no es fiable en WebGL.
- Regla pura y testeable `UiOrientationRules.FromSize(width, height, current)` con histéresis:
  - pasa a vertical si `alto > ancho × 1,05`;
  - vuelve a horizontal si `ancho > alto × 1,05`.

  Así, en ventanas casi cuadradas (escritorio, tablets partidas) no oscila.
- Avisa con el evento `Changed(UiOrientation)`. Los suscriptores se reacomodan en el mismo fotograma.
- Para las pruebas, `ForceOrientation(UiOrientation?)` fija la orientación sin girar el dispositivo.
- No es un singleton estático: se inyecta por inspector desde `SceneBuilder`, como el resto de referencias.

## 2. Escalado y zona segura

- `SafeCanvasScaler` admite dos diseños de referencia:
  - **1920×1080** en horizontal, como hasta ahora;
  - **1080×1920** en vertical, con el mismo margen.

  Elige el diseño según el `ScreenOrientationWatcher`.
- `SafeArea` ya recalcula los márgenes al cambiar la pantalla. Hay que comprobarlo con el notch en vertical, que queda arriba.
- La escala pixel art ×3 de la interfaz y la de las cartas se mantienen.

## 3. Doble maquetación generada por código

- Componente `OrientationLayout` (Presentation/Layout) en cada elemento que cambia. Guarda dos `RectLayout`, uno horizontal y otro vertical, con estos datos:
  - anclas y pivote;
  - posición y tamaño;
  - visibilidad;
  - tamaño de letra opcional.

  Los aplica al cambiar la orientación.
- `SceneBuilder` define la versión horizontal como hoy y añade la vertical con un ayudante del tipo `Portrait(rect, anchor, position, size)`. Los elementos que no lo llaman se quedan igual en las dos orientaciones.
- Donde la estructura cambia de verdad (por ejemplo, dos columnas que pasan a una con desplazamiento), el constructor crea los dos contenedores y `OrientationLayout` activa el que toca. Las referencias de los controladores apuntan a los mismos botones, que se recolocan, para no duplicar lógica.
- Las escenas se siguen regenerando con `Escoba/Build/Rebuild All`. No se editan a mano.

## 4. Mesa en vertical

```
┌───────────────────────┐   2 jugadores           3–4 jugadores
│ Menú      Marcador ▸  │   ─────────────         ─────────────────────────
│  [Rival]  ▭▭▭         │   Rival arriba          Rivales en fila arriba:
│                       │   (ficha + mano)        izquierda · frente · derecha,
│   ┌───────────────┐   │                         cada uno con su ficha
│   │  ▭ ▭ ▭ ▭      │   │   Mesa: 4 cartas        y su mano en fila
│   │  ▭ ▭ ▭        │   │   por fila, hasta 3     (dorsos de 110 px)
│   └───────────────┘   │   filas
│ Baralla 30            │
│ Indicación / suma     │   Mano propia abajo,    Marcador: barra compacta
│     ▭   ▭   ▭         │   cartas de 240 px      arriba, tres líneas con
│ [Ti]  Desfacer Xogar  │                         los bandos en fila
└───────────────────────┘
```

- En vertical, los huecos `Right` y `Left` de `SeatLayout` se colocan arriba a la derecha y arriba a la izquierda, con `Top` en el centro (sus anclas y fichas cambian con `OrientationLayout`; la asignación de asientos no cambia). `SeatLayout.IsVertical(slot, orientation)` devuelve falso en vertical: la mano de los rivales va siempre en fila. Cada rival lleva su ficha encima de su mano.
- `TablePresenter` toma los tamaños de un perfil por orientación (`TableLayoutProfile`):
  - altura de carta propia y de rival;
  - separaciones;
  - cartas por fila en la mesa: 7 en horizontal y 4 en vertical.
- El marcador es una barra de tres líneas junto al botón Menú: objetivo y ronda; turno; y los bandos en fila, repartiéndose el ancho (`HorizontalLayoutGroup` activo solo en vertical).
- El marcador, las fichas de asiento, el mazo, la indicación, la suma y los botones de jugada se recolocan con `OrientationLayout`.
- Los botones de jugada van abajo, a la altura del pulgar, y miden 48 dp o más.

## 5. Girar en mitad de la partida

- Al recibir `Changed`, `TablePresenter.Relayout()` recalcula todas las posiciones (mano propia, manos rivales, mesa, mazo y bazas) y **coloca las cartas al momento**:
  - corta los movimientos en curso y los lleva a su nuevo destino;
  - quita la elevación y el giro.

  Como la mesa ya se pinta a partir de anclas y del estado visual (`_viewerHand`, `_table`, `_backs`), no hay que consultar el motor.
- Si llega un giro mientras se reproduce un evento (reparto, captura, barrido a la baza), la corrutina del evento sigue y sus siguientes movimientos ya usan las anclas nuevas. Lo que estaba a mitad de vuelo se coloca en su destino nuevo.
- La selección en curso (carta elegida y capturas marcadas) se conserva. Un arrastre activo se cancela y la carta vuelve a la mano.
- Las cartas que no están en el modelo también se recolocan: la jugada que se posa sobre las que captura (sobre su sitio nuevo) y las que van a una baza (a la baza en su sitio nuevo), con el tamaño de carta de la orientación nueva.
- `SafeCanvasScaler` aplica la escala nueva en el mismo fotograma del giro (escucha `Changed` y fija `Canvas.scaleFactor`), para que nada se vea un fotograma con la escala vieja.
- Superposiciones que se reacomodan sin perder su estado:
  - pantalla de pase: panel de 1000×900 con textos en varias líneas;
  - resumen de ronda: panel de 1000×900, conceptos a la izquierda y columnas estrechas; `RoundSummaryPanel` recentra las columnas al girar;
  - fin de partida y pausa: ya caben (1000 y 900 de ancho);
  - tutorial: franja a lo ancho arriba, con el texto a la izquierda y los botones a la derecha; tapa la ficha del rival y deja ver su mano, la mesa, la mano propia y los botones de jugada;
  - aviso «¡Escoba!» (recolocado en la fase 2) y partículas (salen de las cartas o de la mesa, que ya están en su sitio).
- Desde la fase 5 todas las escenas giran solas (`_portraitSupported` verdadero en el `ScreenOrientationWatcher` de cada escena).

## 6. Menús en vertical

| Pantalla | Cambio |
|---|---|
| Menú principal | Título arriba (1000 de ancho); botonera en una columna de 820 de ancho justo debajo |
| Nueva partida | Panel de 1000×1600 en una columna: jugadores → modo → asientos → reglas → dificultad; Volver/Comezar abajo |
| Ajustes | Panel de 1000×1560 con la etiqueta encima de cada control |
| Cómo se juega | Texto arriba, ejemplo de cartas a lo ancho (`HowToPlayPanel` reduce las cartas si no caben y recoloca al cambiar de tamaño), pie y navegación abajo en dos filas |
| Créditos | Panel de 1000×1700; el texto cabe entero, también con interfaz grande |
| Online | Entrada en una columna de 1000×1840 (nombre, partida rápida, crear, unirse, salas); en la sala de espera, código, asientos y avisos en columna |
| Pausa, resumen, fin de partida, tutorial | Paneles al ancho de la pantalla; el resumen usa columnas más estrechas |

En pantallas más alargadas que 9:16 (1080×2400) los menús y la mesa quedan centrados con el mismo hueco arriba y abajo; solo el marcador y el botón Menú van pegados arriba. Por eso el título del menú principal se ancla al centro en vertical (si fuera arriba, se separaría de la botonera).

Al final no hizo falta desplazamiento: todo cabe en 1080×1920 con la zona segura. Lo comprueba `Portrait_Menus_FitOnScreenWithoutOverlapping` (PlayMode). La colocación vertical de los menús se declara con `SceneBuilder.PortraitMove` (conserva las anclas de horizontal) y `PortraitRow` (fila de botones).

## 7. Plataformas

- **Android**: en *Player Settings*, permitir el giro también a vertical (`allowedAutorotateToPortrait`) con orientación automática. Si el usuario tiene bloqueado el giro en el sistema, el juego respeta su orientación.
- **Web**: plantilla WebGL propia (`Assets/WebGLTemplates/Escoba`):
  - el canvas ocupa toda la ventana;
  - sin barra de Unity y con `devicePixelRatio`;
  - se redimensiona al girar.

  En iOS/Safari la pantalla completa es limitada, pero el giro funciona dentro del navegador. Hay que revisar que el despliegue en GitHub Pages e itch.io siga funcionando (`docs/CI.md`).
- **Windows**: si la ventana es más alta que ancha, se usa también el diseño vertical.

## 8. Pruebas

- **EditMode:**
  - `UiOrientationRules` (umbrales e histéresis);
  - `SeatLayout` en vertical para 2, 3 y 4 jugadores y parejas;
  - escalado vertical de `SafeCanvasScaler`;
  - todos los `OrientationLayout` de las escenas tienen las dos variantes completas.
- **PlayMode:**
  - en las dos orientaciones, ningún elemento visible se sale de la zona segura y no hay textos sin traducir;
  - partida completa de bots en vertical con 2, 3 y 4 jugadores;
  - giro forzado durante el reparto, durante una captura con la carta en vuelo y con una carta seleccionada: la mesa coincide con el motor (`FindInconsistency`) y la selección se conserva;
  - hot-seat en vertical (pantalla de pase).
- **Manual (`unity-playtest`):** capturas a 1080×1920, 1080×2400, 1200×1920 (tablet) y 1920×1080; Android real; navegador móvil (Chrome Android y Safari iOS).

## 9. Fases

1. **Base**: watcher, reglas de orientación, escalado doble, `OrientationLayout`, ajustes de Android y plantilla WebGL. Tests.
2. **Mesa vertical para 2 jugadores**: perfil de mesa, recolocación de la interfaz de juego. Tests.
3. **Mesa vertical para 3 y 4 jugadores**: rivales en fila arriba, manos rivales en fila y marcador en barra. Tests.
4. **Giro en mitad de la partida**: `Relayout`, animaciones, arrastre, superposiciones. Tests.
5. **Menús**: todas las pantallas de la tabla del punto 6.
6. **QA y documentación**: dispositivos reales, GDD (§8 UX y §10 Arte), ARCHITECTURE, ART_GUIDE (fondo de mesa vertical) y CHANGELOG.

**Riesgos**:
- El fondo de mesa de 720×360 se recorta mucho en vertical. Puede hacer falta una variante vertical de 360×720, que se añadiría a la guía de arte.
- Hay textos largos en gallego y en inglés que en vertical necesitarán autoajuste o salto de línea.
- El giro durante el arrastre en WebGL puede dejar eventos de puntero huérfanos. Hay que cancelarlo de forma explícita.
