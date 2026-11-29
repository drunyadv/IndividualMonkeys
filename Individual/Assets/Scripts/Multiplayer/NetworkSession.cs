using System;
using System.Linq;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OopsAllMonkeys.Multiplayer
{
    public enum SessionState { Menu, Connecting, Joining, Lobby, Loading, Playing, Leaving }

    // One persistent coordinator. Gameplay systems consume properties/events, not menu widgets.
    public sealed class NetworkSession : MonoBehaviourPunCallbacks
    {
        private const string MenuStatus = "Choose solo or invite up to three friends.";
        public static NetworkSession Instance { get; private set; }
        public MultiplayerSettings Settings { get; private set; }
        public SessionState State { get; private set; }
        public string Status { get; private set; } = MenuStatus;
        public event Action Changed;
        public event Action<Player> AuthorityChanged;
        public bool IsBusy => State == SessionState.Connecting || State == SessionState.Joining ||
                              State == SessionState.Loading || State == SessionState.Leaving;
        public byte Phase => PhotonNetwork.CurrentRoom?.CustomProperties[SessionRules.PhaseKey] is byte value
            ? value : SessionRules.LobbyPhase;
        public double StartedAt => PhotonNetwork.CurrentRoom?.CustomProperties[SessionRules.StartedAtKey] is double value ? value : 0d;
        public int Seed => PhotonNetwork.CurrentRoom?.CustomProperties[SessionRules.SeedKey] is int value ? value : 0;
        public bool CanStart => PhotonNetwork.InRoom && SessionRules.CanStart(PhotonNetwork.IsMasterClient,
            Phase, PhotonNetwork.PlayerList.Select(IsReady));

        private bool createRoom;
        private string roomCode;
        private float operationStarted;
        private bool returningToMenu;
        private bool loadingMenu;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene != "Bootstrap" && scene != "MainMenu" && scene != "Game") return;
            EnsureExists();
            if (scene == "Bootstrap") SceneManager.LoadScene(Instance.Settings.menuScene);
        }

        public static void EnsureExists()
        {
            if (Instance == null) new GameObject("Network Session").AddComponent<NetworkSession>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Settings = Resources.Load<MultiplayerSettings>("MultiplayerSettings");
            if (Settings == null) Settings = ScriptableObject.CreateInstance<MultiplayerSettings>();
            PhotonNetwork.AutomaticallySyncScene = true;
            PhotonNetwork.GameVersion = SessionRules.ProtocolVersion;
            PhotonNetwork.SendRate = Settings.sendRate;
            PhotonNetwork.SerializationRate = Settings.serializationRate;
            Application.runInBackground = true;
            SceneManager.sceneLoaded += SceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (Instance == this) Instance = null;
        }

        public static bool IsReady(Player player) => player.CustomProperties[SessionRules.ReadyKey] is bool ready && ready;

        public void Host(string nickname) => BeginOnline(nickname, true, null);
        public void Join(string nickname, string code) => BeginOnline(nickname, false, code);

        private void BeginOnline(string nickname, bool hosting, string code)
        {
            if (IsBusy || PhotonNetwork.InRoom) return;
            code = SessionRules.NormalizeRoomCode(code);
            if (!hosting && !SessionRules.IsValidRoomCode(code)) { SetStatus("Enter a six-character room code."); return; }
            if (PhotonNetwork.PhotonServerSettings == null ||
                !Guid.TryParse(PhotonNetwork.PhotonServerSettings.AppSettings.AppIdRealtime, out _))
            { SetStatus("Set a PUN App ID in PhotonServerSettings. Solo is available without it."); return; }
            createRoom = hosting;
            roomCode = hosting ? SessionRules.CreateRoomCode() : code;
            returningToMenu = false;
            SetNickname(nickname);
            if (PhotonNetwork.IsConnectedAndReady) { JoinPendingRoom(); return; }
            SetState(SessionState.Connecting, "Connecting to Photon...");
            var appSettings = PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(new AppSettings());
            appSettings.FixedRegion = Settings.region;
            if (!PhotonNetwork.ConnectUsingSettings(appSettings)) Fail("Could not start the connection. Try again.");
        }

        public void StartSolo(string nickname = "Monkey")
        {
            if (IsBusy || PhotonNetwork.IsConnected || PhotonNetwork.InRoom) return;
            returningToMenu = false;
            SetNickname(nickname);
            PhotonNetwork.OfflineMode = true;
            SetState(SessionState.Joining, "Starting solo...");
            if (!PhotonNetwork.CreateRoom("Solo", RoomOptions())) Fail("Could not start solo.");
        }

        private static void SetNickname(string nickname)
        {
            nickname = string.IsNullOrWhiteSpace(nickname) ? "Monkey" : nickname.Trim();
            PhotonNetwork.NickName = nickname.Substring(0, Mathf.Min(20, nickname.Length));
        }

        private static RoomOptions RoomOptions() => new RoomOptions
        {
            MaxPlayers = SessionRules.MaxPlayers,
            IsVisible = false,
            IsOpen = true,
            PlayerTtl = 0, // Disconnect removes the avatar; deliberate rejoin is a new session.
            EmptyRoomTtl = 0,
            CleanupCacheOnLeave = true,
            PublishUserId = false,
            CustomRoomProperties = new Hashtable
            {
                { SessionRules.PhaseKey, SessionRules.LobbyPhase },
                { SessionRules.StartedAtKey, 0d },
                { SessionRules.SeedKey, 0 }
            }
        };

        public override void OnConnectedToMaster()
        {
            if (State == SessionState.Connecting && !returningToMenu) JoinPendingRoom();
        }

        private void JoinPendingRoom()
        {
            SetState(SessionState.Joining, createRoom ? "Creating room..." : "Joining room...");
            bool sent = createRoom ? PhotonNetwork.CreateRoom(roomCode, RoomOptions()) : PhotonNetwork.JoinRoom(roomCode);
            if (!sent) Fail("Room request failed. Try again.");
        }

        public override void OnJoinedRoom()
        {
            if (returningToMenu) { Leave(); return; }
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { SessionRules.ReadyKey, false } });
            SetState(SessionState.Lobby, "Room ready. Share the code with your friends.");
            if (PhotonNetwork.OfflineMode)
            {
                PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { SessionRules.ReadyKey, true } });
                StartMatch();
            }
        }

        public void ToggleReady()
        {
            if (State != SessionState.Lobby || !PhotonNetwork.InRoom || Phase != SessionRules.LobbyPhase) return;
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable
                { { SessionRules.ReadyKey, !IsReady(PhotonNetwork.LocalPlayer) } });
        }

        public void StartMatch()
        {
            if (!CanStart || State != SessionState.Lobby) return;
            PhotonNetwork.CurrentRoom.IsOpen = false;
            var properties = new Hashtable
            {
                { SessionRules.PhaseKey, SessionRules.PlayingPhase },
                { SessionRules.StartedAtKey, PhotonNetwork.Time },
                { SessionRules.SeedKey, UnityEngine.Random.Range(1, int.MaxValue) }
            };
            PhotonNetwork.CurrentRoom.SetCustomProperties(properties,
                new Hashtable { { SessionRules.PhaseKey, SessionRules.LobbyPhase } });
            if (PhotonNetwork.OfflineMode) LoadMatch();
        }

        private void LoadMatch()
        {
            if (State == SessionState.Loading || State == SessionState.Playing) return;
            SetState(SessionState.Loading, "Loading ship...");
            if (SceneManager.GetActiveScene().name == Settings.gameScene)
                SetState(SessionState.Playing, "Solo session.");
            else if (PhotonNetwork.IsMasterClient) PhotonNetwork.LoadLevel(Settings.gameScene);
        }

        public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
        {
            if (Phase == SessionRules.PlayingPhase && !returningToMenu) LoadMatch();
            Changed?.Invoke();
        }
        public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps) => Changed?.Invoke();
        public override void OnPlayerEnteredRoom(Player newPlayer) => Changed?.Invoke();
        public override void OnPlayerLeftRoom(Player otherPlayer) => Changed?.Invoke();
        public override void OnMasterClientSwitched(Player newMasterClient)
        {
            AuthorityChanged?.Invoke(newMasterClient);
            SetStatus($"{newMasterClient.NickName} is now the session leader.");
            if (Phase == SessionRules.PlayingPhase && PhotonNetwork.IsMasterClient &&
                SceneManager.GetActiveScene().name != Settings.gameScene)
                PhotonNetwork.LoadLevel(Settings.gameScene);
        }

        public void Leave()
        {
            returningToMenu = true;
            PauseMenu.ResetPause();
            SetState(SessionState.Leaving, "Leaving session...");
            if (PhotonNetwork.OfflineMode)
            {
                if (PhotonNetwork.InRoom) PhotonNetwork.LeaveRoom();
                PhotonNetwork.OfflineMode = false;
                ReturnToMenu();
            }
            else if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();
            else ReturnToMenu();
        }

        public override void OnLeftRoom()
        {
            if (!returningToMenu) Leave();
        }
        public override void OnDisconnected(DisconnectCause cause)
        {
            bool expected = returningToMenu;
            ReturnToMenu();
            if (!expected) SetStatus($"Disconnected: {cause}. You can create or join a new room.");
        }
        public override void OnCreateRoomFailed(short returnCode, string message) => Fail($"Could not create room ({returnCode}): {message}");
        public override void OnJoinRoomFailed(short returnCode, string message) => Fail($"Could not join ({returnCode}): {message}");

        private void Fail(string message)
        {
            // Return to a clean transport state so solo, retry and cancel all work afterwards.
            Leave();
            Status = message;
            Changed?.Invoke();
        }

        private void ReturnToMenu()
        {
            PauseMenu.ResetPause();
            returningToMenu = true;
            // LoadScene completes on the next frame. Don't expose Menu/allow a new connection
            // while the previous Game scene is still the active scene.
            if (loadingMenu) return;
            if (SceneManager.GetActiveScene().name != Settings.menuScene)
            {
                loadingMenu = true;
                SetState(SessionState.Leaving, Status);
                SceneManager.LoadScene(Settings.menuScene);
                return;
            }
            CompleteReturnToMenu();
        }

        private void CompleteReturnToMenu()
        {
            loadingMenu = false;
            SetState(SessionState.Menu, Status == "Leaving session..." ? MenuStatus : Status);
            returningToMenu = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == Settings.menuScene && returningToMenu)
            {
                CompleteReturnToMenu();
                return;
            }
            if (scene.name == Settings.gameScene && PhotonNetwork.InRoom)
                SetState(SessionState.Playing, "Session running.");
        }

        private void Update()
        {
            if ((State == SessionState.Connecting || State == SessionState.Joining || State == SessionState.Loading) &&
                Time.realtimeSinceStartup - operationStarted > Settings.operationTimeout)
                Fail("The operation timed out. Check your connection and try again.");
        }

        private void SetState(SessionState state, string message)
        { State = state; operationStarted = Time.realtimeSinceStartup; SetStatus(message); }
        private void SetStatus(string message) { Status = message; Changed?.Invoke(); }
    }
}
