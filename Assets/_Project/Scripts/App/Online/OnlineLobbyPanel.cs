using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Escoba.AI;
using Escoba.Core;
using Escoba.Net;
using Escoba.Net.Photon;
using Escoba.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Escoba.App
{
    /// <summary>
    /// Panel "Jugar online": crear una sala (tamaño, parejas y reglas), unirse con su código y la sala de
    /// espera. El anfitrión es el Master Client de la sesión de Photon y empieza la partida cuando hay al
    /// menos otro jugador; los asientos libres los ocupa la IA. Al empezar, la conexión pasa a la escena de
    /// partida por <see cref="AppContext.OnlineSession"/> y <see cref="MatchConfig.Online"/>.
    /// </summary>
    public sealed class OnlineLobbyPanel : MonoBehaviour
    {
        private const float ConnectTimeoutSeconds = 12f;
        private const int MaxCodeAttempts = 4;
        private const int MaxSeats = 4;

        [Header("Entrada")]
        [SerializeField] private GameObject _entryView;
        [SerializeField] private TMP_InputField _nameInput;
        [SerializeField] private TMP_InputField _codeInput;
        [Tooltip("Botones 2, 3 y 4 jugadores.")]
        [SerializeField] private Button[] _playerCountButtons = new Button[3];
        [Tooltip("Botones Individual y Por parejas.")]
        [SerializeField] private Button[] _modeButtons = new Button[2];
        [SerializeField] private Button[] _presetButtons = new Button[0];
        [SerializeField] private Button _createButton;
        [SerializeField] private Button _joinButton;
        [SerializeField] private Button _quickButton;
        [SerializeField] private Button _backButton;

        [Header("Salas abiertas")]
        [Tooltip("Filas del listado: contenedor, texto y botón Unirse de cada una (mismo orden).")]
        [SerializeField] private GameObject[] _roomRows = new GameObject[0];
        [SerializeField] private TMP_Text[] _roomRowTexts = new TMP_Text[0];
        [SerializeField] private Button[] _roomRowButtons = new Button[0];
        [Tooltip("Mensaje cuando no hay salas (buscando, vacío o error).")]
        [SerializeField] private LocalizedText _roomsMessage;

        [Header("Sala")]
        [SerializeField] private GameObject _roomView;
        [SerializeField] private LocalizedText _codeLabel;
        [SerializeField] private GameObject _shareHint;
        [SerializeField] private TMP_Text[] _seatTexts = new TMP_Text[MaxSeats];
        [SerializeField] private GameObject _hostControls;
        [SerializeField] private GameObject _clientHint;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _leaveButton;

        [Header("Estado")]
        [SerializeField] private LocalizedText _status;
        [SerializeField] private Color _selectedColor = new Color(0.95f, 0.78f, 0.25f, 1f);
        [SerializeField] private Color _normalColor = Color.white;

        private Action _onClosed;
        private bool _wired;
        private bool _busy;
        private int _playerCount = 2;
        private bool _teams;
        private int _presetIndex;

        private FusionSessionResult _session;
        private LobbyHost _host;
        private LobbyClient _client;
        private string _code;
        private int _generation;
        private FusionRoomBrowser _browser;
        private int _browseGeneration;

        /// <summary>Indica si el panel está abierto.</summary>
        public bool IsOpen => gameObject.activeSelf;

        /// <summary>Hay una sala abierta (anfitrión o invitado).</summary>
        public bool InRoom => _host != null || _client != null;

        /// <summary>Abre el panel en la pantalla de entrada.</summary>
        public void Open(Action onClosed = null)
        {
            Wire();
            _onClosed = onClosed;
            GameSettings settings = AppContext.Settings;
            _presetIndex = Mathf.Clamp(AppContext.Store.GetInt(SettingsKeys.LastPreset, settings.DefaultPresetIndex), 0, settings.Presets.Count - 1);
            _nameInput.SetTextWithoutNotify(AppContext.Store.GetString(SettingsKeys.OnlineName, string.Empty));
            _codeInput.SetTextWithoutNotify(string.Empty);
            gameObject.SetActive(true);
            ShowEntry();
        }

        /// <summary>Cierra el panel (y la sala, si había una abierta).</summary>
        public void Close()
        {
            StopBrowsing();
            LeaveRoom();
            gameObject.SetActive(false);
            Action callback = _onClosed;
            _onClosed = null;
            callback?.Invoke();
        }

        private void Wire()
        {
            if (_wired)
            {
                return;
            }

            _wired = true;
            for (int i = 0; i < _playerCountButtons.Length; i++)
            {
                int count = i + 2;
                _playerCountButtons[i].onClick.AddListener(() => SetPlayerCount(count));
            }

            _modeButtons[0].onClick.AddListener(() => SetTeams(false));
            _modeButtons[1].onClick.AddListener(() => SetTeams(true));
            for (int i = 0; i < _presetButtons.Length; i++)
            {
                int index = i;
                _presetButtons[i].onClick.AddListener(() => SetPreset(index));
            }

            _createButton.onClick.AddListener(() => _ = CreateRoomAsync());
            _joinButton.onClick.AddListener(() => _ = JoinRoomAsync());
            if (_quickButton != null)
            {
                _quickButton.onClick.AddListener(() => _ = QuickMatchAsync());
            }

            for (int i = 0; i < _roomRowButtons.Length; i++)
            {
                int row = i;
                _roomRowButtons[i].onClick.AddListener(() => JoinListedRoom(row));
            }

            _backButton.onClick.AddListener(Close);
            _startButton.onClick.AddListener(StartMatch);
            _leaveButton.onClick.AddListener(() =>
            {
                LeaveRoom();
                ShowEntry();
            });
            Localization.Service.LanguageChanged += OnLanguageChanged;
        }

        private void OnDestroy()
        {
            StopBrowsing();
            if (Localization.Service != null)
            {
                Localization.Service.LanguageChanged -= OnLanguageChanged;
            }
        }

        private readonly HashSet<string> _verifiedIds = new HashSet<string>();
        private bool _verifying;

        /// <summary>
        /// El host sustituye el nivel declarado por cada jugador por el del backend de ranking (una consulta
        /// por cambio de miembros; los ya verificados no se repiten). Sin backend o sin conexión se conserva
        /// el declarado.
        /// </summary>
        private void VerifyRatings()
        {
            string url = AppContext.Settings.RatingBackendUrl;
            if (_host == null || _verifying || string.IsNullOrEmpty(url))
            {
                return;
            }

            var pending = new List<string>();
            foreach (string id in _host.PlayerIds)
            {
                if (!string.IsNullOrEmpty(id) && !_verifiedIds.Contains(id) && !pending.Contains(id))
                {
                    pending.Add(id);
                }
            }

            if (pending.Count == 0)
            {
                return;
            }

            _verifying = true;
            StartCoroutine(RatingBackendClient.FetchRatings(url, pending.ToArray(), entries =>
            {
                _verifying = false;
                if (_host == null)
                {
                    return;
                }

                if (entries != null)
                {
                    foreach (BackendRatingEntry entry in entries)
                    {
                        _verifiedIds.Add(entry.id);
                        _host.SetVerifiedRating(entry.id, entry.rating);
                    }
                }

                VerifyRatings(); // por si entró alguien mientras se consultaba
            }));
        }

        private void OnLanguageChanged()
        {
            if (IsOpen && InRoom)
            {
                RefreshRoom();
            }
            else if (IsOpen && _entryView.activeSelf)
            {
                RefreshRooms();
            }
        }

        // ---------------------------------------------------------------- Entrada

        private void SetPlayerCount(int count)
        {
            _playerCount = count;
            if (count != 4)
            {
                _teams = false;
            }

            RefreshEntry();
        }

        private void SetTeams(bool teams)
        {
            _teams = teams && _playerCount == MaxSeats;
            RefreshEntry();
        }

        private void SetPreset(int index)
        {
            _presetIndex = index;
            RefreshEntry();
        }

        private void ShowEntry()
        {
            _entryView.SetActive(true);
            _roomView.SetActive(false);
            ClearStatus();
            RefreshEntry();
            StartBrowsing();
        }

        // ---------------------------------------------------------------- Listado de salas

        private enum RoomsState
        {
            Searching,
            Loaded,
            Unavailable,
        }

        private RoomsState _roomsState = RoomsState.Searching;

        private bool _browsing;

        /// <summary>Si se ha quedado sin listado (tras un intento de crear o unirse que falló), lo reanuda.</summary>
        private void ResumeBrowsing()
        {
            if (IsOpen && !InRoom && !_browsing && _entryView.activeSelf)
            {
                StartBrowsing();
            }
        }

        private void StartBrowsing()
        {
            StopBrowsing();
            _browsing = true;
            _roomsState = RoomsState.Searching;
            RefreshRooms();
            _ = BrowseAsync(_browseGeneration);
        }

        private void StopBrowsing()
        {
            _browsing = false;
            _browseGeneration++;
            if (_browser != null)
            {
                _browser.Changed -= RefreshRooms;
                _browser.Close();
                _browser = null;
            }
        }

        private async Task BrowseAsync(int generation)
        {
            GameObject owner = new GameObject("PhotonRoomBrowser");
            try
            {
                FusionRoomBrowser browser = await FusionRoomBrowser.OpenAsync(owner);
                if (generation != _browseGeneration || this == null)
                {
                    browser.Close(); // Mientras conectaba se cerró el panel o se entró en una sala.
                    return;
                }

                if (browser.Error != null)
                {
                    Debug.LogWarning($"[Escoba.Net] Listado de salas no disponible: {browser.Error}");
                    _roomsState = RoomsState.Unavailable;
                }
                else
                {
                    _browser = browser;
                    _roomsState = RoomsState.Loaded; // Photon enviará la lista (vacía o no) enseguida.
                    browser.Changed += RefreshRooms;
                }

                RefreshRooms();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (owner != null)
                {
                    Destroy(owner);
                }
            }
        }

        private void RefreshRooms()
        {
            if (_roomRows.Length == 0)
            {
                return;
            }

            IReadOnlyList<RoomInfo> rooms = _browser != null ? _browser.Rooms : Array.Empty<RoomInfo>();
            GameSettings settings = AppContext.Settings;
            for (int i = 0; i < _roomRows.Length; i++)
            {
                bool shown = i < rooms.Count;
                _roomRows[i].SetActive(shown);
                if (!shown)
                {
                    continue;
                }

                RoomInfo room = rooms[i];
                string shownName = PlayerNaming.OtherPlayerName(room.HostName);
                string host = string.IsNullOrEmpty(shownName) ? Localization.Get("player.human", 1) : shownName;
                string mode = Localization.Get(room.Teams ? "setup.mode.teams" : "setup.mode.individual");
                string preset = Localization.Get(settings.Presets[Mathf.Clamp(room.PresetIndex, 0, settings.Presets.Count - 1)].NameKey);
                _roomRowTexts[i].text = host + "\n" + Localization.Get("online.rooms.detail", room.Capacity, mode, preset, room.Players);
            }

            bool any = rooms.Count > 0;
            _roomsMessage.gameObject.SetActive(!any);
            if (!any)
            {
                switch (_roomsState)
                {
                    case RoomsState.Loaded:
                        _roomsMessage.Set("online.rooms.empty");
                        break;
                    case RoomsState.Unavailable:
                        _roomsMessage.Set("online.rooms.unavailable");
                        break;
                    default:
                        _roomsMessage.Set("online.rooms.searching");
                        break;
                }
            }
        }

        private void JoinListedRoom(int row)
        {
            IReadOnlyList<RoomInfo> rooms = _browser != null ? _browser.Rooms : Array.Empty<RoomInfo>();
            if (_busy || row >= rooms.Count)
            {
                return;
            }

            _ = JoinRoomAsync(rooms[row].Code);
        }

        private void RefreshEntry()
        {
            for (int i = 0; i < _playerCountButtons.Length; i++)
            {
                _playerCountButtons[i].image.color = i + 2 == _playerCount ? _selectedColor : _normalColor;
            }

            _modeButtons[0].image.color = _teams ? _normalColor : _selectedColor;
            _modeButtons[1].image.color = _teams ? _selectedColor : _normalColor;
            _modeButtons[1].interactable = _playerCount == MaxSeats && !_busy;
            for (int i = 0; i < _presetButtons.Length; i++)
            {
                _presetButtons[i].image.color = i == _presetIndex ? _selectedColor : _normalColor;
            }

            _createButton.interactable = !_busy;
            _joinButton.interactable = !_busy;
            if (_quickButton != null)
            {
                _quickButton.interactable = !_busy && !_quickSearching;
            }

            _backButton.interactable = !_busy;
        }

        /// <summary>Nombre del jugador; si el texto escrito no está permitido, avisa y devuelve false.</summary>
        private bool TryGetPlayerName(out string name)
        {
            if (PlayerNameRules.IsOffensive(_nameInput.text))
            {
                name = string.Empty;
                ShowStatus("online.error.bad_name");
                return false;
            }

            name = PlayerName();
            return true;
        }

        private string PlayerName()
        {
            string name = PlayerNameRules.Sanitize(_nameInput.text);
            AppContext.Store.SetString(SettingsKeys.OnlineName, name ?? string.Empty);
            AppContext.Store.Save();
            return name ?? string.Empty;
        }

        // ---------------------------------------------------------------- Partida rápida

        private bool _quickSearching;
        private bool _quickRoom;
        private bool _autoStarting;

        private string FindQuickRoom()
        {
            IReadOnlyList<RoomInfo> rooms = _browser != null ? _browser.Rooms : Array.Empty<RoomInfo>();
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Quick && rooms[i].HasFreeSeat)
                {
                    return rooms[i].Code;
                }
            }

            return null;
        }

        /// <summary>
        /// Partida rápida: se une a una sala rápida abierta o, si no hay ninguna, crea una (2 jugadores,
        /// individual, reglas por defecto) que empieza sola cuando llega el rival.
        /// </summary>
        private async Task QuickMatchAsync()
        {
            if (_busy || _quickSearching)
            {
                return;
            }

            if (IsLocalBanned())
            {
                return;
            }

            if (!TryGetPlayerName(out _))
            {
                return;
            }

            _quickSearching = true;
            RefreshEntry();
            ShowStatus("online.quick.searching");
            string code = null;
            bool proceed = false;
            try
            {
                // Se espera al primer listado para no crear sala si ya hay una abierta.
                float deadline = Time.realtimeSinceStartup + 3f;
                while (_roomsState == RoomsState.Searching && Time.realtimeSinceStartup < deadline && IsOpen && _entryView.activeSelf)
                {
                    await Task.Yield();
                }

                code = FindQuickRoom();
                if (code == null)
                {
                    // Un retraso aleatorio y una segunda mirada evitan que dos jugadores creen sala a la vez.
                    float jitter = Time.realtimeSinceStartup + UnityEngine.Random.Range(0.2f, 1.6f);
                    while (Time.realtimeSinceStartup < jitter && IsOpen && _entryView.activeSelf)
                    {
                        await Task.Yield();
                    }

                    code = FindQuickRoom();
                }

                proceed = IsOpen && _entryView.activeSelf;
            }
            finally
            {
                _quickSearching = false;
                RefreshEntry();
            }

            if (!proceed)
            {
                return;
            }

            if (code != null)
            {
                await JoinRoomAsync(code);
            }
            else
            {
                await CreateRoomAsync(true);
            }
        }

        private IEnumerator StartQuickMatchSoon()
        {
            yield return new WaitForSecondsRealtime(1.5f); // Se ve el nombre del rival antes de empezar.
            _autoStarting = false;
            if (_host != null && _quickRoom && _host.CanStart)
            {
                StartMatch();
            }
        }

        // ---------------------------------------------------------------- Conexión

        private async Task CreateRoomAsync(bool quick = false)
        {
            if (_busy)
            {
                return;
            }

            if (IsLocalBanned())
            {
                return;
            }

            if (!TryGetPlayerName(out _))
            {
                return;
            }

            SetBusy(true);
            StopBrowsing();
            int generation = ++_generation;
            try
            {
                string name = PlayerName();
                GameSettings settings = AppContext.Settings;
                int capacity = quick ? 2 : _playerCount;
                bool teams = !quick && _teams;
                int presetIndex = quick ? settings.DefaultPresetIndex : _presetIndex;
                var rng = new Pcg32Random((ulong)DateTime.UtcNow.Ticks);
                for (int attempt = 0; attempt < MaxCodeAttempts; attempt++)
                {
                    string code = RoomCode.Generate(rng);
                    var advert = new RoomInfo(code, name, capacity, 1, teams, presetIndex, quick);
                    FusionSessionResult session = await Connect(code, capacity, advert);
                    if (generation != _generation || !IsOpen)
                    {
                        session?.Shutdown();
                        return;
                    }

                    if (session == null)
                    {
                        return; // El error ya se ha mostrado.
                    }

                    if (!session.Transport.IsHost)
                    {
                        // Ese código ya lo usaba otra sala: se prueba con otro.
                        session.Shutdown();
                        continue;
                    }

                    _session = session;
                    AppContext.OnlineSession = session;
                    _code = code;
                    _quickRoom = quick;
                    _host = new LobbyHost(session.Transport, capacity, teams, presetIndex, name, AppContext.Rating.Rating, AppContext.Rating.PlayerId, AppContext.Bans.IsBanned);
                    _host.MembersChanged += RefreshRoom;
                    _host.MembersChanged += VerifyRatings;
                    _verifiedIds.Clear();
                    ShowRoom();
                    VerifyRatings();
                    return;
                }

                ShowStatus("online.error.connect", "-");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ShowStatus("online.error.connect", e.Message);
            }
            finally
            {
                SetBusy(false);
                ResumeBrowsing();
            }
        }

        private async Task JoinRoomAsync(string codeOverride = null)
        {
            if (_busy)
            {
                return;
            }

            if (IsLocalBanned())
            {
                return;
            }

            string code = RoomCode.Normalize(codeOverride ?? _codeInput.text);
            if (code == null)
            {
                ShowStatus("online.error.bad_code");
                return;
            }

            if (!TryGetPlayerName(out _))
            {
                return;
            }

            SetBusy(true);
            StopBrowsing();
            int generation = ++_generation;
            try
            {
                string name = PlayerName();
                FusionSessionResult session = await Connect(code, MaxSeats, null);
                if (generation != _generation || !IsOpen)
                {
                    session?.Shutdown();
                    return;
                }

                if (session == null)
                {
                    return;
                }

                if (session.Transport.IsHost)
                {
                    // Nadie la había creado: Photon acaba de abrir una sala vacía con ese código.
                    session.Shutdown();
                    ShowStatus("online.error.no_room");
                    return;
                }

                float deadline = Time.realtimeSinceStartup + ConnectTimeoutSeconds;
                float nextQuery = 0f;
                while (session.Transport.HostPeerId < 0 && Time.realtimeSinceStartup < deadline && generation == _generation && IsOpen)
                {
                    if (Time.realtimeSinceStartup >= nextQuery)
                    {
                        session.Transport.QueryHost(); // Por si el anuncio del host llegó antes de escuchar.
                        nextQuery = Time.realtimeSinceStartup + 1f;
                    }

                    await Task.Yield();
                }

                if (generation != _generation || !IsOpen)
                {
                    session.Shutdown();
                    return;
                }

                if (session.Transport.HostPeerId < 0)
                {
                    session.Shutdown();
                    ShowStatus("online.error.timeout");
                    return;
                }

                _session = session;
                AppContext.OnlineSession = session;
                _code = code;
                _client = new LobbyClient(session.Transport, session.Transport.HostPeerId, name, AppContext.Rating.Rating, AppContext.Rating.PlayerId);
                _client.Updated += OnClientUpdated;
                _client.Rejected += OnClientRejected;
                _client.Started += OnClientStarted;
                _client.HostLeft += OnHostLeft;
                _client.Join();

                ShowStatus("online.connecting");
                float answer = Time.realtimeSinceStartup + ConnectTimeoutSeconds;
                float nextHello = Time.realtimeSinceStartup + 2f;
                while (_client != null && _client.Seat < 0 && Time.realtimeSinceStartup < answer && generation == _generation && IsOpen)
                {
                    if (Time.realtimeSinceStartup >= nextHello)
                    {
                        _client.Join(); // El host ignora los saludos repetidos del mismo jugador.
                        nextHello = Time.realtimeSinceStartup + 2f;
                    }

                    await Task.Yield();
                }

                if (_client != null && _client.Seat < 0 && generation == _generation)
                {
                    LeaveRoom();
                    ShowEntry();
                    ShowStatus("online.error.timeout");
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                LeaveRoom();
                ShowEntry();
                ShowStatus("online.error.connect", e.Message);
            }
            finally
            {
                SetBusy(false);
                ResumeBrowsing();
            }
        }

        /// <summary>Entra en la sesión de Photon con ese código; muestra el error y devuelve null si falla.</summary>
        /// <param name="advert">Datos públicos de la sala si la crea este dispositivo; null si solo se une.</param>
        private async Task<FusionSessionResult> Connect(string code, int capacity, RoomInfo advert)
        {
            ShowStatus("online.connecting");
            var owner = new GameObject("Photon");
            DontDestroyOnLoad(owner); // La conexión sobrevive al cambio a la escena de partida.
            FusionSessionResult session = await FusionSessionLauncher.StartAsync(owner, RoomCode.SessionName(code), capacity, advert);
            if (!session.Ok)
            {
                Destroy(owner);
                ShowStatus("online.error.connect", session.Error);
                return null;
            }

            ClearStatus();
            return session;
        }

        // ---------------------------------------------------------------- Sala

        private void ShowRoom()
        {
            _entryView.SetActive(false);
            _roomView.SetActive(true);
            ClearStatus();
            RefreshRoom();
        }

        private void RefreshRoom()
        {
            bool isHost = _host != null;
            IReadOnlyList<string> names = isHost ? _host.Names : _client?.Names ?? Array.Empty<string>();
            int capacity = isHost ? _host.Capacity : _client != null ? _client.Capacity : 0;
            int mySeat = isHost ? 0 : _client?.Seat ?? -1;

            _codeLabel.Set("online.room_code", _code);
            bool quickHost = isHost && _quickRoom;
            _shareHint.SetActive(isHost && !_quickRoom);
            for (int seat = 0; seat < _seatTexts.Length; seat++)
            {
                _seatTexts[seat].gameObject.SetActive(seat < capacity);
                if (seat >= capacity)
                {
                    continue;
                }

                if (seat < names.Count)
                {
                    string shown = seat == mySeat ? names[seat] : PlayerNaming.OtherPlayerName(names[seat]);
                    string name = string.IsNullOrEmpty(shown) ? Localization.Get("player.human", seat + 1) : shown;
                    string tag = seat == 0 ? " " + Localization.Get("online.host_tag") : string.Empty;
                    if (seat == mySeat)
                    {
                        tag += " " + Localization.Get("online.you_tag");
                    }

                    IReadOnlyList<int> ratings = isHost ? _host.Ratings : _client?.Ratings;
                    string level = ratings != null && seat < ratings.Count ? $" <size=70%>({ratings[seat]})</size>" : string.Empty;
                    _seatTexts[seat].text = name + level + tag;
                }
                else
                {
                    _seatTexts[seat].text = Localization.Get("online.seat_empty");
                }
            }

            _hostControls.SetActive(isHost && !_quickRoom);
            _clientHint.SetActive(!isHost);
            _startButton.interactable = isHost && _host.CanStart;
            if (quickHost)
            {
                // Partida rápida: no hay botón de empezar, arranca sola al llegar el rival.
                if (_host.CanStart)
                {
                    ShowStatus("online.quick.found");
                    if (!_autoStarting)
                    {
                        _autoStarting = true;
                        StartCoroutine(StartQuickMatchSoon());
                    }
                }
                else
                {
                    ShowStatus("online.quick.searching");
                }
            }
        }

        private void OnClientUpdated()
        {
            if (!_roomView.activeSelf)
            {
                ShowRoom();
            }
            else
            {
                RefreshRoom();
            }
        }

        private void OnClientRejected(LobbyError error)
        {
            LeaveRoom();
            ShowEntry();
            ShowStatus(error == LobbyError.RoomFull ? "online.error.full"
                : error == LobbyError.Banned ? "online.error.banned"
                : "online.error.started");
        }

        private void OnHostLeft()
        {
            LeaveRoom();
            ShowEntry();
            ShowStatus("online.error.host_left");
        }

        private void LeaveRoom()
        {
            if (_host != null)
            {
                _host.MembersChanged -= RefreshRoom;
                _host.Detach();
                _host = null;
            }

            if (_client != null)
            {
                _client.Updated -= OnClientUpdated;
                _client.Rejected -= OnClientRejected;
                _client.Started -= OnClientStarted;
                _client.HostLeft -= OnHostLeft;
                _client.Detach();
                _client = null;
            }

            if (_session != null)
            {
                _session = null;
                AppContext.LeaveOnlineSession();
            }

            _quickRoom = false;
            _generation++;
        }

        // ---------------------------------------------------------------- Empezar

        private void StartMatch()
        {
            if (_host == null || !_host.CanStart)
            {
                ShowStatus("online.error.need_player");
                return;
            }

            LobbyStartInfo info = _host.Start();
            _host.MembersChanged -= RefreshRoom;
            _host.Detach();
            _host = null;

            GameSettings settings = AppContext.Settings;
            RulesPreset preset = settings.Presets[Mathf.Clamp(info.PresetIndex, 0, settings.Presets.Count - 1)];
            OnlineLink link = OnlineLink.ForHost(_session.Transport, info.RemoteSeats);
            AppContext.PendingMatch = MatchConfig.OnlineHost(preset, BotDifficulty.Medium, info.Capacity, info.Teams,
                info.LocalSeat, link, null, info.Names, info.Ratings, info.PlayerIds);
            _session.CloseToNewPlayers(); // Ya no aparece en el listado ni admite a nadie más.
            _session = null; // Desde ahora la conexión es de la partida (AppContext.OnlineSession).
            SceneManager.LoadScene(SceneNames.Game);
        }

        private void OnClientStarted(LobbyStartInfo info)
        {
            OnlineLink link = OnlineLink.ForClient(_session.Transport, _client.HostPeerId);
            AppContext.PendingMatch = MatchConfig.OnlineClient(info.Capacity, info.Teams, info.LocalSeat, link, info.IsHuman, info.Names, info.Ratings, info.PlayerIds);
            _client.Updated -= OnClientUpdated;
            _client.Rejected -= OnClientRejected;
            _client.Started -= OnClientStarted;
            _client.HostLeft -= OnHostLeft;
            _client.Detach();
            _client = null;
            _session = null;
            SceneManager.LoadScene(SceneNames.Game);
        }

        // ---------------------------------------------------------------- Estado

        private void SetBusy(bool busy)
        {
            _busy = busy;
            RefreshEntry();
        }

        /// <summary>Si el identificador de este dispositivo está baneado, avisa y no deja usar el modo online.</summary>
        private bool IsLocalBanned()
        {
            if (!AppContext.Bans.IsBanned(AppContext.Rating.PlayerId))
            {
                return false;
            }

            ShowStatus("online.error.banned");
            return true;
        }

        private void ShowStatus(string key, params object[] args)
        {
            _status.gameObject.SetActive(true);
            _status.Set(key, args);
        }

        private void ClearStatus()
        {
            _status.gameObject.SetActive(false);
        }
    }
}
