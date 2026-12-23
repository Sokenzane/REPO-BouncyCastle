using System.Collections.Generic;

namespace BouncyCastle
{
    internal static partial class Lang
    {
        static readonly Dictionary<string, string> ConfigNamesFr = new Dictionary<string, string>
        {
            ["1. General"] = "1. Général", ["2. Shop"] = "2. Boutique", ["3. Bounce"] = "3. Rebond",
            ["4. Air"] = "4. Air", ["5. Monsters"] = "5. Monstres", ["6. Developer"] = "6. Développement",
            ["Language"] = "Langue"
        };
        static readonly Dictionary<string, string> ConfigDescFr = new Dictionary<string, string>();
        internal static void Register(string section, string key, string label, string description)
        {
            ConfigNamesFr[key] = label;
            ConfigDescFr[section + "|" + key] = description;
        }

        internal static string Title => T("Bouncy Castle", "Château gonflable");
        internal static string Description => T("Hold E to step inside. Jump to bounce higher!",
            "Maintiens E pour entrer. Saute pour rebondir plus haut !");
        internal static string Status(Condition state) => state switch
        {
            Condition.Sound => T("Intact", "En bon état"),
            Condition.Leaking => T("Leaking", "Fuite"),
            Condition.Filling => T("Inflating", "Gonflage"),
            Condition.Flat => T("Flat", "À plat"),
            _ => T("Burst", "Éclaté")
        };
    }
}
