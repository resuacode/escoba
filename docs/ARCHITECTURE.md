# Arquitectura

Objetivo: una lógica de juego **determinista, testeable y sin Unity** que sirva igual para PvE, hot‑seat y online (Photon), con una capa de presentación uGUI intercambiable.

## Ensamblados
```mermaid
flowchart TB
  Core[Escoba.Core<br/>C# puro]
  AI[Escoba.AI<br/>C# puro] --> Core
  Net[Escoba.Net<br/>C# puro] --> Core
  Pres[Escoba.Presentation<br/>uGUI, Input System] --> Core
  App[Escoba.App<br/>bootstrap, escenas, SOs] --> Core & AI & Net & Pres
  Ed[Escoba.Editor<br/>solo editor] --> Core & Pres & App
  TE[Tests.EditMode] --> Core & AI & Net
  TP[Tests.PlayMode] --> App
  NP[Escoba.Net.Photon<br/>M6] -.-> Net
```
- `Core`, `AI`, `Net` tienen `noEngineReferences: true`; `ArchitectureTests` lo verifica.
- Carpeta: `Assets/_Project/Scripts/<Ensamblado>/`.

## Modelo del Core (implementado en M1)
Carpeta `Assets/_Project/Scripts/Core/`, namespace `Escoba.Core`.

| Tipo | Responsabilidad |
|---|---|
| `Card` (struct) | `Id` (0‑39 = palo·10 + ordinal), `Suit`, `Rank` (1‑7, 10, 11, 12), `Value` (1‑10), `SetentaStrength` |
| `Deck` | Las 40 cartas ordenadas y barajado Fisher‑Yates con `IRandom` |
| `IRandom` / `Pcg32Random` | RNG determinista PCG32 con estado serializable (`State`, `Increment`, `FromState`) |
| `RulesConfig` | Opciones de reglas (ver `escoba-rules` §8); `Validate()` comprueba que el mazo se reparte exacto |
| `GameState` | Manos, mesa, mazo, bazas y escobas por bando, puntuaciones, fase, repartidor, turno, último que capturó; `ComputeHash()` (FNV‑1a) y `TotalCardCount()`. Solo el motor lo modifica (miembros `internal`) |
| `IGameCommand` | `PlayCardCommand { Seat, CardId, CaptureIds }` (vacío = dejar carta) y `StartNextRoundCommand` |
| `GameEngine` | `CreateScripted(rules, seed, ScriptedDeal)` (primera ronda con cartas fijas: tutorial), `StartGame()`, `Validate(cmd) → CommandValidation`, `Apply(cmd) → IReadOnlyList<GameEvent>` (lanza `InvalidCommandException`), `GetView(seat)` |
| `LegalMoves` | Capturas posibles de una carta y jugadas legales de un asiento (respeta la captura obligatoria) |
| `Setenta` / `RoundScorer` | Setenta clásica y puntuación de ronda (funciones puras) |
| `PlayerView` / `SideView` | Instantánea de lo visible para un asiento: mano propia, mesa, recuentos, bazas públicas, puntuaciones |
| `GameEvent` | `RoundStarted`, `HandDealt` (privado), `TableDealt`, `DealerTableEscoba`, `CardPlayed`, `CardsCaptured` (con `IsEscoba`), `TurnChanged`, `TableAwardedToLastCapturer`, `RoundScored`, `GameOver`. `IsPrivateTo` indica si solo un asiento debe verlo |

Decisiones:
- Las **bazas son públicas** en la `PlayerView`: cada carta capturada estuvo boca arriba en la mesa. Lo oculto son las manos ajenas y el orden del mazo.
- El tope del mazo es el final de la lista; se reparte de una en una empezando por el mano.
- Los tests acceden a los miembros `internal` (`InternalsVisibleTo("Escoba.Tests.EditMode")`) para construir estados explícitos con `TestGame.Create` y la notación corta de cartas (`"7o"`, `"10b"`).

## IA (Fácil en M1; Medio y Difícil en M4)
`Escoba.AI`: `IBotStrategy.ChooseCommand(PlayerView view, IRandom rng) → PlayCardCommand`.
- `EasyBot`: carta al azar; captura obligatoria con combinación al azar.
- `MediumBot`: `MoveScoring.ImmediateGain` (escoba, 7 de oros, sietes, oros, cartas, setenta) − riesgos simples (dejar escoba, dejar sietes/oros).
- `HardBot`: ganancia inmediata − `OpponentFactor` × media de la mejor respuesta del siguiente rival sobre manos muestreadas entre las cartas no vistas (`BotKnowledge`).
- Pesos en `HeuristicWeights`; `BotFactory` por nivel; `BotTournament` para balance (C# puro, sin Unity).

## Flujo de una jugada
```mermaid
sequenceDiagram
  participant V as Vista (Presentation)
  participant C as IPlayerController
  participant L as GameLoop (App)
  participant E as GameEngine (Core)
  L->>C: RequestCommand(PlayerView)
  C-->>V: (humano) habilita input
  V->>C: PlayCard(cardId, captureIds)
  C-->>L: IGameCommand
  L->>E: Validate + Apply
  E-->>L: GameEvents
  L->>V: Encola eventos para animar
  L->>L: Siguiente turno
```
- `IPlayerController` implementaciones: `HumanLocalController` (input de la vista + pantalla de pase), `AIController` (estrategia de `Escoba.AI`), `RemoteController` (M6, recibe comandos por `INetworkTransport`).
- La presentación **nunca** muta estado: anima eventos y emite comandos.

## Datos y ScriptableObjects (App/Presentation)
- `RulesPreset` → `RulesConfig`.
- `CardSkin` → sprites por id de carta + dorso. Ver [CARD_ART_REPLACEMENT.md](CARD_ART_REPLACEMENT.md).
- `GameSettings` → skin activo, presets disponibles, tiempos de animación.

## Presentación y App (implementado en M2)
| Tipo | Ensamblado | Responsabilidad |
|---|---|---|
| `TutorialRunner` / `TutorialScript` / `TutorialPanel` | App | Tutorial guiado: `GameController` delega en `TutorialRunner` si `MatchConfig.IsTutorial`. El guion (`TutorialScript`) fija el reparto, los pasos y las jugadas de la IA; el runner pide la jugada al humano con `TablePresenter.SetGuide` (solo se pueden tocar las cartas indicadas) y aplica las jugadas por el motor como en cualquier partida. |
| `GameController` | App | Bucle de partida: crea `GameEngine` y un `IPlayerController` por asiento, pide jugadas, valida/aplica y entrega los eventos a la mesa. Muestra resumen y fin de partida. Registra la semilla en consola. |
| `IPlayerController` | Core | `RequestCommand(PlayerView, Action<PlayCardCommand>)`; implementado por `HumanLocalController` (Presentation) y `AIController` (AI). El retardo de "pensar" lo añade `GameController`. |
| `TablePresenter` | Presentation | Reproduce eventos con animaciones (corrutinas) sobre un modelo visual propio alimentado solo con eventos públicos y la mano local; `FindInconsistency(view)` lo compara con el motor tras cada jugada (error en consola si difiere). Gestiona la interacción humana. |
| `PlaySelection` | Presentation | Lógica pura de la selección (candidatas, suma, confirmación, jugada rápida); testeada en EditMode. |
| `CardView`, `HudView`, `SeatPanelView`, `RoundSummaryPanel`, `GameOverPanel`, `PassScreenPanel`, `SafeArea` | Presentation | Vistas uGUI. |
| `ScreenOrientationWatcher`, `UiOrientationRules`, `OrientationLayout`, `RectLayout`, `TableLayoutProfile` | Presentation | Orientación de la interfaz (horizontal/vertical) y doble colocación de los elementos; ver [PORTRAIT_UI.md](PORTRAIT_UI.md). |
| `SeatLayout` | Presentation | Hueco de pantalla de cada asiento respecto al que mira (abajo/derecha/arriba/izquierda). |
| `MatchConfig`, `SeatType`, `PlayerNaming` | App | Asientos humano/IA, nombres elegidos, parejas y nombres visibles. |
| `SetupSelection`, `SetupPreferences` | App | Estado del panel "Nueva partida" y su persistencia por modo (`ISettingsStore`). |
| `PlayerNameRules` | Core | Saneado de nombres (12 caracteres, sin `< > { } |`); en M6 lo aplicará también el Master Client a los nombres recibidos por red. |

**Hot-seat (M3)**: con ≥2 humanos, `GameController` muestra `PassScreenPanel` antes de cada turno humano, llama a `TablePresenter.SetViewer(view, reveal: true)` (recoloca la mesa desde ese jugador a partir de su `PlayerView`) y, tras su jugada, `SetViewerHandRevealed(false)`. Los repartos al jugador que mira llegan boca abajo mientras no sea su turno. Con un solo humano, el punto de vista es fijo.
| `CardSkin` | Presentation | Sprites por id de carta + dorso. |
| `UiTheme` | Presentation | Paleta, sprites 9‑slice de paneles/botones y fuentes de la interfaz (`Data/UI/UiTheme.asset`). |
| `RulesPreset`, `GameSettings` | App | ScriptableObjects de datos (`Assets/_Project/Data/`). |
| `AppContext` + `SceneBootstrap` | App | Servicios compartidos (ajustes, preferencias, localización) inicializados desde cualquier escena; sin estado de partida. |
| `MainMenuController`, `BootLoader`, `GameMenuButton` | App | Navegación entre escenas. |

**Escenas generadas por código**: `Escoba.Editor.Build.SceneBuilder` (menú `Escoba/Build/Rebuild All`) crea `Boot`, `MainMenu`, `Game` y `Prefabs/CardView.prefab`, y `DefaultAssetsBuilder` crea presets, `CardSkin_Kenney`, el tema de interfaz (`UiThemeBuilder`: fuentes TMP estáticas y `UiTheme`) y `GameSettings`. Los sprites de interfaz (`Art/UI`) los genera `UiSpriteGenerator` (`Escoba/Build/Generate UI Sprites`) y se importan como pixel art con sus bordes 9‑slice (`UiArtPostprocessor`). Los cambios de maquetación se hacen en el constructor (reproducible y revisable en git), no a mano en la escena.

**Interfaz vertical (M7)**: cada elemento que cambia en vertical lleva un `OrientationLayout` con su colocación horizontal y vertical, declarada en el constructor con `SceneBuilder.Portrait(...)` (anclas propias), `PortraitMove(...)` (conserva las anclas) o `PortraitRow(...)`. `ScreenOrientationWatcher` (uno por escena, `_portraitSupported` activo en todas) decide la orientación por el tamaño de pantalla y aplica las colocaciones; `SafeCanvasScaler` cambia al diseño de 1080×1920 y `TablePresenter.Relayout()` recoloca las cartas al momento. Las vistas que calculan posiciones por código (`TablePresenter`, `RoundSummaryPanel`, `HowToPlayPanel`) escuchan `Changed` o el cambio de tamaño de su rect. Detalle en [PORTRAIT_UI.md](PORTRAIT_UI.md).

## Capa de red (M6, en curso)
Carpeta `Assets/_Project/Scripts/Net/`, namespace `Escoba.Net` (C# puro). Funciona sin Photon: el transporte es una interfaz mínima y Fusion se enchufará debajo.

| Tipo | Responsabilidad |
|---|---|
| `INetworkTransport` | Enviar bytes a un par (`Send`), recibir (`MessageReceived`) y avisar de desconexiones. Fiable y ordenado entre dos pares |
| `LocalNetwork` | Red en memoria para tests: crea pares conectados, entrega con `DeliverAll()` copiando los bytes y mide el mensaje mayor |
| `NetCodec` + `ByteWriter`/`ByteReader` | Serialización binaria (versión de protocolo 1) de `PlayCardMessage`, `UpdateMessage` (eventos filtrados + `PlayerView`), `SeatAssignedMessage` y `RejectedMessage`. Datos inválidos ⇒ `NetProtocolException`, nunca otra excepción |
| `HostSession` | Lado autoridad (Master Client): `AddRemote(peer, seat)`, `Publish(events)` envía a cada asiento solo lo que puede ver (`IsPrivateTo`) y su vista; valida con el motor las jugadas remotas (asiento, turno, legalidad) y rechaza las ilegales |
| `RemoteController` | `IPlayerController` del asiento remoto: el bucle de partida del host lo usa como a cualquier otro. Guarda una jugada adelantada si el cliente responde antes de que el host la pida; `SetFallback` lo sustituye por un bot al abandonar |
| `HiddenHandDealtEvent` (Core) | Versión pública de `HandDealtEvent`: a los demás jugadores solo les llega cuántas cartas se reparten. Solo la emite `HostSession`; la mesa la anima igual |
| `MatchAuditLog` / `MatchAuditor` | Verificación sin servidor: el host registra semilla y jugadas y se compromete con la semilla (hash) antes de repartir; al terminar las revela y cada cliente reproduce la partida con `GameEngine` y la compara con los eventos que recibió (`EventFilter` comparte el filtrado con `HostSession.Publish`) |
| `ClientSession` | Lado cliente sin motor: recibe asiento, eventos y vista (`UpdateReceived`), envía jugadas, solo acepta mensajes del host; `RematchStarted` (revancha) e `Interrupted` (se va el host o se pierde la conexión) y `SeatAbandoned` (se va otro jugador: `AbandonmentPolicy` decide si un bot Medio ocupa su asiento o la partida termina) |

Decisiones:
- El host **no** tiene un bucle propio: lo ejecuta el mismo que PvE y hot-seat y llama a `HostSession.Publish` tras cada `Apply`. Las vistas del cliente se comparan con el motor igual que `TablePresenter.FindInconsistency`.
- Los mensajes caben en el límite por defecto de 512 bytes de un RPC de Fusion 2 (lo comprueba un test en partidas de 4 jugadores).
- **App**: `OnlineLink` (transporte + papel + asientos remotos, lo crea el lobby o un test) viaja en `MatchConfig.Online`; `SeatType.Remote` marca los asientos de otros dispositivos. En el host, `GameController` usa el bucle de siempre con un `RemoteController` por asiento remoto y llama a `HostSession.Publish` tras cada `Apply`. En el cliente (`MatchConfig.IsOnlineClient`) ejecuta `RunOnlineClient`: cola de actualizaciones del host, animación de eventos, comprobación de la mesa contra la vista, resumen de ronda, fin de partida y turno propio. Las reglas y el asiento llegan del host.
- Limitaciones actuales: los clientes no ven los nombres ni si un rival es bot (se muestran como «Jugador n»); el host avanza de ronda cuando lo pulsa su jugador, sin esperar a los demás; la revancha vuelve al menú.
- **`Escoba.Net.Photon`** (Unity + Fusion 2.1.4): `FusionTransport` implementa `INetworkTransport` con datos fiables dirigidos a un jugador (`SendReliableDataToPlayer` / `OnReliableDataReceived`), sin objetos de red, RPC ni escenas, así que no tiene el límite de 512 bytes de los RPC. El id de par es el `PlayerId` de Fusion. **El `PlayerRef` que Fusion entrega en `OnReliableDataReceived` es el jugador local, no el emisor**, así que cada mensaje lleva delante el id del emisor (`SenderFraming`, 4 bytes). El Master Client se anuncia como host con un mensaje interno y los clientes pueden preguntárselo (`QueryHost`, se repite mientras no se conozca, por si el anuncio llegó antes de escuchar); `HostPeerId` / `HostChanged` se actualizan cuando Fusion promueve a otro jugador. `FusionSessionLauncher.StartAsync(owner, código, máx, anuncio)` crea o se une a la sala de Shared Mode con ese nombre (el código de sala); quien la crea publica sus datos (`RoomInfo`: anfitrión, asientos, parejas, reglas) como propiedades de sesión (`FusionRoomProperties`). `FusionRoomBrowser` se conecta al lobby de sesiones (`SessionLobby.Shared`) con su propio runner y entrega las salas abiertas con plazas libres; al empezar la partida el host cierra y oculta la sala (`CloseToNewPlayers`).
- **Sala de espera** (`Net/Lobby`, C# puro): `RoomCode` (5 caracteres sin 0/O/1/I; la sesión de Photon se llama `escoba-<código>`), `LobbyHost` (admite por orden de llegada, rechaza sala llena o ya empezada, asigna asiento 0 al host y los siguientes por orden, y los asientos libres los juega la IA del host) y `LobbyClient`. Los mensajes de sala (`LobbyHello/State/Start/Rejected`) viajan por el mismo transporte; los nombres se sanean al recibirlos (`PlayerNameRules`).
- **Arranque de la partida**: el cliente avisa con `ReadyMessage` (repetido cada segundo hasta recibir su asiento) cuando su escena de partida está cargada; el host (`GameController`) espera a todos (30 s como máximo; al que no aparezca lo cubre un bot) antes de repartir, porque lo publicado antes se perdería.
- **App**: `OnlineLobbyPanel` (panel «Jugar online» del menú: nombre, crear sala con tamaño/parejas/reglas, unirse con código, sala de espera) y `AppContext.OnlineSession` (la conexión de Photon sobrevive al cambio de escena y se cierra al salir de la partida). El panel lo genera `SceneBuilder.BuildOnlinePanel`.
- Verificado contra Photon Cloud (región eu): prueba de integración explícita (`PhotonIntegrationTests`, no corre en CI) y, a mano, **tres procesos de la build de Windows** en modo headless (host, explorador de salas y cliente): el cliente encuentra al host, entra en el lobby con su asiento y la sala aparece en el listado con sus datos. Dos runners en un mismo proceso exigen el modo multipar y no funcionó dentro del Test Runner. **No verificado todavía**: una partida completa entre dos jugadores reales y el comportamiento en WebGL.
- Pendiente (M6): partida rápida (emparejamiento automático) y reconexión.

## ELO y backend de ranking (M6)
- **Core** (`Core/Rating`, C# puro): `EloCalculator` (inicial 1000, K 32 por comparación entre bandos con humanos; parejas por media; bots fuera; quien abandona pierde y nunca gana, su compañero no pierde), `RatedPlayer`, `AbandonmentPolicy` (con ≥2 humanos restantes un bot Medio ocupa el asiento) y `PlayerIds` (GUID anónimo de 32 hex).
- **App** (`App/Rating`): `RatingProfile` (nivel, identificador y secreto del dispositivo en `ISettingsStore`; anota la penalización por abandono al empezar y la cobra si la partida no termina, incluso tras cerrar la app), `MatchRating` (asientos puntuables de una partida; la usa `GameController`) y `RatingBackendClient` (HTTP con `UnityWebRequest`; inactivo si `GameSettings.RatingBackendUrl` está vacía).
- **Sala**: el nivel y el identificador de cada jugador viajan en `LobbyHello/State/Start` (saneados al recibirlos); la revancha parte de los niveles ya actualizados.
- **Backend** (`backend/`, Cloudflare Worker + D1, gratuito, sin cuentas): guarda el ELO por identificador, puntúa una partida cuando coinciden los informes de todos los humanos que siguen en ella (`MatchReport`, con el compromiso de semilla del host como identificador de partida) y sirve la lista de baneos. Ver `backend/README.md`.

## Localización (propia, JSON)
- `Assets/_Project/Localization/<idioma>.json` (`TextAsset`), formato `{ "language", "entries": [{ "key", "value" }] }` leído con `JsonUtility`.
- `LocalizationService` (Presentation, instanciado en el bootstrap e inyectado): `Get(key, params object[] args)`, `CurrentLanguage`, evento `LanguageChanged`; fallback a español y luego a `[clave]`.
- `LocalizedText` (MonoBehaviour sobre `TMP_Text`): clave + argumentos opcionales; se refresca con `LanguageChanged`.
- El Core no conoce textos: emite eventos y datos (p. ej. `CardId`), y la presentación los traduce (`card.rank.11` + `card.suit.copas`).

## Red (M6) — Photon Fusion 2, Shared Mode
- `Escoba.Net`: `INetworkTransport` (enviar comando, recibir eventos/vistas), `LocalTransport`.
- `Escoba.Net.Photon` (nuevo ensamblado con Unity + Fusion 2): en Shared Mode, el **Master Client** de la sesión actúa como autoridad de la partida y ejecuta `GameEngine`; los clientes envían comandos por RPC dirigido al Master Client; este envía a cada jugador su `PlayerView` (RPC dirigido por `PlayerRef`) y el hash de estado para detectar desincronización. 
- Limitación asumida de Shared Mode: la autoridad es un jugador, así que su cliente conoce todas las cartas (aceptable para partidas entre amigos; un servidor dedicado quedaría fuera del plan gratuito). Ningún otro cliente guarda el estado completo, por lo que si el Master Client se desconecta, Fusion promueve a otro jugador y **la ronda en curso se reinicia** con una semilla nueva conservando el marcador acumulado (que sí es información pública).

## Escenas
`Boot` → `MainMenu` → `Game`. Bootstrap en `Boot` crea servicios (ajustes, audio, skin) y los pasa por inyección manual.
