using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BouncyCastle
{
    [BepInPlugin(Guid, "BouncyCastle", Version)]
    [BepInDependency("REPOLib", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "Sokenzane.BouncyCastle", Version = "1.1.0";
        internal static ManualLogSource Log;

        void Awake()
        {
            Log = Logger;
            Lang.Bind(Config, "1. General");
            ModConfig.Bind(Config);
            Lang.LocalizeConfig(Config);
            var go = new GameObject("BouncyCastle.Runtime") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Manager>();
            go.AddComponent<DevMenu>();
            new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);
            Log.LogInfo("Bouncy Castle " + Version + " loaded.");
        }
    }

    internal static class ModConfig
    {
        internal static ConfigEntry<bool> Enabled, Shaking, DevMenuEnabled;
        internal static ConfigEntry<int> PriceK, MaxInShop, MaxOwned, Patches;
        internal static ConfigEntry<float> Strength, MaxHeight, Drain, Refill, Radius, Interval, MaxTilt, PunctureGraceSeconds, Threshold, Volume;
        internal static ConfigEntry<string> DevMenuKey;

        internal static void Bind(ConfigFile file)
        {
            const string General = "1. General", Shop = "2. Shop", Bounce = "3. Bounce",
                Air = "4. Air", Monsters = "5. Monsters", Dev = "6. Developer";
            ConfigEntry<T> Option<T>(string section, string key, T value, string en, string label, string fr,
                AcceptableValueBase range = null)
            {
                Lang.Register(section, key, label, fr);
                return file.Bind(section, key, value, new ConfigDescription(en, range));
            }
            Enabled = Option(General, "Enabled", true, "Allow castle use. Restart to change shop registration.",
                "Activé", "Autorise les châteaux. Redémarre le jeu pour modifier l’offre en boutique.");
            Volume = Option(General, "Volume", .65f, "Local sound volume. Zero mutes all castle sounds.",
                "Volume", "Volume des sons du château sur ton écran. Mets 0 pour les couper.", new AcceptableValueRange<float>(0, 1));
            PriceK = Option(Shop, "PriceK", 8, "Price in thousands of dollars.", "Prix en milliers", "Prix en milliers de dollars.", new AcceptableValueRange<int>(1, 50));
            MaxInShop = Option(Shop, "MaxInShop", 1, "Castles for sale per visit.", "Stock", "Nombre maximal par visite.", new AcceptableValueRange<int>(1, 8));
            MaxOwned = Option(Shop, "MaxOwned", 1, "Team ownership limit.", "Limite par équipe", "Nombre maximal pour toute l’équipe.", new AcceptableValueRange<int>(1, 16));
            Strength = Option(Bounce, "Strength", 1f, "Bounce strength.", "Puissance", "Puissance du rebond.", new AcceptableValueRange<float>(.25f, 2));
            MaxHeight = Option(Bounce, "MaxHeight", 5f, "Maximum bounce height in metres.", "Hauteur maximale", "Hauteur maximale en mètres.", new AcceptableValueRange<float>(1, 5));
            Shaking = Option(Bounce, "Shaking", true, "Feel the miniature move.", "Secousses", "Ressentir les mouvements de la miniature.");
            MaxTilt = Option(Bounce, "MaxTilt", 180f, "How far the inside tips when the castle is carried, in degrees. 180 allows a full flip, 25 only slopes, 0 keeps the floor level.",
                "Bascule maximale", "Jusqu’où l’intérieur penche quand on porte le château, en degrés. 180 permet de le retourner, 25 le fait seulement pencher, 0 garde le sol droit.", new AcceptableValueRange<float>(0, 180));
            Drain = Option(Air, "DrainSeconds", 120f, "Seconds to empty while occupied.", "Autonomie", "Durée avant dégonflage complet en secondes.", new AcceptableValueRange<float>(10, 600));
            Refill = Option(Air, "RefillSeconds", 60f, "Seconds to refill when vacant.", "Gonflage", "Durée de gonflage à vide en secondes.", new AcceptableValueRange<float>(5, 600));
            Patches = Option(Air, "Patches", 2, "Repairs per castle per level.", "Rustines", "Réparations par château et par niveau.", new AcceptableValueRange<int>(0, 2));
            PunctureGraceSeconds = Option(Air, "PunctureGraceSeconds", 8f, "Seconds of protection after a puncture. Set to 0 to disable.",
                "Protection après une crevaison", "Durée de protection en secondes après une crevaison. Mets 0 pour la désactiver.", new AcceptableValueRange<float>(0, 12));
            Threshold = Option(Air, "ImpactSpeed", 15f, "Puncture speed in m/s.", "Vitesse de choc", "Vitesse du choc qui perce le château en m/s.", new AcceptableValueRange<float>(5, 60));
            Radius = Option(Monsters, "Radius", 12f, "Hearing range in metres.", "Portée", "Distance en mètres à laquelle les monstres entendent le château.", new AcceptableValueRange<float>(0, 60));
            Interval = Option(Monsters, "Interval", 10f, "Seconds between calls.", "Intervalle", "Secondes entre deux appels.", new AcceptableValueRange<float>(2, 60));
            DevMenuEnabled = Option(Dev, "DevMenuEnabled", false, "Enable the host test menu.", "Menu de test", "Active le menu de test de l’hôte.");
            Lang.Register(Dev, "DevMenuKey", "Raccourci", "Touche du menu de test. Aussi accessible via le menu F9.");
            DevMenuKey = file.Bind(Dev, "DevMenuKey", "Delete", KeyChoices.Describe("Test menu shortcut. Also available in the F9 hub."));
        }
    }
}
