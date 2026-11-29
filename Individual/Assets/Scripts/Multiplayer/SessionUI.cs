using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OopsAllMonkeys.Multiplayer
{
    public sealed class SessionUI : MonoBehaviour
    {
        private string nickname;
        private string roomCode = "";
        private GUIStyle titleStyle;
        private GUIStyle wrappedStyle;
        private GUIStyle statusHeadingStyle;
        private GUIStyle statusLabelStyle;
        private GUIStyle statusValueStyle;
        private void Start()
        {
            NetworkSession.EnsureExists();
            nickname = PlayerPrefs.GetString("Monkey.Nickname", "Monkey");
        }

        private void OnGUI()
        {
            var session = NetworkSession.Instance;
            if (session == null) return;
            Matrix4x4 previousMatrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 640f);
            scale = Mathf.Max(0.1f, scale);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float screenWidth = Screen.width / scale;
            float screenHeight = Screen.height / scale;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
                wrappedStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
                statusHeadingStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
                statusHeadingStyle.normal.textColor = new Color(0.8f, 0.85f, 0.92f);
                statusLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12 };
                statusLabelStyle.normal.textColor = new Color(0.56f, 0.62f, 0.72f);
                statusValueStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            }
            if (SceneManager.GetActiveScene().name == session.Settings.gameScene)
            {
                if (!PauseMenu.isPaused && Input.GetKey(KeyCode.Tab)) DrawSessionStatus(screenWidth);
                if (PauseMenu.isPaused)
                {
                    if (GUI.Button(new Rect(16, screenHeight - 64, 210, 44), "Leave session")) session.Leave();
                }
                GUI.matrix = previousMatrix;
                return;
            }
            float width = Mathf.Min(520, screenWidth - 32);
            GUILayout.BeginArea(new Rect((screenWidth - width) / 2, (screenHeight - 570) / 2, width, 570), GUI.skin.box);
            GUILayout.Space(14);
            GUILayout.Label("Oops! All Monkeys", titleStyle);
            GUILayout.Space(16);
            GUILayout.Label(session.Status, wrappedStyle, GUILayout.MinHeight(44));
            GUILayout.Space(12);
            if (PhotonNetwork.InRoom)
            {
                GUILayout.Label($"ROOM CODE: {PhotonNetwork.CurrentRoom.Name}", titleStyle);
                if (GUILayout.Button("Copy invite code", GUILayout.Height(30))) GUIUtility.systemCopyBuffer = PhotonNetwork.CurrentRoom.Name;
                GUILayout.Label($"Region: {PhotonNetwork.CloudRegion}  |  Crew: {PhotonNetwork.CurrentRoom.PlayerCount}/4");
                foreach (var player in PhotonNetwork.PlayerList)
                    GUILayout.Label($"{(player.IsMasterClient ? "[LEADER] " : "")}{player.NickName}{(player.IsLocal ? " (you)" : "")}  -  {(NetworkSession.IsReady(player) ? "READY" : "waiting")}");
                GUI.enabled = session.State == SessionState.Lobby;
                if (GUILayout.Button(NetworkSession.IsReady(PhotonNetwork.LocalPlayer) ? "Not ready" : "Ready", GUILayout.Height(38))) session.ToggleReady();
                if (PhotonNetwork.IsMasterClient)
                {
                    GUI.enabled = session.CanStart && session.State == SessionState.Lobby;
                    if (GUILayout.Button("Launch ship", GUILayout.Height(38))) session.StartMatch();
                }
                GUI.enabled = true;
                if (GUILayout.Button("Leave room", GUILayout.Height(32))) session.Leave();
            }
            else
            {
                GUI.enabled = !session.IsBusy;
                GUILayout.Label("Your name");
                nickname = GUILayout.TextField(nickname ?? "Monkey", 20, GUILayout.Height(30));
                if (GUILayout.Button("Play solo", GUILayout.Height(42))) { SaveNickname(); session.StartSolo(nickname); }
                if (GUILayout.Button("Create room", GUILayout.Height(42))) { SaveNickname(); session.Host(nickname); }
                GUILayout.Space(12);
                GUILayout.Label("Friend's room code");
                roomCode = GUILayout.TextField(roomCode, 6, GUILayout.Height(30)).ToUpperInvariant();
                if (GUILayout.Button("Join room", GUILayout.Height(42))) { SaveNickname(); session.Join(nickname, roomCode); }
                GUI.enabled = true;
                if (session.IsBusy && GUILayout.Button("Cancel", GUILayout.Height(32))) session.Leave();
            }
            GUILayout.EndArea();
            GUI.matrix = previousMatrix;
        }

        private void DrawSessionStatus(float screenWidth)
        {
            bool offline = PhotonNetwork.OfflineMode;
            int playerCount = PhotonNetwork.CurrentRoom?.PlayerCount ?? 0;
            int ping = PhotonNetwork.GetPing();
            var panel = new Rect((screenWidth - 320f) / 2f, 28f, 320f, 128f);

            GUI.DrawTexture(new Rect(panel.x, panel.y + 4f, panel.width, panel.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.2f), 0f, 10f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.06f, 0.08f, 0.12f, 0.96f), 0f, 10f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.36f, 0.43f, 0.56f, 0.5f), 1f, 10f);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 14f, 280f, 20f), offline ? "SOLO" : "CREW STATUS", statusHeadingStyle);
            GUI.DrawTexture(new Rect(panel.x + 20f, panel.y + 43f, 280f, 1f), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, new Color(0.25f, 0.3f, 0.4f, 0.5f), 0f, 0f);
            GUI.DrawTexture(new Rect(panel.x + 160f, panel.y + 56f, 1f, 48f), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, new Color(0.25f, 0.3f, 0.4f, 0.5f), 0f, 0f);

            GUI.Label(new Rect(panel.x + 20f, panel.y + 52f, 120f, 18f), "PLAYERS", statusLabelStyle);
            statusValueStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(panel.x + 20f, panel.y + 72f, 120f, 34f), $"{playerCount} / {SessionRules.MaxPlayers}", statusValueStyle);
            GUI.Label(new Rect(panel.x + 184f, panel.y + 52f, 116f, 18f), "PING", statusLabelStyle);
            statusValueStyle.normal.textColor = offline ? new Color(0.56f, 0.62f, 0.72f)
                : ping < 100 ? new Color(0.4f, 0.85f, 0.65f)
                : ping < 180 ? new Color(1f, 0.76f, 0.35f) : new Color(1f, 0.4f, 0.4f);
            GUI.Label(new Rect(panel.x + 184f, panel.y + 72f, 116f, 34f), offline ? "—" : $"{ping} ms", statusValueStyle);
        }

        private void SaveNickname()
        {
            PlayerPrefs.SetString("Monkey.Nickname", nickname ?? "Monkey");
            PlayerPrefs.Save();
        }
    }
}
