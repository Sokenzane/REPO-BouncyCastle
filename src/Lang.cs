using System;
using BepInEx.Configuration;
using UnityEngine;

namespace BouncyCastle
{
    /// <summary>
    /// Local text language. "Auto" follows the game's own language setting
    /// (French when the game is set to French), the other values force one.
    /// Read live, so a change in the options applies right away.
    /// </summary>
    internal static partial class Lang
    {
        public static ConfigEntry<string> Setting;

        private static float _nextCheck = -1f;
        private static bool _gameFrench;

        public static void Bind(ConfigFile cfg, string section)
        {
            Setting = cfg.Bind(section, "Language", "English",
                new ConfigDescription(
                    "Language of this mod's texts on your screen (local setting). Auto follows the game's language. / " +
                    "Langue des textes du mod sur ton écran (réglage local). Auto suit la langue du jeu.",
                    new AcceptableValueList<string>("Auto", "English", "French")));
        }

        public static bool French
        {
            get
            {
                string v = Setting?.Value ?? "Auto";
                if (v == "French") return true;
                if (v == "English") return false;
                float now = Time.unscaledTime;
                if (now >= _nextCheck || now < _nextCheck - 2f)
                {
                    _nextCheck = now + 1f;
                    _gameFrench = GameIsFrench();
                }
                return _gameFrench;
            }
        }

        /// <summary>Picks the English or French text.</summary>
        public static string T(string en, string fr) => French ? fr : en;

        private static bool GameIsFrench()
        {
            try
            {
                if (LocalizationManager.instance == null) return false;
                string code = SemiFunc.LocaleGetCode();
                return code != null && code.StartsWith("fr", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
    }
}
