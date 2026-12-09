using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Escoba.AI;
using Escoba.Core;
using Escoba.Net;
using Escoba.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Escoba.App
{
    /// <summary>
    /// Bucle de partida de la escena Game. Crea el motor y un <see cref="IPlayerController"/> por
    /// asiento (humano local o IA), pide jugadas por turnos, las valida y aplica en el motor y
    /// entrega los eventos a la mesa. Con varios humanos (hot-seat) muestra la pantalla de pase
    /// antes de cada turno humano y oculta la mano entre turnos.
    /// En partidas online, el host usa este mismo bucle (los asientos remotos son <see cref="RemoteController"/>
    /// y cada jugada se publica a los clientes) y el cliente ejecuta <see cref="RunOnlineClient"/>: no tiene
    /// motor, pinta los eventos que le manda el host y envía las jugadas de su jugador.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        private const ulong BotRandomStream = 99UL;
        private const float RemoteLoadSeconds = 30f;
        private const float RemoteTurnGraceSeconds = 3f; // Margen sobre el límite del jugador remoto (latencia).

        [SerializeField] private TablePresenter _table;
        [SerializeField] private RoundSummaryPanel _roundSummary;
        [SerializeField] private GameOverPanel _gameOver;
        [SerializeField] private PassScreenPanel _passScreen;
        [SerializeField] private TutorialPanel _tutorialPanel;

        [Header("Depuración")]
        [Tooltip("Todos los asientos los juega la IA (pruebas automáticas).")]
        [SerializeField] private bool _autoPlayAllSeats;

        [Tooltip("Multiplicador de velocidad de animaciones y esperas (pruebas).")]
        [SerializeField, Min(0.1f)] private float _debugSpeed = 1f;

        private GameEngine _engine;
        private IPlayerController[] _controllers;
        private MatchConfig _config;
        private Pcg32Random _pacingRng;
        private string[] _seatNames;
        private string[] _sideNames;
        private string[] _scoreboardNames;
        private bool _hotSeat;
        private int _localSeat;
        private string _lastPlay;
        private HostSession _host;
        private ClientSession _client;
        private IPlayerController _clientController;
        private readonly Queue<(IReadOnlyList<GameEvent> Events, PlayerView View)> _clientUpdates =
            new Queue<(IReadOnlyList<GameEvent>, PlayerView)>();
        private PlayerView _clientView;
        private readonly int[] _idleStrikes = new int[4];
        private bool _keepOnlineSession;
        private bool _localWantsRematch;
        private bool _rematchBlocked;
        private readonly HashSet<int> _vacatedSeats = new HashSet<int>();
        private MatchRating _rating;
        private int[] _interruptScores;
        private List<int> _interruptGone;
        private Coroutine _countdown;
        private MatchAuditLog _audit;
        private AuditResult? _auditResult;

        /// <summary>Estado de la partida en curso (solo lectura, para tests y depuración).</summary>
        public GameState State => _engine?.State;

        /// <summary>La partida ha terminado y se ha mostrado el resultado (para tests).</summary>
        public bool IsGameOver { get; private set; }

        /// <summary>Última vista procesada por un cliente online (null en partidas locales y en el host).</summary>
        public PlayerView ClientView => _clientView;

        /// <summary>Semilla de la partida (para reproducir errores).</summary>
        public ulong Seed { get; private set; }

        /// <summary>Configuración de la partida en curso.</summary>
        public MatchConfig Config => _config;

        /// <summary>Vista filtrada de un asiento (pruebas y depuración).</summary>
        public PlayerView ViewFor(int seat) => _engine.GetView(seat);

        /// <summary>Activa el juego automático de todos los asientos (llamar antes de Start).</summary>
        public void ConfigureAutoPlay(bool autoPlay, float speed)
        {
            _autoPlayAllSeats = autoPlay;
            _debugSpeed = Mathf.Max(0.1f, speed);
        }

        /// <summary>Cambia la velocidad de animaciones y esperas en cualquier momento (pruebas).</summary>
        public void SetDebugSpeed(float speed)
        {
            _debugSpeed = Mathf.Max(0.1f, speed);
            ApplySpeed();
        }

        private void ApplySpeed()
        {
            if (_table != null)
            {
                _table.Speed = AppContext.AnimationSpeed * _debugSpeed;
            }
        }

        private void Start()
        {
            GameSettings settings = AppContext.Settings;
            _config = AppContext.PendingMatch
                      ?? MatchConfig.Versus(settings.Presets[settings.DefaultPresetIndex], BotDifficulty.Easy);
            Seed = _config.Seed ?? (ulong)DateTime.UtcNow.Ticks;
            Debug.Log($"[Escoba] Nueva partida ({_config.PlayerCount} jugadores, parejas: {_config.Teams}, humanos: {_config.HumanCount}). Semilla: {Seed}");

            bool onlineClient = _config.IsOnlineClient;
            RulesConfig rules = null;
            _pacingRng = new Pcg32Random(Seed, BotRandomStream + 1);
            _controllers = new IPlayerController[_config.PlayerCount];
            if (!onlineClient)
            {
                rules = _config.Preset.ToRulesConfig(_config.PlayerCount, _config.Teams);
                _engine = _config.IsTutorial
                    ? GameEngine.CreateScripted(rules, Seed, TutorialScript.Deal())
                    : new GameEngine(rules, Seed);
                if (_config.IsOnline)
                {
                    _host = new HostSession(_engine, _config.Online.Transport);
                    _host.SeatVacated += OnSeatLeft;
                    _host.RematchRequested += OnRemoteRematchRequested;
                    _audit = new MatchAuditLog(Seed, NewAuditSalt());
                }
            }

            for (int seat = 0; seat < _controllers.Length; seat++)
            {
                _controllers[seat] = CreateController(seat);
            }

            _seatNames = PlayerNaming.SeatNames(_config.Seats, VisibleNames());
            _sideNames = PlayerNaming.SideNames(_seatNames, _config.Teams);
            _scoreboardNames = _config.Teams
                ? _sideNames.Select((name, side) => $"{name} <size=65%>({PlayerNaming.TeamMembers(_seatNames, side)})</size>").ToArray()
                : _sideNames;
            _hotSeat = !_autoPlayAllSeats && _config.IsHotSeat;
            _localSeat = Mathf.Max(0, _config.Seats.ToList().IndexOf(SeatType.Human));
            if (_config.IsOnline && AppContext.Rating != null)
            {
                // Se anota ya lo que costaría abandonar: si la app se cierra a mitad, se aplica al volver a abrirla.
                _rating = new MatchRating(AppContext.Rating, _config.Seats, _config.Ratings, _config.Teams, _localSeat);
                _rating.Begin();
            }

            if (_host != null)
            {
                _config.Online.Transport.ConnectionLost += OnHostConnectionLost;
            }

            _roundSummary.Hide();
            _gameOver.Hide();
            _passScreen.Hide();
            ApplySpeed();
            if (AppContext.User != null)
            {
                AppContext.User.Changed += ApplySpeed;
            }

            if (AppContext.Audio != null)
            {
                AppContext.Audio.PlayGameMusic();
            }

            if (onlineClient)
            {
                // Las reglas y el asiento llegan del host: la mesa se inicializa con la primera actualización.
                _clientController = _controllers[_localSeat];
                _client = new ClientSession(_config.Online.Transport, _config.Online.HostPeerId);
                _client.UpdateReceived += OnClientUpdate;
                _client.CommandRejected += OnClientCommandRejected;
                _client.Interrupted += OnInterrupted;
                _client.SeatAbandoned += OnSeatLeft;
                _client.RematchStarted += OnRematchStarted;
                _client.AuditCompleted += OnAuditCompleted;
                _tutorialPanel.Hide();
                StartCoroutine(SendReadyUntilAnswered());
                StartCoroutine(RunOnlineClient());
                return;
            }

            _table.Initialize(settings.CardSkin, rules, _seatNames, _localSeat, !_hotSeat);
            _table.UpdateScores(_scoreboardNames, Scores());
            if (_config.IsTutorial)
            {
                _table.GuideBlocked += _tutorialPanel.ShowBlockedNotice;
                var tutorial = new TutorialRunner(_engine, _table, _tutorialPanel, _controllers[TutorialScript.HumanSeat], PlayEvents, ThinkSeconds);
                StartCoroutine(tutorial.Run());
                return;
            }

            _tutorialPanel.Hide();
            StartCoroutine(RunGame());
        }

        /// <summary>Última interrupción de una partida online (null si no ha habido; para tests y para el futuro ranking).</summary>
        public MatchInterruption? Interruption { get; private set; }

        /// <summary>Asientos de humanos que se han ido de la partida (para tests y para el futuro ranking).</summary>
        public IReadOnlyCollection<int> VacatedSeats => _vacatedSeats;

        /// <summary>
        /// Un humano (no el host) se va. Si quedan al menos dos humanos (<see cref="AbandonmentPolicy"/>), un
        /// bot Medio ocupa su asiento y la partida continúa; si no, termina como una interrupción.
        /// </summary>
        private void OnSeatLeft(int seat)
        {
            if (IsGameOver || Interruption.HasValue || (_client != null && seat == _localSeat))
            {
                // Terminada la partida, o expulsado por inactividad: para este jugador se acaba.
                OnInterrupted(new MatchInterruption(InterruptionReason.PlayerAbandoned, seat));
                return;
            }

            if (_config.Seats[seat] == SeatType.Bot || !_vacatedSeats.Add(seat))
            {
                return;
            }

            _rematchBlocked = true; // Con un asiento sustituido ya no hay revancha con los mismos jugadores.
            if (!AbandonmentPolicy.CanContinue(HumansRemaining()))
            {
                OnInterrupted(new MatchInterruption(InterruptionReason.PlayerAbandoned, seat));
                return;
            }

            if (_host != null && _controllers[seat] is RemoteController remote)
            {
                remote.SetFallback(new AIController(
                    BotFactory.Create(BotDifficulty.Medium), new Pcg32Random(Seed, BotRandomStream + (ulong)seat + 60UL)));
            }

            string who = _seatNames != null && seat < _seatNames.Length ? _seatNames[seat] : string.Empty;
            _table.ShowNotice(Localization.Get("online.left.replaced", who));
        }

        private int HumansRemaining() =>
            Enumerable.Range(0, _config.PlayerCount).Count(s => _config.Seats[s] != SeatType.Bot && !_vacatedSeats.Contains(s));

        /// <summary>Indica si el asiento lo juega todavía un humano remoto (no un bot sustituto).</summary>
        private bool IsLiveRemote(int seat) =>
            _config.Seats[seat] == SeatType.Remote && !_vacatedSeats.Contains(seat);

        private void OnHostConnectionLost() =>
            OnInterrupted(new MatchInterruption(InterruptionReason.ConnectionLost, -1));

        /// <summary>
        /// Política de desconexión: si alguien se va (o se pierde la conexión) la partida online termina sin
        /// ganador y el jugador vuelve al menú. Si la partida ya había terminado, no se hace nada.
        /// </summary>
        private void OnInterrupted(MatchInterruption interruption)
        {
            if (IsGameOver)
            {
                // Con la partida ya terminada, que alguien se vaya solo impide la revancha.
                if (_config.IsOnline && !_rematchBlocked)
                {
                    _rematchBlocked = true;
                    _gameOver.SetRematchState(Localization.Get("gameover.rematch_unavailable"), false);
                }

                return;
            }

            if (Interruption.HasValue)
            {
                return;
            }

            Interruption = interruption;
            RatingChange? ratingChange = SettleRatingOnInterruption(interruption);
            StopAllCoroutines();
            _countdown = null;
            Time.timeScale = 1f; // Por si la pausa estaba abierta.
            foreach (IPlayerController controller in _controllers)
            {
                controller?.CancelRequest();
            }

            _roundSummary.Hide();
            _passScreen.Hide();
            string title;
            switch (interruption.Reason)
            {
                case InterruptionReason.PlayerAbandoned:
                    string who = interruption.Seat >= 0 && _seatNames != null && interruption.Seat < _seatNames.Length
                        ? _seatNames[interruption.Seat]
                        : string.Empty;
                    title = _client != null && interruption.Seat == _localSeat
                        ? Localization.Get("online.left.idle")
                        : Localization.Get("online.left.player", who);
                    break;
                case InterruptionReason.HostLeft:
                    title = Localization.Get("online.left.host");
                    break;
                default:
                    title = Localization.Get("online.left.connection");
                    break;
            }

            _gameOver.ShowInterrupted(title, Localization.Get("online.left.detail"), GoToMenu);
            ShowRatingNote(ratingChange);
            if (ratingChange.HasValue && _interruptGone != null)
            {
                ReportToBackend(_interruptScores, _interruptGone);
            }
        }

        /// <summary>
        /// Resuelve el ELO cuando la partida se interrumpe: si te echan, pagas el abandono; si se pierde la conexión,
        /// no cambia nada (no se sabe quién tuvo la culpa); si se va otro (o el host), cuenta como una victoria
        /// sobre quien se fue con las puntuaciones del momento.
        /// </summary>
        private RatingChange? SettleRatingOnInterruption(MatchInterruption interruption)
        {
            if (_rating == null)
            {
                return null;
            }

            if (interruption.Reason == InterruptionReason.ConnectionLost)
            {
                _rating.Cancel();
                return null;
            }

            if (interruption.Reason == InterruptionReason.PlayerAbandoned && interruption.Seat == _localSeat)
            {
                return _rating.Abandon();
            }

            var gone = new List<int>(_vacatedSeats);
            int leaver = interruption.Reason == InterruptionReason.HostLeft ? 0 : interruption.Seat;
            if (leaver >= 0 && !gone.Contains(leaver))
            {
                gone.Add(leaver);
            }

            _interruptScores = CurrentScores();
            _interruptGone = gone;
            return _rating.Finish(_interruptScores, gone);
        }

        /// <summary>
        /// Envía al backend de ranking el resultado de la partida (si hay URL configurada). Se repite hasta que
        /// todos los humanos que siguen en la partida han informado; el nivel verificado sustituye al local.
        /// </summary>
        private void ReportToBackend(IReadOnlyList<int> scores, IEnumerable<int> abandoned)
        {
            string url = AppContext.Settings != null ? AppContext.Settings.RatingBackendUrl : string.Empty;
            byte[] commitment = _audit != null ? _audit.Commitment : _client?.Commitment;
            if (string.IsNullOrEmpty(url) || commitment == null || AppContext.Rating == null)
            {
                return;
            }

            var participants = Enumerable.Range(0, _config.PlayerCount)
                .Select(seat => new ReportParticipant(_config.PlayerIds[seat], _config.Seats[seat] != SeatType.Bot))
                .ToList();
            var report = new MatchReport(MatchReport.Hex(commitment), AppContext.Rating.PlayerId, _config.Teams, participants,
                scores.ToArray(), abandoned.Distinct().OrderBy(seat => seat).ToArray());
            StartCoroutine(RatingBackendClient.Report(url, AppContext.Rating.Secret, report, OnBackendReport));
        }

        private void OnBackendReport(BackendReportResponse response)
        {
            if (response == null)
            {
                Debug.LogWarning("[Escoba] El backend de ranking no ha respondido: el nivel queda solo en este dispositivo.");
                return;
            }

            int? verified = RatingBackendClient.RatingOf(response, AppContext.Rating.PlayerId);
            if (verified.HasValue)
            {
                AppContext.Rating.SetRating(verified.Value);
                Debug.Log($"[Escoba] Nivel verificado por el backend: {verified.Value}");
            }
            else
            {
                Debug.Log($"[Escoba] Backend de ranking: {response.status} {response.error}");
            }
        }

        private int[] CurrentScores()
        {
            if (_engine != null)
            {
                return Scores();
            }

            return _clientView != null ? Scores(_clientView) : new int[_config.Teams ? 2 : _config.PlayerCount];
        }

        private void ShowRatingNote(RatingChange? change)
        {
            if (!change.HasValue)
            {
                return;
            }

            RatingChange value = change.Value;
            string delta = value.Delta >= 0 ? "+" + value.Delta : value.Delta.ToString();
            _gameOver.AppendNote(Localization.Get("rating.result", value.Before, value.After, delta));
        }

        private IPlayerController CreateController(int seat)
        {
            SeatType type = _config.Seats[seat];
            if (_config.IsOnlineClient)
            {
                // El cliente solo controla su asiento: los demás los gobierna el host.
                return type == SeatType.Human ? CreateLocalController(seat) : null;
            }

            if (type == SeatType.Remote)
            {
                return _host.AddRemote(PeerOfSeat(seat), seat); // Cada par remoto tiene su controlador.
            }

            return CreateLocalController(seat);
        }

        private IPlayerController CreateLocalController(int seat)
        {
            SeatType type = _config.Seats[seat];

            bool isBot = _autoPlayAllSeats || type == SeatType.Bot;
            return isBot
                ? new AIController(BotFactory.Create(_config.Difficulty), new Pcg32Random(Seed, BotRandomStream + (ulong)seat + 2))
                : (IPlayerController)new HumanLocalController(_table);
        }

        private int PeerOfSeat(int seat)
        {
            foreach (KeyValuePair<int, int> entry in _config.Online.RemoteSeats)
            {
                if (entry.Value == seat)
                {
                    return entry.Key;
                }
            }

            throw new InvalidOperationException("El asiento remoto " + seat + " no tiene un par asignado.");
        }

        private void OnDestroy()
        {
            // Dejar de escuchar antes de cerrar la sala: irse uno mismo no es una interrupción.
            if (_host != null)
            {
                _host.SeatVacated -= OnSeatLeft;
                _host.RematchRequested -= OnRemoteRematchRequested;
                _host.Detach();
                _config.Online.Transport.ConnectionLost -= OnHostConnectionLost;
            }

            _rating?.Abandon(); // Salir de la partida online sin acabarla (menú, cierre) cuenta como abandono.

            if (_client != null)
            {
                _client.UpdateReceived -= OnClientUpdate;
                _client.CommandRejected -= OnClientCommandRejected;
                _client.Interrupted -= OnInterrupted;
                _client.SeatAbandoned -= OnSeatLeft;
                _client.RematchStarted -= OnRematchStarted;
                _client.AuditCompleted -= OnAuditCompleted;
                _client.Detach();
            }

            if (_config != null && _config.IsOnline && !_keepOnlineSession)
            {
                // Salir de la escena de partida (menú, pausa, fin) cierra también la conexión con la sala.
                AppContext.LeaveOnlineSession();
            }

            if (_table != null && _tutorialPanel != null)
            {
                _table.GuideBlocked -= _tutorialPanel.ShowBlockedNotice;
            }

            if (AppContext.User != null)
            {
                AppContext.User.Changed -= ApplySpeed;
            }

            if (_controllers == null)
            {
                return;
            }

            foreach (IPlayerController controller in _controllers)
            {
                controller?.CancelRequest();
            }
        }

        private IEnumerator RunGame()
        {
            if (_host != null)
            {
                yield return WaitForRemotePlayers();
            }

            _host?.SendCommitment(_audit.Commitment); // Antes de repartir: la semilla queda fijada.
            IReadOnlyList<GameEvent> startEvents = _engine.StartGame();
            _host?.Publish(startEvents);
            yield return PlayEvents(startEvents);

            while (true)
            {
                GameState state = _engine.State;
                if (state.Phase == GamePhase.GameOver)
                {
                    _host?.SendReveal(_audit.CreateReveal()); // Los clientes reproducen la partida y la verifican.
                    ShowGameOver(_engine.GetView(_localSeat));
                    yield break;
                }

                if (state.Phase == GamePhase.RoundOver)
                {
                    yield return ShowRoundSummary(_engine.GetView(_localSeat));
                    _lastPlay = null;
                    var startNext = new StartNextRoundCommand(_localSeat);
                    IReadOnlyList<GameEvent> nextRound = _engine.Apply(startNext);
                    _audit?.Record(startNext);
                    _host?.Publish(nextRound);
                    yield return PlayEvents(nextRound);
                    continue;
                }

                int seat = state.CurrentSeat;
                IPlayerController controller = _controllers[seat];
                if (controller.IsLocalHuman && _hotSeat)
                {
                    yield return PassDeviceTo(seat);
                }
                else if (IsLiveRemote(seat))
                {
                    _table.ShowThinking(seat); // Un humano remoto decide a su ritmo: sin retardo artificial.
                }
                else if (!controller.IsLocalHuman)
                {
                    _table.ShowThinking(seat);
                    yield return new WaitForSeconds(ThinkSeconds());
                }

                PlayCardCommand command = null;
                bool remote = IsLiveRemote(seat);
                float turnSeconds = _config.IsOnline ? AppContext.Settings.OnlineTurnSeconds : 0f;
                bool timed = turnSeconds > 0f && (remote || controller.IsLocalHuman);
                float deadline = Time.realtimeSinceStartup + turnSeconds + (remote ? RemoteTurnGraceSeconds : 0f);
                System.Diagnostics.Stopwatch watch = controller.IsLocalHuman ? null : System.Diagnostics.Stopwatch.StartNew();
                controller.RequestCommand(_engine.GetView(seat), c => command = c);
                if (watch != null)
                {
                    // La IA responde en el acto: así se mide su tiempo de decisión (medidor oculto).
                    PerfStats.RecordBotDecision(watch.Elapsed.TotalMilliseconds);
                }

                if (timed && controller.IsLocalHuman)
                {
                    StartCountdown(turnSeconds);
                }

                yield return new WaitUntil(() => command != null || (timed && Time.realtimeSinceStartup >= deadline));
                StopCountdown();
                if (command == null)
                {
                    // Se acabó el tiempo: juega un bot por el jugador y, si es remoto y reincide, se le expulsa.
                    controller.CancelRequest();
                    command = AutoPlay(seat);
                    if (remote && ++_idleStrikes[seat] >= AppContext.Settings.OnlineIdleStrikes)
                    {
                        _host.Abandon(seat); // Dispara SeatVacated: un bot ocupa el sitio o la partida termina.
                        if (Interruption.HasValue)
                        {
                            yield break;
                        }
                    }
                }
                else if (remote)
                {
                    _idleStrikes[seat] = 0;
                }

                CommandValidation validation = _engine.Validate(command);
                if (!validation.IsValid)
                {
                    Debug.LogError($"[Escoba] Jugada rechazada ({command}): {validation}");
                    continue;
                }

                if (controller.IsLocalHuman && _hotSeat)
                {
                    _table.SetViewerHandRevealed(false);
                }

                IReadOnlyList<GameEvent> events = _engine.Apply(command);
                _audit?.Record(command);
                _host?.Publish(events); // Los clientes animan a la vez que el host.
                _lastPlay = DescribePlay(events) ?? _lastPlay;
                yield return PlayEvents(events);
            }
        }

        /// <summary>Nombres elegidos por los jugadores; los de los jugadores remotos se ocultan si el ajuste lo pide.</summary>
        private IReadOnlyList<string> VisibleNames()
        {
            var names = new string[_config.PlayerNames.Count];
            for (int seat = 0; seat < names.Length; seat++)
            {
                names[seat] = _config.Seats[seat] == SeatType.Remote
                    ? PlayerNaming.OtherPlayerName(_config.PlayerNames[seat])
                    : _config.PlayerNames[seat];
            }

            return names;
        }

        private static byte[] NewAuditSalt()
        {
            var salt = new byte[MatchAuditLog.SaltSize];
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create())
            {
                random.GetBytes(salt);
            }

            return salt;
        }

        private void OnAuditCompleted(AuditResult result)
        {
            _auditResult = result;
            if (!result.IsClean)
            {
                Debug.LogWarning($"[Escoba] La verificación de la partida ha fallado: {result.Code}");
            }

            if (IsGameOver)
            {
                ShowAuditNote();
            }
        }

        private void ShowAuditNote()
        {
            if (!_auditResult.HasValue || _auditResult.Value.Status == AuditStatus.MissingCommitment)
            {
                return;
            }

            AuditResult result = _auditResult.Value;
            _gameOver.AppendNote(result.IsClean
                ? Localization.Get("audit.ok")
                : Localization.Get("audit.failed", result.Code));
            _auditResult = null; // Ya mostrado.
        }

        /// <summary>Jugada de un bot Medio por un jugador que ha agotado su tiempo.</summary>
        private PlayCardCommand AutoPlay(int seat)
        {
            PlayCardCommand command = null;
            var bot = new AIController(BotFactory.Create(BotDifficulty.Medium), new Pcg32Random(Seed, BotRandomStream + (ulong)seat + 40UL));
            bot.RequestCommand(_engine.GetView(seat), c => command = c);
            return command;
        }

        private void StartCountdown(float seconds)
        {
            StopCountdown();
            _countdown = StartCoroutine(Countdown(seconds));
        }

        private void StopCountdown()
        {
            if (_countdown != null)
            {
                StopCoroutine(_countdown);
                _countdown = null;
            }
        }

        /// <summary>Muestra en el turno propio los segundos que quedan para jugar.</summary>
        private IEnumerator Countdown(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            int shown = -1;
            while (true)
            {
                int left = Mathf.CeilToInt(Mathf.Max(0f, end - Time.realtimeSinceStartup));
                if (left != shown)
                {
                    shown = left;
                    _table.SetTurnCountdown(left);
                }

                if (left <= 0)
                {
                    yield break;
                }

                yield return null;
            }
        }

        // ---- Revancha online ----

        private void RequestOnlineRematch()
        {
            if (_localWantsRematch || _rematchBlocked)
            {
                return;
            }

            _localWantsRematch = true;
            _gameOver.SetRematchState(Localization.Get("gameover.rematch_waiting"), false);
            if (_client != null)
            {
                _client.SendRematchRequest();
            }
            else
            {
                TryStartHostRematch();
            }
        }

        private void OnRemoteRematchRequested(int seat) => TryStartHostRematch();

        private void TryStartHostRematch()
        {
            if (_localWantsRematch && _host != null && _host.AllRemotesWantRematch)
            {
                _host.StartRematch();
                BeginOnlineRematch();
            }
        }

        private void OnRematchStarted()
        {
            if (_localWantsRematch)
            {
                BeginOnlineRematch(); // El host solo la inicia cuando todos la han pedido.
            }
        }

        /// <summary>Recarga la partida con los mismos jugadores y la misma conexión (sin cerrar la sala).</summary>
        private void BeginOnlineRematch()
        {
            _keepOnlineSession = true;
            MatchConfig next = _config.WithSeed(null);
            if (_rating?.UpdatedRatings != null)
            {
                next = next.WithRatings(_rating.UpdatedRatings); // La revancha parte de los niveles ya actualizados.
            }

            AppContext.PendingMatch = next;
            SceneManager.LoadScene(SceneNames.Game);
        }

        private IEnumerator PassDeviceTo(int seat)
        {
            bool confirmed = false;
            _passScreen.Show(_seatNames[seat], _lastPlay, () => confirmed = true);
            yield return new WaitUntil(() => confirmed);
            _table.SetViewer(_engine.GetView(seat), true);
        }

        private IEnumerator PlayEvents(IReadOnlyList<GameEvent> events)
        {
            foreach (GameEvent gameEvent in events)
            {
                yield return _table.Play(gameEvent);
            }

            _table.UpdateScores(_scoreboardNames, Scores());

            string inconsistency = _table.FindInconsistency(_engine.GetView(_table.ViewerSeat));

            if (inconsistency != null)
            {
                Debug.LogError($"[Escoba] La mesa no coincide con el motor: {inconsistency} (semilla {Seed})");
            }
        }

        private string DescribePlay(IReadOnlyList<GameEvent> events)
        {
            foreach (GameEvent gameEvent in events)
            {
                switch (gameEvent)
                {
                    case CardPlayedEvent played:
                        return Localization.Get("pass.last_drop", _seatNames[played.Seat], CardNames.Get(played.Card));
                    case CardsCapturedEvent captured when captured.IsEscoba:
                        return Localization.Get("pass.last_escoba", _seatNames[captured.Seat], CardNames.Get(captured.PlayedCard));
                    case CardsCapturedEvent captured:
                        return Localization.Get("pass.last_capture", _seatNames[captured.Seat], CardNames.Get(captured.PlayedCard),
                            Localization.GetPlural("game.cards", captured.Captured.Count));
                }
            }

            return null;
        }

        private IEnumerator ShowRoundSummary(PlayerView view)
        {
            if (_autoPlayAllSeats)
            {
                yield break;
            }

            bool next = false;
            int[] columnSides = SideOrder(view);
            _roundSummary.Speed = _table.Speed;
            _roundSummary.Show(view.RoundNumber, view.LastRoundScore, Scores(view), columnSides,
                columnSides.Select(s => _sideNames[s]).ToArray(), view.Rules, () => next = true);
            float limit = _config.IsOnline ? AppContext.Settings.OnlineSummarySeconds : 0f;
            float end = Time.realtimeSinceStartup + limit;
            yield return new WaitUntil(() => next || (limit > 0f && Time.realtimeSinceStartup >= end));
            if (!next)
            {
                _roundSummary.Hide(); // Nadie la ha cerrado a tiempo: la partida online no puede esperar.
            }
        }

        private void ShowGameOver(PlayerView view)
        {
            IsGameOver = true;
            int[] order = SideOrder(view);
            int[] scores = Scores(view);
            bool singleHuman = !_autoPlayAllSeats && _config.HumanCount == 1;
            bool localWon = singleHuman && view.WinnerSide == view.Rules.SideOfSeat(_localSeat);
            string winner = _sideNames[view.WinnerSide];
            Sounds.Play(SoundCue.GameOver);
            string title = localWon
                ? Localization.Get(_config.Teams ? "gameover.team_you_win" : "gameover.you_win")
                : Localization.Get("gameover.winner", winner);
            // Confeti si gana un humano (contra la IA, solo si ganas tú o tu pareja).
            bool humanWon = !_autoPlayAllSeats && Enumerable.Range(0, _config.PlayerCount)
                .Any(seat => _config.Seats[seat] == SeatType.Human && view.Rules.SideOfSeat(seat) == view.WinnerSide);
            _gameOver.Show(
                title,
                order.Select(s => _sideNames[s]).ToArray(),
                order.Select(s => scores[s]).ToArray(),
                _config.IsOnline ? (Action)RequestOnlineRematch : Rematch,
                GoToMenu,
                humanWon);
            if (_rematchBlocked)
            {
                _gameOver.SetRematchState(Localization.Get("gameover.rematch_unavailable"), false);
            }

            int[] finalScores = Scores(view);
            RatingChange? ratingChange = _rating?.Finish(finalScores, _vacatedSeats);
            ShowRatingNote(ratingChange);
            if (ratingChange.HasValue)
            {
                ReportToBackend(finalScores, _vacatedSeats);
            }

            ShowAuditNote(); // Si el host ya reveló la partida mientras se animaba el final.
        }

        /// <summary>Bandos en orden de columna: con un solo humano, el suyo primero.</summary>
        private int[] SideOrder(PlayerView view)
        {
            int localSide = view.Rules.SideOfSeat(_localSeat);
            bool singleHuman = _config.HumanCount == 1;
            return Enumerable.Range(0, view.Rules.SideCount)
                .OrderBy(s => singleHuman && s == localSide ? 0 : 1)
                .ThenBy(s => s)
                .ToArray();
        }

        private int[] Scores() => Enumerable.Range(0, _engine.State.SideCount).Select(s => _engine.State.GetSide(s).Score).ToArray();

        private static int[] Scores(PlayerView view) => view.Sides.Select(s => s.Score).ToArray();

        /// <summary>
        /// Host: espera a que las escenas de los jugadores remotos estén cargadas antes de repartir (lo que
        /// se publique antes se perdería). A quien no aparezca a tiempo lo sustituye un bot.
        /// </summary>
        private IEnumerator WaitForRemotePlayers()
        {
            float deadline = Time.realtimeSinceStartup + RemoteLoadSeconds;
            while (!_host.AllRemotesReady && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            for (int seat = 0; seat < _controllers.Length; seat++)
            {
                if (_config.Seats[seat] == SeatType.Remote && !_host.IsReady(seat))
                {
                    Debug.LogWarning($"[Escoba] El jugador del asiento {seat} no ha cargado la partida: lo juega un bot.");
                    ((RemoteController)_controllers[seat]).SetFallback(
                        new AIController(BotFactory.Create(BotDifficulty.Medium), new Pcg32Random(Seed, BotRandomStream + (ulong)seat + 2)));
                }
            }
        }

        /// <summary>Cliente: avisa al host de que está listo hasta que este responda (puede no estar listo aún).</summary>
        private IEnumerator SendReadyUntilAnswered()
        {
            while (_client != null && _client.Seat < 0 && _clientView == null)
            {
                _client.SendReady();
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        private void OnClientUpdate(IReadOnlyList<GameEvent> events, PlayerView view)
        {
            _clientUpdates.Enqueue((events, view));
        }

        private void OnClientCommandRejected(CommandError error)
        {
            Debug.LogWarning($"[Escoba] El host ha rechazado la jugada: {error}");
            // Se vuelve a pedir la jugada si seguimos en nuestro turno y no ha llegado nada nuevo.
            if (_clientView != null && _clientView.IsMyTurn && _clientUpdates.Count == 0)
            {
                _clientController.RequestCommand(_clientView, _client.SendCommand);
            }
        }

        /// <summary>
        /// Bucle del cliente online: procesa en orden las actualizaciones del host (animar los eventos,
        /// marcador, resumen de ronda o fin de partida) y, si es su turno, pide la jugada a su jugador.
        /// Las actualizaciones que lleguen mientras se anima o se muestra el resumen esperan en la cola.
        /// </summary>
        private IEnumerator RunOnlineClient()
        {
            bool tableReady = false;
            while (true)
            {
                yield return new WaitUntil(() => _clientUpdates.Count > 0);
                (IReadOnlyList<GameEvent> events, PlayerView view) = _clientUpdates.Dequeue();

                if (!tableReady)
                {
                    _localSeat = view.Seat;
                    _table.Initialize(AppContext.Settings.CardSkin, view.Rules, _seatNames, view.Seat, true);
                    if (events.Count == 0)
                    {
                        _table.SetViewer(view, true); // Reconexión: la mesa se reconstruye desde la vista.
                    }

                    tableReady = true;
                }

                foreach (GameEvent gameEvent in events)
                {
                    yield return _table.Play(gameEvent);
                }

                _clientView = view;
                _table.UpdateScores(_scoreboardNames, Scores(view));
                string inconsistency = _table.FindInconsistency(view);
                if (inconsistency != null)
                {
                    Debug.LogError($"[Escoba] La mesa no coincide con el host: {inconsistency}");
                }

                if (view.Phase == GamePhase.GameOver)
                {
                    ShowGameOver(view);
                    yield break;
                }

                if (view.Phase == GamePhase.RoundOver)
                {
                    yield return ShowRoundSummary(view);
                }
                else if (view.IsMyTurn)
                {
                    _clientController.RequestCommand(view, _client.SendCommand);
                    float turnSeconds = AppContext.Settings.OnlineTurnSeconds;
                    if (turnSeconds > 0f)
                    {
                        StartCountdown(turnSeconds);
                    }
                }
                else
                {
                    StopCountdown();
                    _clientController.CancelRequest(); // Por si el host jugó por nosotros al agotarse el tiempo.
                    _table.ShowThinking(view.CurrentSeat);
                }
            }
        }

        private float ThinkSeconds()
        {
            GameSettings settings = AppContext.Settings;
            float t = _pacingRng.Next(1001) / 1000f;
            return Mathf.Lerp(settings.BotThinkSecondsMin, settings.BotThinkSecondsMax, t) / (_table.Speed > 0f ? _table.Speed : 1f);
        }

        private void Rematch()
        {
            AppContext.PendingMatch = _config.WithSeed(null);
            SceneManager.LoadScene(SceneNames.Game);
        }

        private void GoToMenu()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
        }
    }
}
