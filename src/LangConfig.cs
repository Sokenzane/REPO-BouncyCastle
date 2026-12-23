using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace BouncyCastle
{
    /// <summary>
    /// Shows this mod's config options in French when the Language setting is French:
    /// section and option names in the REPOConfig menu, and descriptions in the .cfg file (r2modman's config editor).
    /// Values and the file's keys never change, so saved settings keep working in both languages.
    /// </summary>
    internal static partial class Lang
    {
        static ConfigFile _cfg;
        static readonly Dictionary<ConfigEntryBase, ConfigDescription> _english = new Dictionary<ConfigEntryBase, ConfigDescription>();
        static int _applied = -1;          // -1 never, 0 English, 1 French
        static bool _patched;
        static int _patchTries;
        static bool _ourPage;              // the REPOConfig page being built belongs to this mod
        static readonly FieldInfo DescField = typeof(ConfigEntryBase).GetField("<Description>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>Call once, after every option is bound.</summary>
        public static void LocalizeConfig(ConfigFile cfg)
        {
            _cfg = cfg;
            foreach (var kv in cfg)
                if (kv.Value != Setting) _english[kv.Value] = kv.Value.Description;
            Setting.SettingChanged += (s, a) => ApplyConfigLanguage();
            SceneManager.sceneLoaded += (s, m) => { TryPatchMenu(); ApplyConfigLanguage(); };
        }

        static void ApplyConfigLanguage()
        {
            if (_cfg == null || DescField == null) return;
            bool fr = French;
            if (_applied == (fr ? 1 : 0)) return;
            _applied = fr ? 1 : 0;
            try
            {
                foreach (var kv in _english)
                {
                    var en = kv.Value;
                    string text = en.Description;
                    if (fr && ConfigDescFr.TryGetValue(kv.Key.Definition.Section + "|" + kv.Key.Definition.Key, out var t)) text = t;
                    DescField.SetValue(kv.Key, new ConfigDescription(text, en.AcceptableValues, en.Tags));
                }
                _cfg.Save();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not translate the config descriptions: " + e.Message); }
        }

        static void TryPatchMenu()
        {
            if (_patched || _patchTries++ > 5) return;
            var menu = Type.GetType("REPOConfig.ConfigMenu, REPOConfig");
            if (menu == null) return;     // REPOConfig not installed (or not loaded yet)
            _patched = true;
            try
            {
                var h = new Harmony(typeof(Lang).Namespace + ".Lang");
                var fix = AccessTools.Method(menu, "FixNaming", new[] { typeof(string) });
                var build = AccessTools.Method(menu, "CreateModEntries");
                if (fix == null || build == null) { Plugin.Log.LogInfo("REPOConfig layout not recognised; option names stay in English."); return; }
                h.Patch(build, prefix: new HarmonyMethod(typeof(Lang), nameof(BuildPrefix)));
                h.Patch(fix, postfix: new HarmonyMethod(typeof(Lang), nameof(FixNamingPostfix)));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not hook REPOConfig for French option names: " + e.Message); }
        }

        static void BuildPrefix(IEnumerable<ConfigEntryBase> configEntryBases)
        {
            try { _ourPage = configEntryBases != null && configEntryBases.Any(e => e != null && e.ConfigFile == _cfg); }
            catch { _ourPage = false; }
            if (_ourPage) ApplyConfigLanguage();
        }

        static void FixNamingPostfix(string input, ref string __result)
        {
            if (!_ourPage || input == null || !French) return;
            if (ConfigNamesFr.TryGetValue(input, out var fr)) __result = fr;
        }
    }
}
