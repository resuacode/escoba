# Changelog

Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/); versionado [SemVer](https://semver.org/lang/es/).

## [Unreleased]

## [0.8.0-beta.1] - 2026-12-09

### Added
- **Base de la interfaz vertical (M7, fase 1)**: `ScreenOrientationWatcher` decide horizontal/vertical por ancho y alto con histéresis del 5 % (`UiOrientationRules`; no usa `Screen.orientation`), aplica las colocaciones de cada `OrientationLayout` (anclas, posición, tamaño, visibilidad y tamaño de letra) y avisa con `Changed`. `SafeCanvasScaler` usa el diseño de referencia 1080×1920 en vertical. `SceneBuilder.Portrait(...)` declara la colocación vertical de un elemento. De momento ninguna escena activa el diseño vertical, así que todo se sigue viendo como hasta ahora.
- **Mesa vertical para 2 jugadores (M7, fase 2)**: con el móvil en vertical, rival y su ficha arriba, mesa de 4 cartas por fila en el centro, mano propia más grande (240) abajo con el mazo a su izquierda y la suma a su derecha, y tu ficha y los botones Deshacer/Jugar abajo, a la altura del pulgar. Tamaños por orientación en `TableLayoutProfile`; `TablePresenter.Relayout()` recoloca las cartas al girar. Aún desactivada en la escena hasta completar las superposiciones (fase 4).
- **Mesa vertical para 3 y 4 jugadores (M7, fase 3)**: los rivales van en fila arriba (izquierda, enfrente y derecha), cada uno con su ficha encima de su mano en fila; el marcador pasa a ser una barra de tres líneas junto al botón Menú con los bandos repartiéndose el ancho (nombres de pareja enteros).
- **Giro en mitad de la partida (M7, fase 4)**: al girar, todas las cartas se colocan al momento en su sitio nuevo (también las que van en vuelo, la que se posa sobre las que captura y las que van a una baza), sin giro ni elevación; la carta elegida y las capturas marcadas se conservan y un arrastre en curso se cancela (`CardView.CancelDrag`). Pantalla de pase, resumen de ronda y tutorial tienen diseño vertical; el resumen recentra sus columnas al girar.
- **Menús en vertical (M7, fase 5)**: menú principal, Nueva partida, Ajustes, Cómo se juega, Créditos y Online en una columna que cabe entera en 1080×1920, sin desplazamiento. El juego ya gira solo en todas las escenas, también en mitad de la partida (Android, web y ventanas más altas que anchas en Windows). En Cómo se juega, las cartas de ejemplo se reducen si no caben a lo ancho. En móviles más alargados que 9:16 (p. ej. 1080×2400), título y botonera del menú principal se mantienen juntos y centrados.
- **Plantilla web propia** (`Assets/WebGLTemplates/Escoba`): el juego ocupa toda la ventana del navegador (también en móvil, en cualquier orientación) y se redimensiona al girar; barra de carga con los colores del juego y sin logotipos de Unity.
- **Contador animado en el marcador**: cuando un bando suma puntos, su número cuenta hacia arriba en 0,5 s con un latido y un clic por punto (`HudView`); si baja (partida nueva) cambia al momento.
- **Giro de la carta al jugarla**: vuela a la mesa inclinándose hasta 10° hacia donde se desplaza y llega recta (`CardView.Tilt`).
- **Nuevo aspecto visual (tema de partida de cartas tradicional)**: tapete con grano y viñeta, paneles con marco de madera y filete dorado, botones de papel con bisel (normal/encima/pulsado/desactivado), botón principal dorado, opciones elegidas con doble filete dorado (no solo color), campos, deslizadores y adornos bajo los títulos. Todo en pixel art 9‑slice a la misma escala que las cartas (×3), generado por código (`Escoba/Build/Generate UI Sprites`, `Art/UI/*.png`, sustituibles a mano).
- **Tipografía**: Alegreya SC (títulos, con sombra) y Alegreya Sans (textos y botones), OFL, con cifras de caja alta para que «0» no parezca «o» (`Art/Fonts/README.md`). Atlas TMP estáticos con todos los caracteres de es/gl/en; LiberationSans queda de respaldo.
- **Tema centralizado** `UiTheme` (`Data/UI/UiTheme.asset`): paleta, sprites y fuentes en un solo sitio; lo usan el constructor de escenas y los paneles de opciones.
- **Carta elevada al pasar el ratón** por la mano propia en tu turno (sube, crece un poco y deja la sombra en la mesa); en táctil se eleva mientras el dedo la pulsa o la arrastra. La zona de toque no se mueve, así que no parpadea en el borde.
- Sombra bajo todas las cartas; el marco del jugador en turno late suavemente (fijo en alto contraste); la etiqueta de los botones se hunde al pulsar.

### Changed
- `OrientationLayout` solo activa o desactiva un elemento si su visibilidad cambia entre orientaciones (antes, al girar, podía volver a mostrar botones que el HUD había ocultado) y puede encender componentes solo en vertical.
- `SafeCanvasScaler` aplica la escala nueva en el mismo fotograma del cambio de orientación.
- Android permite girar a vertical (rotación automática: horizontal en los dos sentidos y vertical).
- `MainMenuController`, `OnlineLobbyPanel` y `SettingsPanel` marcan la opción elegida con `UiTheme.MarkChoice` en lugar de colores propios.
- Prefab de carta: `HitArea` (toque) + `Shadow` + `Visual` (`Highlight`, `Face`, `Shade`).
- `Art/Table/table_background.png` existe ya (tapete generado); puede sustituirse por uno dibujado a mano.

## [0.7.0-beta.3] - 2026-12-09

### Added
- **Nivel verificado**: al arrancar, el juego adopta el nivel que guarda el backend, y el host de una sala sustituye el nivel declarado por cada jugador por el verificado (`LobbyHost.SetVerifiedRating`).
- **Baneos remotos**: el cliente descarga `/v1/bans` (`BanList`) y no deja crear ni unirse a salas con un identificador baneado; el host rechaza a baneados (`LobbyError.Banned`); el backend no puntúa partidas con baneados. Se gestionan con `npm run ban`/`unban` en `backend/`. Textos `online.error.banned` en es/gl/en.

## [0.7.0-beta.2] - 2026-12-09

### Added
- **Sustitución por bots al abandonar** (partidas online): si se va un humano y quedan al menos dos (`AbandonmentPolicy`), un bot Medio ocupa su asiento y la partida continúa con un aviso en la mesa; si no, la partida termina como antes. Host y clientes aplican la misma regla. Sin revancha cuando hay un asiento sustituido.
- **Cálculo de ELO** en Core (`EloCalculator`, `RatedPlayer`): ELO inicial 1000, K = 32 por comparación entre bandos con humanos (más rivales, más puntos; proporcional a la diferencia de nivel), media del bando en parejas, los bots no puntúan, quien abandona pierde contra todos y nunca gana, y su compañero no pierde. Aún no se guarda ni se muestra (siguiente paso: almacén local y backend).
- **ELO local de principio a fin** (partidas online): `RatingProfile` guarda nivel, identificador anónimo y secreto del dispositivo; el nivel y el identificador viajan por la sala (`LobbyHello/State/Start`) y se muestran junto al nombre; al terminar se aplica el resultado y se muestra «Nivel ELO: antes → después (±n)». Si el jugador se va, se echa o cierra la aplicación, se cobra la penalización por abandono (al salir de la partida o, como tarde, al volver a abrir el juego). Se pierde la conexión: sin cambios. La revancha parte de los niveles actualizados. Solo puntúan partidas con al menos dos bandos con humanos.
- **Backend de ranking** preparado (`backend/`, Cloudflare Worker + D1, gratuito y sin cuentas): ELO en servidor por identificador anónimo, partidas cerradas por consenso de los informes de los jugadores (`MatchReport`), lista de baneos y pruebas con `node --test` (workflow `backend.yml`). El juego solo lo usa si se rellena `Rating Backend Url` en `GameSettings`; sin URL, el ELO queda en el dispositivo. Pasos de puesta en marcha en `backend/README.md`.

### Changed
- El protocolo de sala lleva ahora nivel e identificador por jugador (no es compatible con la 0.7.0-beta.1: hay que actualizar todos los clientes). `ClientSession` avisa de cada abandono con el evento `SeatAbandoned`; `Interrupted` queda para la marcha del host y la pérdida de conexión. `HostSession` deja de enviar actualizaciones al asiento vacante.

## [0.7.0-beta.1] - 2026-12-03

### Added — M6: red (base)
- **Photon Fusion 2.1.4** importado (`Assets/Photon`). El App ID no se sube al repositorio; CI lo inyecta con el secret `PHOTON_APP_ID` (acción `.github/actions/photon-settings`, ver `docs/CI.md` §5).
- **Capa de red en `Escoba.Net`** (C# puro, independiente de Photon): `INetworkTransport`, `LocalNetwork`, serialización binaria (`NetCodec`), `HostSession`, `ClientSession` y `RemoteController`. El host valida las jugadas remotas y a cada cliente solo le envía los eventos y la vista que su asiento puede ver.
- Core: `PlayerView`, `RoundScore` y `SideRoundScore` se pueden reconstruir desde la red (`InternalsVisibleTo("Escoba.Net")`).
- **Partida online en la escena de juego**: `GameController` funciona como host (asientos remotos con `RemoteController`, jugadas publicadas a los clientes) o como cliente sin motor (`RunOnlineClient`: pinta los eventos del host y envía las jugadas de su asiento). Nuevos `OnlineLink`, `SeatType.Remote` y `MatchConfig.OnlineHost/OnlineClient`.
- Core: `HiddenHandDealtEvent` (a los demás jugadores solo les llega cuántas cartas se reparten).
- **Transporte sobre Photon Fusion** (`Escoba.Net.Photon`): `FusionTransport` y `FusionSessionLauncher`. Usa datos fiables dirigidos a un jugador en vez de RPC (sin límite de 512 bytes); el Master Client es el host y se anuncia a los demás. Prueba de integración explícita contra Photon Cloud.
- **Jugar online (menú)**: el botón «Jugar online» abre un panel para crear una sala (2-4 jugadores, individual o parejas, reglas), unirse con un código de 5 caracteres y esperar en la sala; el anfitrión empieza cuando hay al menos otro jugador y la IA ocupa los asientos libres. Los nombres de los jugadores se ven en la mesa. Textos en es/gl/en.
- Net: `RoomCode`, `LobbyHost`, `LobbyClient`, mensajes de sala y `ReadyMessage`; el host espera a que todos hayan cargado la partida antes de repartir.
- **Listado de salas abiertas** en el panel «Jugar online»: hasta 4 salas con el nombre del anfitrión, nº de jugadores, individual o parejas, reglas, plazas ocupadas y un botón «Unirse». Las salas se publican como propiedades de sesión de Photon y se ocultan al empezar la partida (`RoomInfo`, `FusionRoomProperties`, `FusionRoomBrowser`).
- Tests: `NetProtocolTests` y `OnlineMatchTests` (38) y `OnlineGamePlayTests` (4, PlayMode con red en memoria). `LobbyTests`, `OnlineConfigTests` y `OnlineMenuPlayTests`. Total: 291 EditMode + 20 PlayMode.
- **Desconexiones online**: si un jugador abandona o se pierde la conexión, la partida termina sin ganador y todos los demás ven un aviso («X ha abandonado la partida», «El anfitrión ha abandonado la partida» o «Se ha perdido la conexión con la sala») con el botón de volver al menú. El host avisa a los clientes con `AbandonedMessage`; `ClientSession.Interrupted` y `GameController.Interruption` exponen el motivo y el asiento (base para un futuro ranking y para sustituir al jugador por un bot). Textos en es/gl/en. 6 tests (`DisconnectionTests`).
- **Tiempo por turno online** (45 s, ajustable en `GameSettings`): el jugador ve la cuenta atrás en su turno; si se agota, juega un bot Medio por él. Un jugador remoto que deja pasar dos turnos seguidos es expulsado de la partida (los demás reciben el aviso); el host nunca se expulsa a sí mismo. El resumen de ronda online se cierra solo a los 20 s.
- **Revancha online**: la pantalla final pide la revancha (botón «Esperando a los demás…»); cuando todos los jugadores humanos la piden, el host recarga la partida con los mismos jugadores y la misma conexión. Si alguien se va, la revancha se desactiva. `HostSession.Detach`, `RematchMessage`, `RematchStartMessage`.
- **Partida rápida**: botón en «Jugar online». Se une a una sala rápida con plaza libre o, si no hay, crea una de 2 jugadores individual con las reglas por defecto que empieza sola al llegar el rival (`RoomInfo.Quick`, propiedad de sesión `q`).
- **Verificación de partidas online sin servidor**: antes de repartir el host se compromete con la semilla (hash + sal) y al terminar revela semilla y jugadas; cada cliente reproduce la partida con el motor y comprueba que la semilla es la prometida, que todas las jugadas son legales y que los eventos que recibió son los que le correspondían. La pantalla final indica «Partida verificada» o un código de fallo para informar (`MatchAuditLog`, `MatchAuditor`, `AuditResult`). No detecta que el host mire las manos ni que elija una semilla favorable.
- **Nombres de jugador**: solo letras latinas (con tildes, ñ, ç, ª, º), cifras y espacios; filtro de palabras ofensivas en es/gl/en (`NameFilter`) aplicado a todo nombre propio o recibido por red, incluido el listado de salas; el panel online avisa si tu nombre no está permitido. Nuevo ajuste «Ocultar nombres de otros jugadores».
- Tests: `RematchAndKickTests` (7), `AuditTests` (11) y `NameFilterTests`. Total: 360 EditMode.

### Fixed
- **Online: «La sala no responde» al unirse con un código.** Fusion no indica quién envía un dato fiable (el jugador del callback es el receptor), así que el cliente se tomaba a sí mismo por el host. Ahora cada mensaje lleva el id del emisor (`SenderFraming`); además el cliente pregunta activamente quién es el host y repite el saludo a la sala hasta recibir respuesta.

## [0.6.0] - 2026-11-30
Tutorial guiado interactivo (M5).

### Added — M5: tutorial guiado
- **Tutorial guiado** (botón «Tutorial» en el menú; gallego «Titorial», término confirmado en el DRAG): partida real 1 contra 1 con cartas fijas y jugada obligada en cada paso (captura simple, combinación de tres cartas, captura obligatoria y escoba). Cuadro de mensajes a la izquierda de la mesa, cartas resaltadas, aviso al tocar una carta no permitida y botón para salir. La IA rival hace jugadas fijas y, al terminar, se vuelve al menú.
- Core: `ScriptedDeal` y `GameEngine.CreateScripted` (primera ronda con reparto fijo; sigue siendo determinista).
- App: `TutorialScript`, `TutorialStep`, `TutorialRunner`, `TutorialPanel` y `MatchConfig.Tutorial`.
- Presentation: `TablePresenter.SetGuide` (bloqueo y resaltado de la jugada guiada).
- Textos del tutorial en es, gl y en.
- Tests: `ScriptedDealTests` y `TutorialScriptTests` (EditMode) y `TutorialPlayTests` (PlayMode, tutorial completo en la escena real). Total: 216 EditMode + 13 PlayMode.

### Changed
- Los botones del menú principal son algo más bajos (84 px) para que quepa el del tutorial.

## [0.5.0] - 2026-11-25
Pulido (M5): ajustes, pausa, efectos de sonido y música, «Cómo se juega», créditos, animaciones y partículas, accesibilidad y mejor encaje en pantallas panorámicas. Gallego como idioma por defecto.

### Added — M5: pantallas panorámicas, sonido al pasar el ratón y guía de arte
- **Sonido sutil al pasar el ratón** por las cartas de la mano (solo ratón, no en táctil; `SoundCue.CardHover`).
- **Fondo de mesa opcional**: si existe `Art/Table/table_background.png`, el menú y la mesa lo usan a pantalla completa recortando lo que sobre (`GameSettings.TableBackground`, `TableArtPostprocessor`).
- `docs/ART_GUIDE.md`: tamaños y formatos de cartas, dorso, fondo de mesa, icono (y adaptativo de Android), pantalla de arranque e imágenes de itch.io.
- Tests `SafeCanvasScalerTests` (6 proporciones de pantalla). Total: 198 EditMode + 12 PlayMode.

### Fixed
- En pantallas más panorámicas que 16:9 (móviles 20:9, navegador con barras) los botones de arriba y abajo quedaban pegados al borde o cortados: el Canvas dejaba menos de 1080 de alto de diseño. Ahora `SafeCanvasScaler` escala para que el diseño de 1920×1080 más un margen de 24 quepa siempre entero en la zona segura, y `SafeArea` deja ese margen interior.

### Added — M5: accesibilidad y medidor de rendimiento
- **Alto contraste (daltonismo)** en Ajustes: cartas que se pueden llevar con borde blanco, carta seleccionada en naranja intenso, bordes más gruesos y cartas no elegibles más oscuras; el resaltado ya no depende solo del tono (`AccessibilityOptions`, `CardView`).
- **Interfaz grande** en Ajustes (activada por defecto en móvil): textos hasta un 20 % más grandes sin salirse de su caja (`ScalableText`) y botones Jugar, Deshacer y Menú un 25 % más grandes (`ScalableButton`).
- **Medidor de rendimiento oculto**: tocar 5 veces la versión del menú muestra FPS (medios y mínimos) y el tiempo de decisión de la IA (último y máximo) (`PerfOverlay`, `PerfStats`). Para medir en móvil y web.
- Tests: `Accessibility_DefaultsDependOnPlatformAndPersist` (EditMode) y `Accessibility_HighContrastAndLargeUi_ApplyInGame` (PlayMode). Total: 190 EditMode + 12 PlayMode.

### Changed
- Los interruptores de Ajustes (pantalla completa, alto contraste, interfaz grande) muestran «Sí/No» (gl: «Si/Non»).

### Fixed
- `UiFactory.SetField` no guardaba valores `Vector2`/`float` (quedaban a cero en las escenas generadas).

### Added — M5: animaciones y partículas
- **Partículas de interfaz** (`UiParticles`, `ParticleStyle`): destellos dorados y confeti con gravedad y giro, hechos con imágenes de uGUI (los `ParticleSystem` no se ven en un Canvas de pantalla). Usan tiempo de juego, así que se congelan en pausa.
- **Escoba**: destellos y confeti sobre la mesa, sonido y aviso con entrada con rebote y latido (1,4 s).
- **Siete de oros**: al llevárselo, la carta late, suelta destellos, suena y aparece un aviso corto «¡Siete de oros!».
- **Resumen de ronda animado**: entra con fundido y rebote, y las filas aparecen de una en una con sonido cuando dan puntos. «Siguiente ronda» durante la animación la completa al instante. Sigue la velocidad de animación elegida.
- **Fin de partida**: el título entra con rebote y, si gana un humano, destellos y tres oleadas de confeti desde las esquinas.
- Efectos de sonido nuevos `GoldSeven` y `ScoreTick`; `CardView.Punch`; `HudView.ShowBanner` con rebote (`EaseOutBack`).
- Test `Effects_ParticlesExpireAndRoundSummaryRevealsAllRows` (PlayMode). Total: 189 EditMode + 11 PlayMode.

### Added — M5: «Cómo se juega» y créditos
- **Cómo se juega** (menú principal y pausa): 10 páginas (objetivo, valor de las cartas, turno, captura obligatoria, escoba, fin de ronda, puntos, setenta, jugadores y parejas, controles) con ejemplos dibujados con la baraja activa, así que se actualizan solos al cambiar las cartas (`HowToPlayGuide`, `HowToPlayPage`, `HowToPlayPanel`).
- **Créditos** (en gallego, *Autoría*): botón abajo a la izquierda del menú con la autoría y licencias de cartas, sonidos y música (crédito CC-BY de Kevin MacLeod) (`CreditsPanel`).
- Tests: `HowToPlayGuideTests` (textos, cartas distintas y ejemplos que suman 15) y `Menu_HowToPlayAndCredits_ShowEveryPageTranslated` (PlayMode). Total: 189 EditMode + 10 PlayMode.

### Added — M5: ajustes, pausa y sonido
- Panel **Ajustes** (menú principal y pausa): idioma (galego, español, English), volumen de música y de efectos, velocidad de las animaciones (lenta, normal, rápida) y pantalla completa (escritorio y web). Cada cambio se aplica al momento y se guarda; sin cambios no se escribe ninguna preferencia (`UserSettings`, `SettingsPanel`).
- **Pausa** en la partida (botón "Menú"): continuar, ajustes o salir al menú avisando de que se pierde la partida. Mientras está abierta se detiene el juego (`PausePanel`).
- **Efectos de sonido** con el pack *Casino Audio* de Kenney (CC0): barajar, repartir, jugar carta, llevarse cartas, escoba, mostrar la mano, fin de ronda, fin de partida y clic en los botones (`AudioService`, `AudioLibrary`, `SoundCue`, `Sounds`, `ButtonClickSound`). Preparado para música de fondo en bucle (`Assets/_Project/Audio/Music/`).
- **Música de fondo**: *Lobby Time* en el menú y, en cada partida, una pista al azar entre *Local Forecast – Slower*, *Bossa Antigua*, *Cool Vibes* (Kevin MacLeod, CC-BY 4.0) y *Chill lofi* (omfgdude/qubodup, CC0), que enlaza con otra distinta al terminar. Cambios de pista con fundido cruzado (sin silencios al repetir) que sigue funcionando en pausa. Créditos en `Audio/Music/License.txt`, README y notas de cada release.
- `AudioImportPostprocessor`: importación automática del audio (música Vorbis 0,4 comprimida en memoria y carga en segundo plano; efectos mono descomprimidos al cargar).
- Tests: `UserSettingsTests` y `AudioLibrary_HasClipsForEverySoundCue` (EditMode); `Settings_ChangesApplyAndPersist_PauseFreezesAndResumes` (PlayMode). Total: 186 EditMode + 9 PlayMode.
- Workflow manual `itch.yml` (*itch.io (manual)*): sube a itch.io los ficheros de una release ya publicada, sin recompilar.

### Changed
- **Idioma por defecto: gallego** (antes español, o inglés si el sistema estaba en inglés). La preferencia del jugador se sigue recordando entre sesiones.
- El botón "Idioma" del menú principal pasa a ser **Ajustes**.
- La carpeta `Art/Cards/Spanish/` se importa con el perfil *pixel art* (filtro Point, sin compresión), como Kenney.
- Acciones de GitHub actualizadas a sus versiones con Node 24 (`checkout@v7`, `cache@v6`, `upload-artifact@v7`, `download-artifact@v8`, `configure-pages@v6`, `upload-pages-artifact@v5`, `deploy-pages@v5`): sin avisos de Node 20 obsoleto.

### Fixed
- `release.yml`: butler se descarga de `broth.itch.zone` (el dominio `broth.itch.ovh` ya no resuelve y hacía fallar el paso de itch.io de la `v0.4.0`).

## [0.4.0] - 2026-11-24
Primera versión publicada: Escoba jugable contra la IA (Fácil, Media y Difícil) o en un mismo dispositivo, de 2 a 4 jugadores y por parejas, en español, gallego e inglés.

### Added — CI/CD
- GitHub Actions con GameCI: `ci.yml` (tests EditMode + PlayMode en cada push/PR), `web-dev.yml` (WebGL a GitHub Pages `/dev/` tras cada CI verde en `master`) y `release.yml` (etiqueta `vX.Y.Z` → builds WebGL, Windows y Android APK, release de GitHub con notas del CHANGELOG, web estable en la raíz de Pages e itch.io opcional).
- `docs/CI.md` (configuración: secrets de Unity, Pages en `resuacode.es/escoba`, itch.io, keystore de Android) y skill `/release`.
- Etiqueta de versión en el menú principal (`VersionLabel`).

### Changed
- Player Settings: compañía `resuacode`, identificador `es.resuacode.escoba` (antes el de la plantilla), versión `0.4.0` (`versionCode` 400) y WebGL con *Decompression Fallback* activado (necesario en GitHub Pages).

### Added — M4: IA Media y Difícil
- `MediumBot`: heurística con pesos configurables (`HeuristicWeights`): escobas, siete de oros, sietes, oros, cartas y mejora de la setenta; penaliza dejar escoba o sietes/oros al rival.
- `HardBot`: conteo de cartas no vistas (`BotKnowledge`) y muestreo Monte Carlo de la mano del siguiente rival para restar su mejor respuesta.
- `MoveScoring`, `BotGuard`, `BotTournament`/`TournamentResult` y menú `Escoba/AI/Run Balance Tournament` (tabla Markdown para el GDD).
- Dificultades Media y Difícil disponibles en "Nueva partida".
- Balance (400 partidas): Medio gana al Fácil el 98,5 %; Difícil gana al Medio el 80 %; ~0,16 ms por decisión del Difícil en editor.
- Tests: `BotTests` (comportamiento, legalidad en partidas completas, probabilidades) y `BalanceTests` (`[Category("Slow")]`); las partidas automáticas de PlayMode usan Fácil, Medio y Difícil.

### Fixed
- Salir al menú (botón "Menú") durante el turno de un humano lanzaba `MissingReferenceException` al recolocar la mano con la escena ya descargada. `TablePresenter.EndHumanTurn` ya no toca la parte visual si la escena está destruida. Test de regresión `Game_LeavingToMenuMidTurnOrMidAnimation_DoesNotThrow`.

### Added — M3: hot-seat, 3-4 jugadores y parejas
- "Jugar en este dispositivo" activado. "Nueva partida" permite elegir 2, 3 o 4 jugadores, individual o por parejas (con 4) y Humano/IA en cada asiento (al menos un humano).
- Pantalla de pase opaca antes de cada turno humano cuando hay varios humanos, con la última jugada ("X jugó el 5 de copas y se llevó 2 cartas"); la mano solo se ve durante el turno de su dueño.
- La mesa se dibuja desde el jugador que mira (siempre abajo) y rota al cambiar de jugador; manos ajenas arriba o en columna a los lados; ficha por asiento con nombre, baza, escobas, "Reparte" y resalte de turno.
- Parejas: marcador "Pareja 1 (Tú y IA 3)", resumen de ronda con hasta 4 columnas, "¡Ha ganado tu pareja!".
- Nombres: "Tú"/"Rival" (1 contra 1), "IA n", "Jugador n", "Pareja n" en es/gl/en.
- `SeatLayout`, `SeatPanelView`, `PassScreenPanel`, `PlayerNaming`, `SeatType`; `MatchConfig` con asientos y parejas.
- Tests: `SeatLayoutTests`, `MatchSetupTests` (EditMode); partidas completas 2/3/4/parejas y `HotSeat_PassScreenHidesHandsAndSwitchesViewer` (PlayMode).
- Nombres de jugador: campo de texto por asiento humano en "Nueva partida" (texto de ayuda = nombre por defecto, máx. 12 caracteres). Se usan en la ficha, el marcador, la pantalla de pase, el resumen y el final; nombres repetidos se distinguen con el número de asiento.
- `PlayerNameRules` (Core, reutilizable en online): recorta espacios, limita a 12 caracteres y elimina `< > { } |` y caracteres de control.
- "Nueva partida" recuerda la última configuración (jugadores, parejas, asientos) por separado para "contra la IA" y "en este dispositivo"; los nombres se comparten (`SetupPreferences`).
- Tests: `PlayerNamesTests` (EditMode) y `Menu_PlayerNames_AreUsedInGameAndRemembered` (PlayMode, restaura las preferencias al terminar).

### Changed
- `HudView` pasa a mostrar un marcador de hasta 4 bandos; la información de cada jugador vive en `SeatPanelView`.
- `TablePresenter` admite N asientos y cambiar de jugador que mira (`SetViewer`, `SetViewerHandRevealed`).
- Menú movido arriba a la izquierda y marcador arriba a la derecha; mazo abajo a la izquierda.

### Added — M2: mesa 2D 1 contra 1 contra la IA
- Escena `Game` jugable: reparto animado, mano propia, dorsos del rival, mesa, mazo, bazas, escobas, marcador, turno, aviso "¡Escoba!", resumen de ronda y fin de partida con revancha.
- Interacción con ratón y táctil: seleccionar carta (las capturas posibles se resaltan y el resto se oscurece), marcar cartas de la mesa, suma "x/15", botones Jugar/Deshacer, doble toque y arrastre a la mesa para jugar directamente.
- Menú principal y panel "Nueva partida" (Clásica 21, Rápida 15, Larga 31; dificultad Fácil) con selector de idioma.
- Localización propia en JSON: español, gallego (revisado con el DRAG y las Normas RAG 2012; ver `docs/LOCALIZATION.md`) e inglés.
- `GameController` (bucle de partida), `IPlayerController` con `HumanLocalController` y `AIController`, `TablePresenter`, `HudView`, `PlaySelection`, `CardView`, `CardSkin`, `RulesPreset`, `GameSettings`, `AppContext`, `SafeArea`.
- Herramientas de editor: `Escoba/Build/Rebuild All` (assets por defecto + escenas + prefab de carta), `Escoba/Cards/Generate Card Skin...`, `Escoba/Cards/Validate Active Card Skin`.
- Recursos esenciales de TextMeshPro importados.
- Tests: `PlaySelectionTests`, `LocalizationTests`, `ProjectAssetsTests` (EditMode) y `GameSmokeTests` (PlayMode). Total: 126 EditMode + 2 PlayMode.

### Changed
- `PlayerSettings.runInBackground = true` (la partida sigue sin foco; necesario también para probar con el editor en segundo plano).

### Added — M1: núcleo de reglas
- `Escoba.Core`: `Card`, `Suit`, `Deck`, `Pcg32Random`, `RulesConfig`, `GameState`, `GameEngine`, `LegalMoves`, `Setenta`, `RoundScorer`, `PlayerView`, comandos (`PlayCardCommand`, `StartNextRoundCommand`) y eventos de partida.
- Reglas implementadas: reparto 3+4, escoba en el reparto (15 o 30), captura a 15 con elección de combinación, captura obligatoria, escobas, última jugada, mesa al último que captura, puntuación (escobas, cartas, oros, siete de oros, setenta clásica, bonificaciones opcionales), fin de partida sin empate en cabeza, 2-4 jugadores y parejas.
- `Escoba.AI`: `IBotStrategy` y `EasyBot`.
- 96 tests EditMode: cartas, RNG, reglas, capturas, motor, puntuación/setenta, vista filtrada y simulaciones bot-vs-bot (determinismo e invariantes en 2, 3 y 4 jugadores).

### Added — M0: setup
- `CLAUDE.md` con directrices del proyecto (convenciones, arquitectura, flujo de trabajo, MCP, tests, git).
- Skills de Claude Code: `escoba-rules`, `unity-feature`, `unity-test`, `unity-playtest`, `escoba-ai`, `net-ready-check`, `card-skin`, `gdd`, `update-docs`.
- Paquete MCP for Unity (`com.coplaydev.unity-mcp` v10.0.0) y `.mcp.json` con el servidor `unityMCP`.
- Estructura `Assets/_Project` con ensamblados `Escoba.Core`, `Escoba.AI`, `Escoba.Net`, `Escoba.Presentation`, `Escoba.App`, `Escoba.Editor` y de tests.
- `ArchitectureTests`: Core, AI y Net no referencian Unity.
- Documentación: README, GDD, ARCHITECTURE, ROADMAP, CARD_ART_REPLACEMENT.
- Cartas Kenney (CC0) convertidas a baraja española (41 PNG de 42×60, nombres `oros_01.png`…`dorso.png`) en `Assets/_Project/Art/Cards/Kenney/`; el resto del pack se descarta.
- Herramientas de editor: `KenneyCardImporter` (menú `Escoba/Cards/Import Kenney Pack...`) y `CardTexturePostprocessor`.
- Escenas `Boot`, `MainMenu` y `Game` (cámara, Canvas 1920×1080 adaptable, EventSystem con Input System) en build settings.
- Player Settings: nombre de producto "Escoba", orientación móvil solo horizontal.

### Removed
- Contenido de la plantilla URP (`TutorialInfo`, `Readme.asset`, `SampleScene`, `SampleSceneProfile`).

### Changed
- Reglas: el punto de sietes pasa a ser la **Setenta clásica** (una carta por palo, 7 > 6 > 1 > 5 > 4 > 3 > 2 > figuras; empate configurable). Se elimina la variante "más sietes".
- GDD 0.2.0: móvil solo en horizontal; recomendación de Photon Fusion 2 (Shared Mode); notas de arte pixel art de Kenney.
- GDD 0.3.0: **captura obligatoria** por defecto; online con **Photon Fusion 2 (Shared Mode)**; localización con **sistema propio JSON + `LocalizedText`**.
