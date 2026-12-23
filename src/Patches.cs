using HarmonyLib;
using System.Collections.Generic;

namespace BouncyCastle
{
    [HarmonyPatch]
    internal static class Patches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(ItemEquippable), nameof(ItemEquippable.RPC_RequestEquip))]
        static bool Equip(ItemEquippable __instance) =>
            !__instance.TryGetComponent<CastleItem>(out var c) || !c.Occupied;

        // Replace only the local held-item read. Leave timers, auto-off and network toggles alone.
        [HarmonyTranspiler, HarmonyPatch(typeof(ItemToggle), nameof(ItemToggle.Update))]
        static IEnumerable<CodeInstruction> ToggleInput(IEnumerable<CodeInstruction> instructions)
        {
            var down = AccessTools.Method(typeof(SemiFunc),nameof(SemiFunc.InputDown));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(down)) instruction.operand = AccessTools.Method(typeof(Patches),nameof(ItemDown));
                yield return instruction;
            }
        }

        static bool ItemDown(InputKey key) => SemiFunc.InputDown(key) &&
            (key != InputKey.Interact || !Manager.ConsumesInteract());

        [HarmonyPostfix, HarmonyPatch(typeof(HurtCollider), nameof(HurtCollider.OnDisable))]
        static void SourceEnded(HurtCollider __instance)
        {
            foreach (var c in CastleItem.All) c.Pressure.EndSource(__instance.GetInstanceID());
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HurtCollider), nameof(HurtCollider.PhysObjectHurt))]
        static void Damage(HurtCollider __instance, PhysGrabObject physGrabObject, bool __result)
        {
            if (__result && physGrabObject && physGrabObject.TryGetComponent<CastleItem>(out var c)) c.Hit(source:__instance.GetInstanceID());
        }

        // Vanilla can rescue a falling object before its own Update observes y < -50.
        [HarmonyPrefix, HarmonyPatch(typeof(PhysGrabObject), nameof(PhysGrabObject.Teleport))]
        static void Rescue(PhysGrabObject __instance)
        {
            if (__instance.transform.position.y < -45 && Manager.Host &&
                __instance.TryGetComponent<CastleItem>(out var c)) Manager.Evacuate(c);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(PhysGrabObject), nameof(PhysGrabObject.DestroyPhysGrabObject))]
        static void Removing(PhysGrabObject __instance)
        {
            if (Manager.Host && __instance.TryGetComponent<CastleItem>(out var c)) Manager.Evacuate(c);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(PlayerDeathHead), nameof(PlayerDeathHead.Trigger))]
        static void Head(PlayerDeathHead __instance) => Manager.MoveHead(__instance);

        [HarmonyPrefix, HarmonyPatch(typeof(RunManager), nameof(RunManager.ChangeLevel))]
        static void End()
        {
            Manager.Ending = true;
            Manager.EvacuateAll();
        }

        [HarmonyPrefix, HarmonyPatch(typeof(TruckScreenText), nameof(TruckScreenText.GotoNextLevel))]
        static void Depart() => End();

        [HarmonyPrefix, HarmonyPatch(typeof(PlayerController), nameof(PlayerController.FixedUpdate))]
        static void Jump(PlayerController __instance)
        {
            if (Manager.Inside && __instance == PlayerController.instance) Manager.Standing(__instance);
        }
    }
}
