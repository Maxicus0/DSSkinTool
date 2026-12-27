using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SkinTool
{
    /// <summary>
    /// The Enter Dungeon menu loads the character's sheets as it opens. Waiting for the once-a-second scan would
    /// show the game's own picture for a moment, so the menu is checked every frame while it is open.
    /// </summary>
    [HarmonyPatch]
    static class MenuSheets
    {
        static Transform menu;

        [HarmonyPatch(typeof(ModeSelector), "DoOnEnableAfter")]
        [HarmonyPostfix]
        static void Opened(ModeSelector __instance)
        {
            menu = __instance.transform;
            SheetReplacer.ScanNow();
        }

        /// <summary>Called from LateUpdate: after the animators, before the frame is drawn.</summary>
        public static void Frame()
        {
            if (menu == null || !menu.gameObject.activeInHierarchy) return;
            foreach (var image in menu.GetComponentsInChildren<Image>())
                if (image.sprite != null) SheetReplacer.Check(image.sprite.texture);
            foreach (var renderer in menu.GetComponentsInChildren<SpriteRenderer>())
                if (renderer.sprite != null) SheetReplacer.Check(renderer.sprite.texture);
        }
    }
}
