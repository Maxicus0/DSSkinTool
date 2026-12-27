using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace SkinTool
{
    [BepInPlugin("local.skintool", "SkinTool", "0.2.0")]
    public class Plugin : BasePlugin
    {
        internal static ManualLogSource Logger;
        internal static string Root;

        public override void Load()
        {
            Logger = Log;
            Root = Path.Combine(Paths.PluginPath, "SkinTool");
            AddComponent<Ticker>();
            Patch("skins", typeof(SkinCells));
            Patch("codex", typeof(Codex));
            Patch("kills", typeof(Kills));
            Patch("pets", typeof(PetCells));
            Patch("names", typeof(EquippedNames));
            Patch("plain names", typeof(PlainNames));
            Patch("menu", typeof(MenuSheets));
        }

        // Each feature is patched on its own: after a game update, one that no longer fits does not stop the rest.
        void Patch(string feature, Type type)
        {
            try
            {
                var harmony = new Harmony("local.skintool." + feature);
                harmony.PatchAll(type);
                foreach (var nested in type.GetNestedTypes(System.Reflection.BindingFlags.NonPublic))
                    if (nested.IsDefined(typeof(HarmonyPatch), false)) harmony.PatchAll(nested);
            }
            catch (Exception e) { Logger.LogError("Could not patch " + feature + ": " + e); }
        }
    }
}
