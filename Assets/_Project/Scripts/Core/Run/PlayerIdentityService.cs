using System;
using UnityEngine;

namespace Colosseum.Core.Run
{
    /// <summary>
    /// Generates and persists a Valorant-style Name#Tag player identity in PlayerPrefs
    /// for zero-friction Play flow and Relational DB Scoreboard attribution (DEC-014).
    /// </summary>
    public static class PlayerIdentityService
    {
        private const string PrefGameName = "Colosseum_GameName";
        private const string PrefTagLine = "Colosseum_TagLine";

        private static readonly string[] DefaultNames =
        {
            "Gladiator", "Spartan", "Valkyrie", "Centurion", "Titan",
            "Reaper", "Warden", "Berserker", "Hunter", "Champion"
        };

        public static string GameName { get; private set; }
        public static string TagLine { get; private set; }
        public static string FullIdentity => $"{GameName}#{TagLine}";

        public static event Action<string> OnIdentityChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            LoadOrCreate();
        }

        public static void LoadOrCreate()
        {
            GameName = PlayerPrefs.GetString(PrefGameName, string.Empty);
            TagLine = PlayerPrefs.GetString(PrefTagLine, string.Empty);

            if (string.IsNullOrWhiteSpace(GameName) || string.IsNullOrWhiteSpace(TagLine))
            {
                RandomizeIdentity();
            }
        }

        public static void RandomizeIdentity()
        {
            string randomName = DefaultNames[UnityEngine.Random.Range(0, DefaultNames.Length)];
            string randomTag = UnityEngine.Random.Range(1000, 10000).ToString();
            SetIdentity(randomName, randomTag);
        }

        public static void SetIdentity(string gameName, string tagLine)
        {
            GameName = string.IsNullOrWhiteSpace(gameName) ? "Gladiator" : gameName.Trim();
            TagLine = string.IsNullOrWhiteSpace(tagLine)
                ? UnityEngine.Random.Range(1000, 10000).ToString()
                : tagLine.Trim().ToUpperInvariant();

            PlayerPrefs.SetString(PrefGameName, GameName);
            PlayerPrefs.SetString(PrefTagLine, TagLine);
            PlayerPrefs.Save();

            OnIdentityChanged?.Invoke(FullIdentity);
        }
    }
}
