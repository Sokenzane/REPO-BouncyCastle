using System;
using System.Collections.Generic;

namespace BouncyCastle
{
    /// <summary>
    /// Describes this mod's test commands to the optional Sokenzane Dev Menu (F9). Only plain .NET types cross
    /// the border, so neither mod references the other. Same file in every mod, only the namespace changes.
    /// </summary>
    internal static class DevCommand
    {
        // The categories of the F9 menu.
        internal const string Players = "players", Moves = "moves", Monsters = "monsters", Items = "items", Money = "money",
            Actions = "actions", Settings = "settings", Draws = "draws", Display = "display";

        /// <summary>One line of the F9 menu.</summary>
        /// <param name="id">Never shown and never changed: pinned commands are saved with it.</param>
        /// <param name="run">Does it and returns the result to show. Null for a value that applies as it changes.</param>
        /// <param name="value">The current value, for a line changed with Left / Right.</param>
        /// <param name="change">One step left (-1) or right (1).</param>
        /// <param name="on">State of a switch.</param>
        /// <param name="blocked">Why it can't work right now, or null.</param>
        internal static Dictionary<string, object> Make(string id, string category, Func<string> label, Func<string> run,
            Func<string> value = null, Action<int> change = null, Func<bool> on = null, Func<string> blocked = null) =>
            new Dictionary<string, object>
            {
                ["id"] = id, ["category"] = category, ["label"] = label, ["run"] = run,
                ["value"] = value, ["change"] = change, ["on"] = on, ["blocked"] = blocked,
            };

        // Set by the Dev Menu, missing without it.
        static object Hub => AppDomain.CurrentDomain.GetData("Sokenzane.DevMenuOpen");

        /// <summary>The Dev Menu is installed: it can switch things on while this mod's own menu is off.</summary>
        internal static bool HubInstalled => Hub != null;

        /// <summary>A test menu is on screen (this mod's or the F9 one): the arrows and Enter belong to it.</summary>
        internal static bool MenuOpen => DevMenu.Instance && DevMenu.Instance.IsOpen || Hub is bool open && open;
    }
}
