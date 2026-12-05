using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ToiletCity
{
    /// <summary>
    /// Creates/configures the session and draws a dependency-free Russian UI.
    /// The project ships with the Arena scene; runtime creation is only a fallback.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }
        public static bool MenuOpen { get; private set; } = true;

        private NetworkManager _networkManager;
        private UnityTransport _transport;
        private GameObject _playerPrefab;
        private NetworkGameManager _gameManager;
        private Camera _menuCamera;

        private string _ipAddress = "127.0.0.1";
        private CharacterClass _selectedClass = CharacterClass.Cameraman;
        private string _notice = "Откройте город, подключите друга и ломайте всё вокруг.";
        private float _noticeUntil = 8f;
        private bool _showMenu = true;
        private bool _connectionPending;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _boxStyle;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            MenuOpen = true;
            GameEvents.Notice += OnNotice;
        }

        private void Start()
        {
            CreateCity();
            ConfigureNetwork();
            SubscribeToNetworkEvents();
            ApplySavedClass();
        }

        private void Update()
        {
            if (_menuCamera != null)
            {
                _menuCamera.enabled = NetworkPlayer.Local == null;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ToggleMenu();
            }

            if (NetworkPlayer.Local != null)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) NetworkPlayer.Local.SelectClass(CharacterClass.Toilet);
                if (Input.GetKeyDown(KeyCode.Alpha2)) NetworkPlayer.Local.SelectClass(CharacterClass.Cameraman);
                if (Input.GetKeyDown(KeyCode.Alpha3)) NetworkPlayer.Local.SelectClass(CharacterClass.Speakerman);
                if (Input.GetKeyDown(KeyCode.V)) NetworkPlayer.Local.ToggleVR();
            }

            if (!_showMenu && NetworkPlayer.Local != null && !NetworkPlayer.Local.IsVRActive &&
                Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
            {
                Cursor.lockState = CursorLockMode.Locked;
            }
        }

        private void OnDestroy()
        {
            UnsubscribeFromNetworkEvents();
            GameEvents.Notice -= OnNotice;
        }

        private void CreateCity()
        {
            if (CityGenerator.Instance == null)
            {
                GameObject cityObject = new GameObject("City");
                DontDestroyOnLoad(cityObject);
                CityGenerator generator = cityObject.AddComponent<CityGenerator>();
                generator.Generate();
            }

            GameObject menuCameraObject = new GameObject("MenuCamera");
            menuCameraObject.transform.SetParent(transform, false);
            menuCameraObject.transform.position = new Vector3(52f, 34f, 52f);
            menuCameraObject.transform.LookAt(new Vector3(16f, 4f, 16f));
            _menuCamera = menuCameraObject.AddComponent<Camera>();
            _menuCamera.nearClipPlane = 0.1f;
            _menuCamera.farClipPlane = 260f;
            _menuCamera.fieldOfView = 55f;
            _menuCamera.backgroundColor = new Color(0.63f, 0.70f, 0.77f);
            _menuCamera.enabled = true;
        }

        private void ConfigureNetwork()
        {
            _networkManager = FindObjectOfType<NetworkManager>();
            if (_networkManager == null)
            {
                GameObject managerObject = new GameObject("NetworkManager");
                DontDestroyOnLoad(managerObject);
                _transport = managerObject.AddComponent<UnityTransport>();
                _networkManager = managerObject.AddComponent<NetworkManager>();
            }
            else
            {
                DontDestroyOnLoad(_networkManager.gameObject);
            }

            _transport = _networkManager.GetComponent<UnityTransport>();
            if (_transport == null)
            {
                _transport = _networkManager.gameObject.AddComponent<UnityTransport>();
            }

            _gameManager = FindObjectOfType<NetworkGameManager>();
            if (_gameManager == null)
            {
                GameObject gameManagerObject = new GameObject("NetworkGameManager");
                DontDestroyOnLoad(gameManagerObject);
                gameManagerObject.AddComponent<NetworkObject>();
                _gameManager = gameManagerObject.AddComponent<NetworkGameManager>();
            }

            if (_gameManager.GetComponent<NetworkObject>() == null)
            {
                _gameManager.gameObject.AddComponent<NetworkObject>();
            }

            _playerPrefab = CreatePlayerPrefab();
            _networkManager.NetworkConfig = new NetworkConfig
            {
                PlayerPrefab = _playerPrefab,
                NetworkTransport = _transport,
                EnableSceneManagement = true,
                ConnectionApproval = true,
                ForceSamePrefabs = false
            };

            _networkManager.ConnectionApprovalCallback = ApproveConnection;
            _transport.SetConnectionData("0.0.0.0", GameRules.ServerPort, "0.0.0.0");
        }

        private GameObject CreatePlayerPrefab()
        {
            GameObject prefab = new GameObject("NetworkPlayerPrefab");
            prefab.SetActive(false);
            prefab.layer = 2;
            DontDestroyOnLoad(prefab);
            prefab.AddComponent<NetworkObject>();
            prefab.AddComponent<CharacterController>();
            prefab.AddComponent<NetworkPlayer>();
            return prefab;
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool hasFreeSlot = _networkManager.ConnectedClients.Count < GameRules.MaxPlayers;
            response.Approved = hasFreeSlot;
            response.CreatePlayerObject = true;
            response.Pending = false;
            response.Reason = hasFreeSlot ? null : "Сервер заполнен (максимум 16 игроков).";
        }

        private void SubscribeToNetworkEvents()
        {
            _networkManager.OnClientConnectedCallback += OnClientConnected;
            _networkManager.OnClientDisconnectCallback += OnClientDisconnected;
        }

        private void UnsubscribeFromNetworkEvents()
        {
            if (_networkManager == null)
            {
                return;
            }

            _networkManager.OnClientConnectedCallback -= OnClientConnected;
            _networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        private void OnClientConnected(ulong clientId)
        {
            _connectionPending = false;
            _showMenu = false;
            MenuOpen = false;
            if (NetworkPlayer.Local != null)
            {
                NetworkPlayer.Local.SelectClass(_selectedClass);
                if (!NetworkPlayer.Local.IsVRActive)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                }
            }

            ShowNotice($"Подключено. ID игрока: {clientId}");
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                _connectionPending = false;
                _showMenu = true;
                MenuOpen = true;
                Cursor.lockState = CursorLockMode.None;
                ShowNotice("Соединение закрыто.");
            }
        }

        private void StartHost()
        {
            CloseMenuAndLockCursor();
            _transport.SetConnectionData("0.0.0.0", GameRules.ServerPort, "0.0.0.0");
            if (_networkManager.StartHost())
            {
                ShowNotice("Сервер запущен. Друзья могут подключаться к вашему IP.");
            }
            else
            {
                ShowNotice("Не удалось запустить сервер.");
                OpenMenu();
            }
        }

        private void StartClient()
        {
            if (string.IsNullOrWhiteSpace(_ipAddress))
            {
                ShowNotice("Введите IP хоста.");
                return;
            }

            CloseMenuAndLockCursor();
            _connectionPending = true;
            _transport.SetConnectionData(_ipAddress.Trim(), GameRules.ServerPort, "0.0.0.0");
            if (_networkManager.StartClient())
            {
                ShowNotice($"Подключение к {_ipAddress.Trim()}:{GameRules.ServerPort}...");
            }
            else
            {
                _connectionPending = false;
                ShowNotice("Не удалось начать подключение.");
                OpenMenu();
            }
        }

        private void StartDedicatedServer()
        {
            CloseMenuAndLockCursor();
            _transport.SetConnectionData("0.0.0.0", GameRules.ServerPort, "0.0.0.0");
            if (_networkManager.StartServer())
            {
                ShowNotice("Выделенный сервер запущен без игрока.");
            }
            else
            {
                ShowNotice("Не удалось запустить выделенный сервер.");
                OpenMenu();
            }
        }

        private void Disconnect()
        {
            if (_networkManager != null && _networkManager.IsListening)
            {
                _networkManager.Shutdown();
            }

            OpenMenu();
            ShowNotice("Вы вышли из игры.");
        }

        private void ToggleMenu()
        {
            if (_showMenu)
            {
                if (_networkManager != null && _networkManager.IsListening)
                {
                    CloseMenuAndLockCursor();
                }
            }
            else
            {
                OpenMenu();
            }
        }

        private void OpenMenu()
        {
            _showMenu = true;
            MenuOpen = true;
            Cursor.lockState = CursorLockMode.None;
        }

        private void CloseMenuAndLockCursor()
        {
            _showMenu = false;
            MenuOpen = false;
            if (NetworkPlayer.Local == null || !NetworkPlayer.Local.IsVRActive)
            {
                Cursor.lockState = CursorLockMode.Locked;
            }
        }

        private void ApplySavedClass()
        {
            _selectedClass = (CharacterClass)PlayerPrefs.GetInt("ToiletCityClass", (int)CharacterClass.Cameraman);
            if ((int)_selectedClass < (int)CharacterClass.Toilet || (int)_selectedClass > (int)CharacterClass.Speakerman)
            {
                _selectedClass = CharacterClass.Cameraman;
            }
        }

        private void OnNotice(string message)
        {
            ShowNotice(message);
        }

        private void ShowNotice(string message)
        {
            _notice = message;
            _noticeUntil = Time.time + 4.5f;
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
            {
                return;
            }

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 42,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                wordWrap = true
            };
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                fixedHeight = 44
            };
            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 16,
                padding = new RectOffset(18, 18, 14, 14),
                wordWrap = true
            };
        }

        private void OnGUI()
        {
            EnsureStyles();
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 760f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            if (_showMenu)
            {
                GUI.DrawTexture(new Rect(0f, 0f, width, height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.035f, 0.045f, 0.06f, 0.62f), 0f, 0f);
                DrawMainMenu(width, height);
            }
            else
            {
                DrawHud(width, height);
            }
        }

        private void DrawMainMenu(float width, float height)
        {
            const float panelWidth = 760f;
            const float panelHeight = 680f;
            Rect panel = new Rect((width - panelWidth) * 0.5f, (height - panelHeight) * 0.5f, panelWidth, panelHeight);
            GUILayout.BeginArea(panel, GUI.skin.box);

            GUILayout.Label("TOILET CITY", _titleStyle);
            GUILayout.Label("VR ARENA · процедурный город · 2–16 игроков", _subtitleStyle);
            GUILayout.Space(8f);

            if (Time.time < _noticeUntil)
            {
                GUILayout.Label(_notice, _labelStyle);
            }

            GUILayout.Space(6f);
            GUILayout.Label("Адрес хоста", _labelStyle);
            _ipAddress = GUILayout.TextField(_ipAddress, GUILayout.Height(34f));

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Создать сервер", _buttonStyle)) StartHost();
            if (GUILayout.Button("Подключиться", _buttonStyle)) StartClient();
            if (GUILayout.Button("Только сервер", _buttonStyle)) StartDedicatedServer();
            GUILayout.EndHorizontal();

            GUILayout.Space(14f);
            GUILayout.Label("Выберите персонажа (клавиши 1 / 2 / 3 в игре)", _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("1 · Туалет-танк\n140 HP · ближний бой", _buttonStyle)) SelectClass(CharacterClass.Toilet);
            if (GUILayout.Button("2 · Камера-стрелок\n100 HP · дальний бой", _buttonStyle)) SelectClass(CharacterClass.Cameraman);
            if (GUILayout.Button("3 · Спикер-штурмовик\n100 HP · быстрый", _buttonStyle)) SelectClass(CharacterClass.Speakerman);
            GUILayout.EndHorizontal();

            GUILayout.Space(12f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Включить / выключить VR", _buttonStyle))
            {
                if (NetworkPlayer.Local != null) NetworkPlayer.Local.ToggleVR();
                else ShowNotice("VR можно включить после подключения к матчу.");
            }

            if (_networkManager != null && _networkManager.IsListening)
            {
                if (GUILayout.Button("Выйти из сети", _buttonStyle)) Disconnect();
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            GUILayout.Label(
                "Управление: WASD — движение, Shift — бег, Space — прыжок, Ctrl — медленный шаг.\n" +
                "ЛКМ — удар/атака, ПКМ — выстрел, Esc — меню. Здания имеют серверное здоровье и обрушаются.\n" +
                "VR: левый стик — движение, правый стик — поворот на 45°, грип — бег, левый триггер — удар, правый — выстрел.",
                _boxStyle);

            GUILayout.EndArea();
        }

        private void SelectClass(CharacterClass characterClass)
        {
            _selectedClass = characterClass;
            PlayerPrefs.SetInt("ToiletCityClass", (int)characterClass);
            PlayerPrefs.Save();
            if (NetworkPlayer.Local != null)
            {
                NetworkPlayer.Local.SelectClass(characterClass);
            }

            ShowNotice($"Выбран класс: {NetworkPlayer.GetClassName(characterClass)}");
        }

        private void DrawHud(float width, float height)
        {
            NetworkPlayer local = NetworkPlayer.Local;
            if (_connectionPending && local == null)
            {
                GUI.Box(new Rect(width * 0.5f - 220f, height * 0.5f - 45f, 440f, 90f), "Подключение к серверу...", _boxStyle);
                return;
            }

            if (local == null)
            {
                GUI.Box(new Rect(width * 0.5f - 240f, height * 0.5f - 35f, 480f, 70f),
                    _networkManager != null && _networkManager.IsServer
                        ? "Сервер работает. Ожидание игроков..."
                        : "Ожидание создания персонажа...", _boxStyle);
                return;
            }

            GUI.Box(new Rect(24f, 24f, 340f, 430f), "", GUI.skin.box);
            GUILayout.BeginArea(new Rect(40f, 38f, 308f, 400f));
            GUILayout.Label("ИГРОКИ", _labelStyle);
            foreach (var client in _networkManager.ConnectedClients)
            {
                NetworkPlayer player = client.Value.PlayerObject != null
                    ? client.Value.PlayerObject.GetComponent<NetworkPlayer>()
                    : null;
                if (player == null)
                {
                    continue;
                }

                string marker = player.IsOwner ? " ›" : string.Empty;
                GUILayout.Label($"{marker} {client.Key}: {NetworkPlayer.GetClassName(player.Class)}   {player.Kills}/{player.Deaths}", _labelStyle);
            }

            GUILayout.EndArea();

            GUI.Box(new Rect(width - 286f, 24f, 262f, 92f), "", GUI.skin.box);
            GUILayout.BeginArea(new Rect(width - 270f, 36f, 230f, 72f));
            GUILayout.Label($"HP  {local.Health} / {local.MaxHealth}", _labelStyle);
            GUILayout.Label($"Убийства: {local.Kills}   Смерти: {local.Deaths}", _labelStyle);
            GUILayout.EndArea();

            float healthRatio = Mathf.Clamp01(local.Health / (float)local.MaxHealth);
            GUI.DrawTexture(new Rect(width - 272f, 100f, 234f * healthRatio, 8f), Texture2D.whiteTexture, ScaleMode.StretchToFill,
                false, 0f, Color.Lerp(new Color(0.85f, 0.16f, 0.10f), new Color(0.22f, 0.78f, 0.38f), healthRatio), 0f, 0f);

            if (!local.IsVRActive)
            {
                DrawCrosshair(new Vector2(width * 0.5f, height * 0.5f));
            }

            if (Time.time < _noticeUntil)
            {
                Rect notice = new Rect(width * 0.5f - 330f, 24f, 660f, 58f);
                GUI.Box(notice, _notice, _boxStyle);
            }

            GUILayout.BeginArea(new Rect(24f, height - 104f, 520f, 82f));
            GUILayout.Label($"{NetworkPlayer.GetClassName(local.Class)} · {(local.IsVRActive ? "VR" : "Монитор")}", _labelStyle);
            GUILayout.Label("Esc — меню · 1/2/3 — класс · V — VR", _labelStyle);
            GUILayout.EndArea();

            if (local.IsDead)
            {
                GUI.Box(new Rect(width * 0.5f - 230f, height * 0.5f - 50f, 460f, 100f),
                    "ВЫ ВЫВЕДЕНЫ ИЗ СТРОЯ\nВозрождение через 3 секунды", _boxStyle);
            }
        }

        private static void DrawCrosshair(Vector2 center)
        {
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            GUI.DrawTexture(new Rect(center.x - 9f, center.y - 1f, 18f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(center.x - 1f, center.y - 9f, 2f, 18f), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
