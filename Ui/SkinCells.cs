using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SkinTool
{
    /// <summary>
    /// Adds a selectable cell per pack to the preset screen's skin list. To the game, the cell is its base skin,
    /// so no save data or unlock ID is invented. Which pack is on is kept here.
    /// </summary>
    [HarmonyPatch]
    public static class SkinCells
    {
        // Private fields of SkinInfo_SkinButton, read from the dump. A game update can move them.
        const int Id = 0x20, Owner = 0x24, Picture = 0x28, UnselectedMark = 0x30, LockMark = 0x38, Menu = 0x50;

        static readonly Dictionary<IntPtr, SkinPack> cells = new();   // buttons that are ours right now
        static readonly Dictionary<int, SkinPack> chosen = new();     // by character
        static NSP.Preset_SkinInfo list;   // the last filled skin list, to refill after a reload
        static CharacterName listCharacter;
        static IntPtr clicked;   // the cell clicked last
        const int Buttons = 72, Selected = 80;   // Preset_SkinInfo
        static SkinPack shown;   // the pack whose cell was touched last, for the detail popup's texts

        internal static IEnumerable<SkinPack> Chosen => chosen.Values;
        internal static SkinPack Worn(int character) => chosen.GetValueOrDefault(character);
        internal static SkinPack Shown { get => shown; set => shown = value; }

        // A game picture of a skin: a pack's own version on its cells, the untouched one on the game's cells,
        // even while a pack has replaced the texture behind it.
        internal static void Dress(Image picture, SkinPack pack, int character, int skin)
        {
            if (picture == null) return;
            bool packed = PackList.All.Exists(p => (int)p.Character == character && p.BaseSkin == skin);
            picture.overrideSprite = packed && picture.sprite != null ? Portraits.Get(pack, picture.sprite) : null;
        }

        static T Part<T>(NSP.SkinInfo_SkinButton button, int offset, Func<IntPtr, T> wrap) where T : class
        {
            var pointer = Marshal.ReadIntPtr(button.Pointer + offset);
            return pointer == IntPtr.Zero ? null : wrap(pointer);
        }

        // The game has just hidden its buttons and filled one per skin: ours go after them.
        [HarmonyPatch(typeof(NSP.Preset_SkinInfo), "Init")]
        [HarmonyPostfix]
        static void Add(NSP.Preset_SkinInfo __instance, CharacterName __0)
        {
            list = __instance;
            listCharacter = __0;
            foreach (var pack in PackList.All)
            {
                if (pack.Character != __0) continue;
                var button = __instance.TryMakeSkinButton();
                if (button == null) continue;
                button.Init(__0, pack.BaseSkin);
                cells[button.Pointer] = pack;
                button.gameObject.SetActive(true);
                button.transform.SetAsLastSibling();
                Dress(Part(button, Picture, p => new Image(p)), pack, (int)__0, pack.BaseSkin);
            }
            __instance.RefreshActiveButtons();
            Place(__instance);
        }

        // Pack cells go at the very end, after the locked ones.
        static void Place(NSP.Preset_SkinInfo menu)
        {
            var buttons = Marshal.ReadIntPtr(menu.Pointer + Buttons);   // List<SkinInfo_SkinButton>
            if (buttons == IntPtr.Zero) return;
            var items = Marshal.ReadIntPtr(buttons + 16) + 32;
            var active = new List<NSP.SkinInfo_SkinButton>();
            for (int i = 0; i < Marshal.ReadInt32(buttons + 24); i++)
            {
                var button = new NSP.SkinInfo_SkinButton(Marshal.ReadIntPtr(items + i * IntPtr.Size));
                if (button.gameObject.activeSelf) active.Add(button);
            }
            // Buttons are reused, so the whole order is set again: the game's cells, then ours.
            foreach (var button in active)
                if (!cells.ContainsKey(button.Pointer)) button.transform.SetAsLastSibling();
            foreach (var button in active)
                if (cells.ContainsKey(button.Pointer)) button.transform.SetAsLastSibling();
        }

        // Buttons are reused, so a refilled one stops being ours.
        [HarmonyPatch(typeof(NSP.SkinInfo_SkinButton), "Init")]
        [HarmonyPrefix]
        static void Reused(NSP.SkinInfo_SkinButton __instance)
        {
            if (!cells.Remove(__instance.Pointer)) return;
            var picture = Part(__instance, Picture, p => new Image(p));
            if (picture != null) picture.overrideSprite = null;
        }

        [HarmonyPatch(typeof(NSP.SkinInfo_SkinButton), "SetSkinID")]
        [HarmonyPrefix]
        static void Pick(NSP.SkinInfo_SkinButton __instance)
        {
            // A base skin and its packs share an ID, and the game takes a second click on the open ID as
            // "close". From another cell it must count as a new choice.
            var menu = Marshal.ReadIntPtr(__instance.Pointer + Menu);
            if (menu != IntPtr.Zero && clicked != __instance.Pointer) Marshal.WriteInt32(menu + Selected, -1);
            clicked = __instance.Pointer;
            var locked = Part(__instance, LockMark, p => new Component(p));
            if (locked != null && locked.gameObject.activeSelf) return;
            int character = Marshal.ReadInt32(__instance.Pointer, Owner);
            if (cells.TryGetValue(__instance.Pointer, out var pack)) chosen[character] = pack;
            else chosen.Remove(character);
            shown = pack;
            PackList.SaveChoices();
            SheetReplacer.ScanSoon();
        }

        [HarmonyPatch(typeof(NSP.SkinInfo_SkinButton), "OnSelect")]
        [HarmonyPrefix]
        static void Hover(NSP.SkinInfo_SkinButton __instance) => shown = cells.GetValueOrDefault(__instance.Pointer);

        // An open skin list is filled again, so new and removed skins show without reopening it.
        internal static void Refresh()
        {
            if (list != null && list.gameObject.activeInHierarchy) list.Init(listCharacter);
        }

        internal static void Restore()
        {
            chosen.Clear();
            PetCells.ChosenByPet.Clear();
            PackList.LoadChoices(chosen, PetCells.ChosenByPet);
            SheetReplacer.ScanSoon();
        }

        static bool Shows(CharacterName character, int skin) =>
            shown != null && shown.Character == character && shown.BaseSkin == skin;

        [HarmonyPatch(typeof(PlayerSelector), nameof(PlayerSelector.GetCharacterSkinName))]
        [HarmonyPostfix]
        static void Name(CharacterName __0, int __1, ref string __result)
        {
            if (PlainNames.Drawing) return;
            var pack = Shows(__0, __1) ? shown : null;
            if (EquippedNames.Drawing)
            {
                pack = Worn((int)__0);
                if (pack != null && pack.BaseSkin != __1) pack = null;
            }
            if (pack != null) __result = pack.Name;
        }

        [HarmonyPatch(typeof(PlayerSelector), nameof(PlayerSelector.GetCharacterSkinInfo))]
        [HarmonyPostfix]
        static void Info(CharacterName __0, int __1, ref string __result)
        {
            if (Shows(__0, __1)) __result = shown.Description;
        }

        // The cell touched last only matters on the screen it is on. Kept longer, its pack's name and text
        // would be given for the base skin or pet after leaving that screen.
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.LoadingSceneStart))]
        static class LeavingScene
        {
            static void Prefix()
            {
                shown = null;
                PetCells.Shown = null;
            }
        }

        // The game may return early when the ID has not changed, so redraw the marks here.
        [HarmonyPatch(typeof(NSP.SkinInfo_SkinButton), "SetSkinID")]
        [HarmonyPostfix]
        static void Picked(NSP.SkinInfo_SkinButton __instance)
        {
            var menu = Part(__instance, Menu, p => new NSP.Preset_SkinInfo(p));
            if (menu != null) menu.RefreshActiveButtons();
        }

        // A base skin and its packs share an ID: only the one really picked may look selected.
        [HarmonyPatch(typeof(NSP.SkinInfo_SkinButton), "RefreshUI")]
        [HarmonyPostfix]
        static void Mark(NSP.SkinInfo_SkinButton __instance)
        {
            Dress(Part(__instance, Picture, p => new Image(p)), cells.GetValueOrDefault(__instance.Pointer),
                Marshal.ReadInt32(__instance.Pointer, Owner), Marshal.ReadInt32(__instance.Pointer, Id));
            var mark = Part(__instance, UnselectedMark, p => new Component(p));
            if (mark == null || mark.gameObject.activeSelf) return;   // the game already shows it unselected
            var active = chosen.GetValueOrDefault(Marshal.ReadInt32(__instance.Pointer, Owner));
            if (active != null && active.BaseSkin != Marshal.ReadInt32(__instance.Pointer, Id)) active = null;
            if (cells.GetValueOrDefault(__instance.Pointer) != active) mark.gameObject.SetActive(true);
        }
    }
}
