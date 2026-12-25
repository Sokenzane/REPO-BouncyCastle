namespace BouncyCastle
{
    /// <summary>
    /// Hook for the optional Sokenzane Dev Hub mod. The hub finds this class by its name
    /// ("&lt;plugin namespace&gt;.DevHubEntry") through reflection, so this mod has no reference to the hub
    /// and works the same without it. Keep the member names: they are the hub's contract.
    /// </summary>
    public static class DevHubEntry
    {
        /// <summary>Name shown in the hub.</summary>
        public static string Title => Lang.Title;

        /// <summary>The menu's own shortcut, shown next to the name.</summary>
        public static string Key => ModConfig.DevMenuKey.Value;

        /// <summary>Mirror of the DevMenuEnabled setting (the hub can turn it on).</summary>
        public static bool Enabled
        {
            get => ModConfig.DevMenuEnabled.Value;
            set => ModConfig.DevMenuEnabled.Value = value;
        }

        /// <summary>Whether the dev menu is on screen.</summary>
        public static bool Open
        {
            get => DevMenu.Instance != null && DevMenu.Instance.IsOpen;
            set { if (DevMenu.Instance != null) DevMenu.Instance.IsOpen = value; }
        }

        // Read by the Dev Menu's F9 window. Optional members: an older Dev Menu ignores them.

        /// <summary>Every test command (see DevCommand).</summary>
        public static System.Collections.Generic.IEnumerable<System.Collections.Generic.Dictionary<string, object>> Commands =>
            DevMenu.Instance ? DevMenu.Instance.Commands() : null;

        /// <summary>Live facts shown under the commands.</summary>
        public static System.Collections.Generic.IEnumerable<string> Info => DevMenu.Instance ? DevMenu.Instance.Info() : null;

        /// <summary>The mod's colour.</summary>
        public static UnityEngine.Color Accent => DevMenu.Accent;
    }
}

