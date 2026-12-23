using System;
using System.Linq;

using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace BouncyCastle
{
    /// <summary>
    /// Builds the shop item at startup. The mod ships no Unity asset bundle: it copies a vanilla grenade
    /// (its physics, grabbing, inventory slot, and networking are exactly what a throwable
    /// gadget needs), strips the grenade's own behaviour and looks, puts the castle model and a fitting
    /// collider in, and registers the copy with REPOLib as a new item, "Bouncy Castle".
    /// </summary>
    internal static class CastlePrefab
    {
        internal const string PrefabName = "Item Bouncy Castle";
        internal static Item Item { get; private set; }
        internal static GameObject Prefab { get; private set; }
        static bool tried;

        // The deck starts at -HalfHeight relative to the grab pivot.
        internal static readonly Vector3 BoxSize = new Vector3(.45f, .36f, .46f);
        internal static float HalfHeight => BoxSize.y * .5f;

        static readonly string[] Templates = { "Item Grenade Stun", "Item Grenade Explosive", "Item Grenade Shockwave", "Item Grenade Duct Taped" };

        // The game fills StatsManager.itemDictionary in LoadItemsFromFolder (inside RunStartStats); REPOLib adds
        // registered items in its RunStartStats postfix, right after. So we build from the game's own list here.
        [HarmonyPatch(typeof(StatsManager), "LoadItemsFromFolder")]
        static class StatsManagerLoadItems
        {
            [HarmonyPostfix]
            static void Postfix(StatsManager __instance) => Build(__instance);
        }

        internal static void Build(StatsManager stats)
        {
            if (tried) return;
            if (!ModConfig.Enabled.Value) { tried = true; Plugin.Log.LogInfo("Bouncy Castle is turned off: not added to the shop."); return; }
            try
            {
                var items = stats && stats.itemDictionary != null && stats.itemDictionary.Count > 0
                    ? stats.itemDictionary.Values.ToArray()
                    : Resources.LoadAll<Item>(stats ? stats.folderPath : "ScriptableObjects");
                if (items.Length == 0) { Plugin.Log.LogWarning("The game's item list is empty for now; trying again at the next load."); return; }
                tried = true;
                Item template = null;
                foreach (var name in Templates)
                {
                    template = items.FirstOrDefault(i => i && i.name == name);
                    if (template) break;
                }
                if (!template) template = items.FirstOrDefault(i => i && i.itemType == SemiFunc.itemType.grenade && i.prefab != null && i.prefab.IsValid());
                if (!template)
                {
                    Plugin.Log.LogError($"No grenade found among the game's {items.Length} items to build the castle from: the castle is not in the shop. Items: "
                        + string.Join(", ", items.Where(i => i).Select(i => i.name + " (" + i.itemType + ")")));
                    return;
                }
                GameObject source = null;
                try { source = template.prefab.Prefab; } catch (Exception e) { Plugin.Log.LogWarning("PrefabRef load failed: " + e.Message); }
                if (!source) source = Resources.Load<GameObject>(template.prefab.ResourcePath);
                if (!source) { Plugin.Log.LogError("Could not load " + template.prefab.ResourcePath + ": the castle is not in the shop."); return; }

                var holder = new GameObject("BouncyCastle.Prefabs");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
                holder.hideFlags = HideFlags.HideAndDontSave;

                var go = UnityEngine.Object.Instantiate(source, holder.transform);
                go.name = PrefabName;
                Strip(go);
                FitCollider(go);
                Model.BuildMiniature(go.transform);
                go.AddComponent<CastleItem>();

                var item = ScriptableObject.Instantiate(template);
                item.name = PrefabName;
                item.itemName = Lang.Title;
                item.itemNameLocalized = null;
                item.description = Lang.Description;
                item.disabled = false;
                item.status = Item.Status.Finalized;
                item.itemType = SemiFunc.itemType.grenade;
                item.itemSecretShopType = SemiFunc.itemSecretShopType.none;
                item.maxAmount = ModConfig.MaxOwned.Value;
                item.maxAmountInShop = ModConfig.MaxInShop.Value;
                item.maxPurchase = false;
                item.minPlayerCount = 1;
                item.physicalItem = true;
                var value = ScriptableObject.CreateInstance<Value>();
                value.name = "Value - Bouncy Castle";
                // The shop pays out value * 4 rounded up to the next thousand.
                float raw = ModConfig.PriceK.Value * 1000f / 4f;
                value.valueMin = raw - 40f;
                value.valueMax = raw;
                item.value = value;
                item.prefab = new PrefabRef();

                var attributes = go.GetComponent<ItemAttributes>();
                attributes.item = item;
                var registered = REPOLib.Modules.Items.RegisterItem(attributes);
                if (registered == null) { Plugin.Log.LogError("REPOLib refused the castle item."); return; }
                Item = item;
                Prefab = go;
                Plugin.Log.LogInfo($"Bouncy Castle is in the shop (${ModConfig.PriceK.Value}K, up to {item.maxAmountInShop} per visit).");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Could not build the castle item: " + e);
            }
        }

        /// <summary>Removes the grenade's behaviour, effects and looks; keeps physics, grab, inventory and networking.</summary>
        static void Strip(GameObject go)
        {
            // Behaviour scripts first (some reference the others).
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true).Reverse())
            {
                if (!c) continue;
                string n = c.GetType().Name;
                if (n.StartsWith("ItemGrenade") || n == "ParticleScriptExplosion" || n == "StunExplosion" || n == "HurtCollider" || n == "ItemBattery")
                    UnityEngine.Object.DestroyImmediate(c);
            }
            // Looks: every renderer, light and particle system the grenade had.
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var p in go.GetComponentsInChildren<ParticleSystem>(true)) { var e = p.emission; e.enabled = false; p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }

            // Route destructive hits through HurtCollider's impact path. Forced removals still work.
            var impact = go.GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) impact.destroyDisable = true;
            var toggle = go.GetComponent<ItemToggle>();
            if (toggle) { toggle.disabled = true; toggle.enabled = false; }

            var view = go.GetComponent<PhotonView>();
            if (view && view.ObservedComponents != null) view.ObservedComponents.RemoveAll(c => !c);
        }

        /// <summary>Replaces the grenade's solid colliders with one box the size of the castle.</summary>
        static void FitCollider(GameObject go)
        {
            var solids = go.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToList();
            var first = solids.FirstOrDefault();
            var holder = new GameObject("CastleCollider");
            holder.transform.SetParent(go.transform, false);
            if (first)
            {
                holder.layer = first.gameObject.layer;
                holder.tag = first.gameObject.tag;
            }
            var box = holder.AddComponent<BoxCollider>();
            box.size = BoxSize;
            if (first) box.sharedMaterial = first.sharedMaterial;
            holder.AddComponent<PhysGrabObjectCollider>();
            foreach (var c in solids)
            {
                var grab = c.GetComponent<PhysGrabObjectCollider>();
                if (grab) UnityEngine.Object.DestroyImmediate(grab);
                UnityEngine.Object.DestroyImmediate(c);
            }
        }

    }
}
