using UnityEngine;

namespace OopsAllMonkeys.Multiplayer
{
    [CreateAssetMenu(menuName = "Oops! All Monkeys/Multiplayer Settings")]
    public sealed class MultiplayerSettings : ScriptableObject
    {
        [Tooltip("All friends must use the same region. Empty chooses the best region independently.")]
        public string region = "eu";
        public string menuScene = "MainMenu";
        public string gameScene = "Game";
        public string playerPrefab = "NetworkPlayer";
        [Range(10, 30)] public int serializationRate = 20;
        [Range(20, 60)] public int sendRate = 30;
        [Min(5)] public float operationTimeout = 25f;
    }
}
