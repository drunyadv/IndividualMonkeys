using Photon.Pun;
using UnityEngine;

namespace OopsAllMonkeys.Multiplayer
{
    public sealed class GameSpawner : MonoBehaviourPunCallbacks
    {
        [SerializeField] private Transform[] spawnPoints;
        private bool spawned;
        private bool started;
        private void Start()
        {
            started = true;
            NetworkSession.EnsureExists();
            if (!PhotonNetwork.InRoom) NetworkSession.Instance.StartSolo();
            TrySpawn();
        }
        public override void OnJoinedRoom() { if (started) TrySpawn(); }
        private void Update() { if (!spawned) TrySpawn(); }
        private void TrySpawn()
        {
            if (spawned || !PhotonNetwork.InRoom || NetworkSession.Instance == null ||
                NetworkSession.Instance.Phase != SessionRules.PlayingPhase) return;
            if (spawnPoints == null || spawnPoints.Length < SessionRules.MaxPlayers)
            { Debug.LogError("GameSpawner needs four spawn points.", this); enabled = false; return; }
            // Rooms close before play starts, so sorted actors provide stable, non-overlapping slots.
            var players = PhotonNetwork.PlayerList;
            System.Array.Sort(players, (a, b) => a.ActorNumber.CompareTo(b.ActorNumber));
            int slot = System.Array.FindIndex(players, p => p.IsLocal);
            Transform point = spawnPoints[Mathf.Clamp(slot, 0, spawnPoints.Length - 1)];
            PhotonNetwork.Instantiate(NetworkSession.Instance.Settings.playerPrefab, point.position, point.rotation);
            spawned = true;
        }
    }
}
