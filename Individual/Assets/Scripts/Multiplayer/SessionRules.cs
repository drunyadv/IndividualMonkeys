using System;
using System.Collections.Generic;

namespace OopsAllMonkeys.Multiplayer
{
    // Keep protocol keys in one place; change ProtocolVersion for incompatible builds.
    public static class SessionRules
    {
        public const string ProtocolVersion = "monkeys-1";
        public const int MaxPlayers = 4;
        public const string PhaseKey = "phase";
        public const string ReadyKey = "ready";
        public const string StartedAtKey = "startedAt";
        public const string SeedKey = "seed";
        public const byte LobbyPhase = 0;
        public const byte PlayingPhase = 1;
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public static string NormalizeRoomCode(string code) => (code ?? "").Trim().ToUpperInvariant();

        public static bool IsValidRoomCode(string code)
        {
            code = NormalizeRoomCode(code);
            if (code.Length != 6) return false;
            foreach (char character in code)
                if (CodeAlphabet.IndexOf(character) < 0) return false;
            return true;
        }

        public static string CreateRoomCode()
        {
            var random = new Random(Guid.NewGuid().GetHashCode());
            var characters = new char[6];
            for (int i = 0; i < characters.Length; i++)
                characters[i] = CodeAlphabet[random.Next(CodeAlphabet.Length)];
            return new string(characters);
        }

        public static bool CanStart(bool isLeader, byte phase, IEnumerable<bool> readiness)
        {
            if (!isLeader || phase != LobbyPhase) return false;
            int count = 0;
            foreach (bool ready in readiness)
            {
                if (!ready) return false;
                count++;
            }
            return count >= 1 && count <= MaxPlayers;
        }
    }
}
