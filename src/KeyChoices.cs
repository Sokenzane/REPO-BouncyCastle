using System;
using BepInEx.Configuration;
using UnityEngine.InputSystem;

namespace BouncyCastle
{
    /// <summary>
    /// Keys offered for menu shortcuts. A fixed list shows up in REPOConfig as a picker
    /// (left / right arrows) instead of a free text box, so a typo can't break the shortcut.
    /// </summary>
    internal static class KeyChoices
    {
        public static readonly string[] All =
        {
            "H", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12",
            "Insert", "Delete", "Home", "End", "PageUp", "PageDown", "Pause", "ScrollLock", "Backquote",
            "Numpad0", "Numpad1", "Numpad2", "Numpad3", "Numpad4", "Numpad5", "Numpad6", "Numpad7", "Numpad8", "Numpad9",
            "NumpadPlus", "NumpadMinus", "NumpadMultiply", "NumpadDivide", "NumpadPeriod",
        };

        public static ConfigDescription Describe(string text) =>
            new ConfigDescription(text, new AcceptableValueList<string>(All));

        /// <summary>Parses a key name, falling back when it is empty or unknown.</summary>
        public static Key Parse(string raw, Key fallback)
        {
            if (string.IsNullOrEmpty(raw) || !Enum.TryParse(raw, true, out Key k) || k == Key.None) return fallback;
            return k;
        }
    }
}

