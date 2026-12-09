# Roadmap

Estado: **M0–M4 completados, M5 casi completo (versión 0.6.0); M6 en curso; M7 en pruebas en dispositivos (0.8.0-beta.1)** · Última actualización: 2026-12-09

## M0 — Setup del proyecto
- [x] CLAUDE.md, skills de proyecto y `.mcp.json`
- [x] Paquete MCP for Unity en `Packages/manifest.json`
- [x] Estructura `Assets/_Project` y asmdefs (Core, AI, Net, Presentation, App, Editor, Tests)
- [x] Test de arquitectura (`ArchitectureTests`)
- [x] README, GDD, ARCHITECTURE, ROADMAP, CARD_ART_REPLACEMENT, CHANGELOG
- [x] Paquete MCP instalado y servidor HTTP respondiendo en `localhost:8080/mcp` (2026-11-23)
- [x] Herramientas `unityMCP` disponibles en la sesión de Claude Code (2026-11-23)
- [x] `ArchitectureTests` en verde vía MCP (3/3, 2026-11-23)
- [x] Importar cartas Kenney (CC0) en `Art/Cards/Kenney/`
- [x] Cartas Kenney recortadas y renombradas a convención española (41 PNG); resto del pack eliminado
- [x] `CardTexturePostprocessor` (ajustes de importación automáticos) y `KenneyCardImporter`
- [x] Limpiar contenido de plantilla y crear escenas `Boot`, `MainMenu`, `Game` (en build settings)
- [x] Orientación móvil solo horizontal en Player Settings
- [x] Commit inicial

## M1 — Core de reglas + tests
- [x] `Card`, `Suit`, `Deck`, `IRandom` / `Pcg32Random`
- [x] `RulesConfig` (los presets como ScriptableObject pasan a M2, junto a la UI de configuración)
- [x] `GameState`, comandos, `GameEngine` (reparto, escoba de mano, turno, capturas, escobas, fin de ronda y partida)
- [x] `LegalMoves`, `Setenta`, `RoundScorer` (todas las variantes y bonificaciones)
- [x] `PlayerView` filtrada y eventos con marca de privacidad (`IsPrivateTo`)
- [x] Tests de los casos límite de `escoba-rules` §9 + determinismo + invariantes (96 tests EditMode en verde, 2026-11-23)
- [x] Bot Fácil (`EasyBot`) y simulación bot‑vs‑bot en EditMode

## M2 — Mesa 2D 1v1 PvE
- [x] `RulesPreset` (ScriptableObject) → `RulesConfig`: Clásica 21, Rápida 15, Larga 31
- [x] `CardSkin` + `CardSkinGenerator` (menú) + skin Kenney validado (40/40)
- [x] Escena `Game`: mesa, manos, mazo, bazas, marcador (uGUI responsive, safe area)
- [x] Selección de carta y combinación (clic/toque, doble toque, arrastre a la mesa)
- [x] Reproducción de eventos con animaciones básicas y comprobación mesa ↔ motor
- [x] Resumen de ronda y fin de partida (revancha / menú)
- [x] Menú principal y configuración de partida (presets, dificultad)
- [x] Localización propia: `LocalizationService`, `LocalizedText`, `es.json`, `gl.json` (revisado con el DRAG), `en.json` y tests
- [x] Escenas generadas por código (`Escoba/Build/Rebuild All`)
- [x] 126 tests EditMode + 2 PlayMode (partida completa bot‑vs‑bot en la escena real) en verde (2026-11-23)
- [ ] Pendiente de M5: arte de mesa definitivo, iconos y revisión en resoluciones móviles reales

## M3 — Hot‑seat, 3‑4 jugadores y parejas
- [x] Varios `HumanLocalController` + pantalla de pase opaca con la última jugada; mano oculta fuera de tu turno
- [x] Mesa para 2, 3 y 4 jugadores (`SeatLayout`: el que mira siempre abajo, el siguiente a su derecha) con fichas de asiento (`SeatPanelView`)
- [x] Parejas: baza compartida, marcador "Pareja n (miembros)", resumen y fin de partida por bandos
- [x] Mezcla humanos/IA por asiento en "Nueva partida" (número de jugadores, individual/por parejas, Humano/IA por asiento)
- [x] Textos nuevos en es/gl/en (gallego revisado con el DRAG)
- [x] 141 tests EditMode + 6 PlayMode (partidas completas 2/3/4/parejas y hot-seat) en verde (2026-11-23)
- [x] Nombres de jugador en "Nueva partida" (máx. 12 caracteres, saneados con `PlayerNameRules`) y recuerdo de la última configuración por modo (`SetupPreferences`)
- [x] 159 tests EditMode + 7 PlayMode en verde (2026-11-23)

## M4 — IA Media y Difícil
- [x] Heurística Media con pesos configurables (`HeuristicWeights`, `MoveScoring`)
- [x] Difícil con conteo de cartas y Monte Carlo (`BotKnowledge`, `HardBot`)
- [x] Torneos de balance (`BotTournament`, menú `Escoba/AI/Run Balance Tournament`) y tabla en GDD §9: Medio 98,5 % vs Fácil, Difícil 80 % vs Medio
- [x] Dificultades Media y Difícil activadas en "Nueva partida"
- [x] 178 tests EditMode (incl. `BotTests`, `BalanceTests`) + 8 PlayMode en verde (2026-11-23)
- [ ] Pendiente (M5): medir tiempos en móvil/WebGL; valorar un Fácil algo más fuerte según playtests

## CI/CD (entre M4 y M5)
- [x] Tests automáticos en cada push/PR (`ci.yml`)
- [x] Web de pruebas en GitHub Pages `/dev/` tras cada CI verde en `master` (`web-dev.yml`)
- [x] Releases por etiqueta con WebGL, Windows y Android APK + web estable + itch.io (`release.yml`)
- [x] Secrets de Unity, regla `v*` del entorno github-pages e itch.io configurados (2026-11-24)
- [x] Keystore de Android generado (fuera del repo), *Custom Keystore* activado y sus 4 secrets en GitHub (2026-11-24)
- [x] Pages: origen GitHub Actions + HTTPS; web en `resuacode.es/escoba/` (estable) y `resuacode.es/escoba/dev/` (pruebas)
- [x] Primera ejecución de CI y Web (dev): tests en verde y web de pruebas funcionando (2026-11-24)
- [ ] Primera release **`v0.4.0`** (M0–M4 + CI/CD): etiqueta creada el 2026-11-24; pendiente de comprobar release, web estable e itch.io
- [ ] iOS: fuera de CI por ahora

## M5 — Pulido
- [x] Pantalla de ajustes (idioma, volúmenes, velocidad, pantalla completa) con persistencia; gallego por defecto (2026-11-25)
- [x] Pausa en partida con aviso al salir (2026-11-25)
- [x] Efectos de sonido (Kenney *Casino Audio*, CC0) (2026-11-25)
- [x] Música de fondo: tema de menú + 4 pistas de partida al azar con fundido cruzado (2026-11-25)
- [x] Animación destacada de "¡Escoba!" y del siete de oros, partículas, resumen de ronda y fin de partida animados (2026-11-25)
- [x] Accesibilidad: alto contraste (daltonismo), interfaz grande (textos y botones de jugada; por defecto en móvil) (2026-11-25)
- [x] Medidor de rendimiento oculto (5 toques en la versión) (2026-11-25)
- [x] Probado en Android (v0.4.0): funciona y la IA Difícil no tarda (2026-11-25)
- [x] Encaje en pantallas panorámicas y navegador móvil: diseño completo con margen dentro de la zona segura (`SafeCanvasScaler`) (2026-11-25)
- [x] Guía de tamaños de arte (`docs/ART_GUIDE.md`) y soporte de fondo de mesa (2026-11-25)
- [x] Versión **0.5.0** (2026-11-25)
- [ ] Arte propio (cartas, icono, arranque, fondo de mesa): lo prepara el autor siguiendo `docs/ART_GUIDE.md`
- [ ] Créditos (necesarios si la música es CC-BY)
- [x] "Cómo se juega" (10 páginas con ejemplos) y Créditos/Autoría (2026-11-25)
- [x] Tutorial guiado interactivo: partida con reparto fijo y jugada obligada en 6 pasos (2026-11-30)
- [x] Versión **0.6.0** con el tutorial guiado (2026-11-30)
- [ ] Builds Windows, Android, iOS, WebGL y optimización
- [ ] Sustitución por la baraja española propia
- [x] Lavado de cara de la interfaz: tema `UiTheme` pixel art (madera, papel, dorado), fuentes Alegreya, carta elevada al pasar el ratón o pulsarla, sombras y marco de turno que late (2026-12-09)
- [x] Contador animado en el marcador y giro de la carta al jugarla (2026-12-09)

## M6 — Online con Photon Fusion 2 (Shared Mode)
- [x] Instalar Fusion 2.1.4, crear App ID (plan gratuito: 100 CCU, una app) y revisar límites: RPC de 512 bytes por defecto (2026-12-02)
- [x] App ID fuera del repo (`.gitignore`) e inyectado en CI con el secret `PHOTON_APP_ID` (`docs/CI.md` §5)
- [x] Capa de red sin Photon en `Escoba.Net`: protocolo binario, `HostSession`, `ClientSession`, `RemoteController`, red en memoria; 37 tests (partidas de 2-4 jugadores idénticas a las locales, sin filtrar información oculta, jugadas ilegales rechazadas, abandono) (2026-12-02)
- [x] Modo cliente en `GameController` (mesa sin motor local) y host con `RemoteController`; 4 tests PlayMode con red en memoria (host 2-3 jugadores, cliente 2 y 4) (2026-12-02)
- [x] `Escoba.Net.Photon`: `FusionTransport` y `FusionSessionLauncher` (datos fiables dirigidos, Master Client como host); prueba de integración con Photon Cloud: un runner crea la sala y es el host (2026-12-02)
- [ ] Probar a mano el intercambio de una partida entre dos instancias reales sobre Photon
- [x] Salas por código: `RoomCode`, `LobbyHost` / `LobbyClient`, panel «Jugar online» (crear/unirse/sala de espera), arranque sincronizado y nombres de jugador (2026-12-02)
- [x] Partida rápida: se une a una sala rápida abierta o crea una que empieza sola al llegar el rival (2026-12-02)
- [x] Tiempo por turno online (45 s), bot Medio al agotarse y expulsión tras 2 turnos seguidos sin jugar (2026-12-02)
- [x] Revancha online con los mismos jugadores (2026-12-02)
- [x] Verificación de partidas online sin servidor (compromiso de semilla + reproducción en los clientes) para detectar trampas del host (2026-12-02)
- [x] Nombres: solo letras latinas y cifras, filtro de palabras ofensivas y ajuste para ocultar nombres ajenos (2026-12-02)
- [ ] Baneos remotos sin backend: identificador estable por dispositivo y lista de baneados en un JSON de GitHub Pages (decisión: sin servidor dedicado ni cuentas)
- [x] Desconexión: la partida se interrumpe sin ganador y se avisa al resto (`MatchInterruption`, `AbandonedMessage`) (2026-12-02)
- [x] Con más de 2 jugadores, el que abandona se sustituye por un bot Medio si quedan al menos dos humanos (`AbandonmentPolicy`) (2026-12-03)
- [x] Cálculo de ELO en Core: inicial 1000, K 32 por par de bandos, parejas por media, bots fuera, abandono = derrota (`EloCalculator`) (2026-12-03)
- [x] ELO local: perfil guardado, intercambio de nivel e identificador en la sala, resultado y penalización por abandono (también si se cierra la app) y nota en pantalla (2026-12-09)
- [x] Backend de ranking escrito y probado en local (`backend/`: Worker + D1, consenso de informes, baneos); cliente HTTP en el juego (2026-12-09)
- [ ] Desplegar el backend (cuenta de Cloudflare, `backend/README.md`), poner la URL en `GameSettings` y probarlo con dos jugadores
- [x] Cliente: nivel verificado del backend al arrancar y en la sala (el host lo sustituye) y baneos remotos por `/v1/bans` en cliente, host y backend (2026-12-09)
- [ ] Cómo localizar el identificador de un jugador problemático (botón «Copiar ID» o denuncias); de momento se busca a mano en `players`
- [ ] Reconexión y reinicio de ronda si cae el Master Client
- [x] Menús online y textos es/gl/en (gallego revisado con el DRAG: anfitrión, agardar, sala) (2026-12-02)

## M7 — Interfaz vertical (móvil en portrait)
Versión de pruebas: **0.8.0-beta.1** (2026-12-09), con el nuevo aspecto visual y la interfaz vertical.
Diseño y decisiones en [PORTRAIT_UI.md](PORTRAIT_UI.md): giro libre en cualquier momento (también en mitad de la partida), mesa vertical para 2, 3 y 4 jugadores, Android y web.
- [x] **Fase 1 · Base**: `ScreenOrientationWatcher` + `UiOrientationRules` (histéresis), `SafeCanvasScaler` con referencia 1080×1920, `OrientationLayout` y ayudante `Portrait(...)` en `SceneBuilder`, giro a vertical en Android y plantilla WebGL a ventana completa; tests EditMode. Hecho 2026-12-09; el diseño vertical se activa escena a escena (`_portraitSupported` del vigía) a partir de la fase 2
- [x] **Fase 2 · Mesa 2 jugadores**: `TableLayoutProfile` por orientación (cartas de 220 px, 4 por fila en la mesa), marcador, fichas, mazo, indicaciones y botones recolocados; partida bot-vs-bot en vertical. Hecho 2026-12-09 (cartas propias de 240 px; el marcador compacto pasa a la fase 3)
- [x] **Fase 3 · Mesa 3-4 jugadores**: rivales en fila arriba (los huecos Derecha/Izquierda se recolocan arriba a los lados y `SeatLayout.IsVertical(slot, orientación)` pone sus manos en fila), marcador en barra de tres líneas con los bandos repartiéndose el ancho, parejas. Hecho 2026-12-09
- [x] **Fase 4 · Giro en mitad de la partida**: `TablePresenter.Relayout()` (cartas en vuelo a su nuevo destino, selección conservada, arrastre cancelado), superposiciones (pase, resumen, fin, pausa, tutorial, avisos); tests de giro durante reparto y captura. Hecho 2026-12-09; el giro automático en la escena de juego se activa con la fase 5 (Ajustes y Cómo se juega se abren desde la pausa)
- [x] **Fase 5 · Menús**: menú principal, Nueva partida, Ajustes, Cómo se juega, Créditos y Online en una columna (sin desplazamiento: todo cabe); giro automático activado en todas las escenas. Hecho 2026-12-09
- [ ] **Fase 6 · QA y documentación**:
  - [x] Capturas en el editor a 1080×1920, 1080×2400, 1200×1920 (tableta) y 1920×1080, con giro en mitad de la partida (2026-12-09)
  - [x] Fondo de mesa: vale el actual (se recorta a una franja central); variante vertical solo si se dibuja un fondo con adornos
  - [x] GDD, ARCHITECTURE, ART_GUIDE, README y CHANGELOG (2026-12-09)
  - [ ] Android real, Chrome Android y Safari iOS
