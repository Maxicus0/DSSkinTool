using System.Collections.Generic;
using HarmonyLib;

namespace SkinTool
{
    /// <summary>
    /// Marks the game's labels for what is equipped. They must show the worn pack's name right away,
    /// not only after its cell has been clicked. Shops and detail popups are left alone.
    /// </summary>
    [HarmonyPatch]
    static class EquippedNames
    {
        static int depth;
        internal static bool Drawing => depth > 0;

        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(NSP.PresetType_SkinSelect), "Init");
            yield return AccessTools.Method(typeof(NSP.PresetType_PetSelect), "Init");
        }

        static void Prefix() => depth++;
        static void Finalizer() => depth--;
    }

    /// <summary>
    /// The preset header and the Enter Dungeon menu name the character: the game asks for skin 0 there, whatever
    /// is worn. A pack based on skin 0 must not rename them.
    /// </summary>
    [HarmonyPatch]
    static class PlainNames
    {
        static int depth;
        internal static bool Drawing => depth > 0;

        static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(NSP.PresetType_PresetSelect), "Init");
            yield return AccessTools.Method(typeof(ModeSelector), "DoAwakeAfter");
            yield return AccessTools.Method(typeof(ModeSelector), "SetCharacterName");
        }

        static void Prefix() => depth++;
        static void Finalizer() => depth--;
    }
}
