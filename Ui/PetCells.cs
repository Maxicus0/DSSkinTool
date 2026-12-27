using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SkinTool
{
    /// <summary>
    /// Adds a cell per custom pet to the preset screen's pet list. To the game the cell is its base pet, as with
    /// skins. The cells are copies of a game cell, kept apart from the game's own list.
    /// </summary>
    [HarmonyPatch]
    public static class PetCells
    {
        // Private fields, read from the dump. A game update can move them.
        const int Id = 32, Picture = 40, UnselectedMark = 48, LockMark = 56;   // PetInfo_PetButton
        const int Buttons = 72;                                               // Preset_PetInfo

        static readonly Dictionary<string, NSP.PetInfo_PetButton> copies = new();   // by pack id
        static readonly Dictionary<IntPtr, SkinPack> cells = new();
        internal static readonly Dictionary<int, SkinPack> ChosenByPet = new();
        internal static IEnumerable<SkinPack> Chosen => ChosenByPet.Values;
        internal static SkinPack Shown;       // the custom pet touched last, for names and texts
        static NSP.Preset_PetInfo list;
        static IntPtr clicked;                // the cell clicked last
        const int Menu = 80, Selected = 80;   // PetInfo_PetButton, Preset_PetInfo
        static int drawing;                   // above 0 while the preset screen draws a pet's icon

        internal static void Dress(Image picture, SkinPack pack, int pet)
        {
            if (picture == null) return;
            bool packed = PackList.Pets.Exists(p => p.BaseSkin == pet);
            picture.overrideSprite = packed && picture.sprite != null ? Portraits.Get(pack, picture.sprite) : null;
        }

        static IntPtr Field(NSP.PetInfo_PetButton button, int offset) => Marshal.ReadIntPtr(button.Pointer + offset);

        static bool Locked(NSP.PetInfo_PetButton button)
        {
            var mark = Field(button, LockMark);
            return mark != IntPtr.Zero && new Component(mark).gameObject.activeSelf;
        }

        // Unlocked custom pets go right after the game's last unlocked one. Locked ones stay at the end.
        static void Place(IntPtr buttons)
        {
            var items = Marshal.ReadIntPtr(buttons + 16) + 32;
            int last = -1;
            for (int i = 0; i < Marshal.ReadInt32(buttons + 24); i++)
            {
                var button = new NSP.PetInfo_PetButton(Marshal.ReadIntPtr(items + i * IntPtr.Size));
                if (button.gameObject.activeSelf && !Locked(button))
                    last = Math.Max(last, button.transform.GetSiblingIndex());
            }
            if (last < 0) return;
            foreach (var pack in PackList.Pets)
                if (!Locked(copies[pack.Id])) copies[pack.Id].transform.SetSiblingIndex(++last);
        }

        [HarmonyPatch(typeof(NSP.Preset_PetInfo), "Init")]
        [HarmonyPostfix]
        static void Add(NSP.Preset_PetInfo __instance)
        {
            list = __instance;
            foreach (var copy in copies.Values)
                if (copy != null) copy.gameObject.SetActive(false);

            var buttons = Marshal.ReadIntPtr(__instance.Pointer + Buttons);    // List<PetInfo_PetButton>
            if (buttons == IntPtr.Zero || Marshal.ReadInt32(buttons + 24) == 0) return;
            var first = Marshal.ReadIntPtr(Marshal.ReadIntPtr(buttons + 16) + 32);
            var template = new NSP.PetInfo_PetButton(first);

            foreach (var pack in PackList.Pets)
            {
                if (!copies.TryGetValue(pack.Id, out var button) || button == null
                    || button.transform.parent != template.transform.parent)
                    copies[pack.Id] = button = UnityEngine.Object.Instantiate(template.gameObject, template.transform.parent)
                        .GetComponent<NSP.PetInfo_PetButton>();
                cells[button.Pointer] = pack;
                button.gameObject.SetActive(true);
                button.transform.SetAsLastSibling();
                button.Init(pack.BaseSkin);
            }
            Place(buttons);
        }

        internal static void Refresh()
        {
            if (list != null && list.gameObject.activeInHierarchy) list.Init();
        }

        [HarmonyPatch(typeof(NSP.PetInfo_PetButton), "SetPetID")]
        [HarmonyPrefix]
        static void Pick(NSP.PetInfo_PetButton __instance, out bool __state)
        {
            __state = false;
            // As with skins: another cell with the same ID must not just close the popup.
            var menu = Marshal.ReadIntPtr(__instance.Pointer + Menu);
            if (menu != IntPtr.Zero && clicked != __instance.Pointer) Marshal.WriteInt32(menu + Selected, -1);
            clicked = __instance.Pointer;
            if (Locked(__instance)) return;
            int pet = Marshal.ReadInt32(__instance.Pointer, Id);
            if (cells.TryGetValue(__instance.Pointer, out var pack)) ChosenByPet[pet] = pack;
            else ChosenByPet.Remove(pet);
            Shown = pack;
            drawing++;
            __state = true;
            PackList.SaveChoices();
            SheetReplacer.ScanSoon();
        }

        // The game only refreshes its own cells, so ours are redrawn here.
        [HarmonyPatch(typeof(NSP.PetInfo_PetButton), "SetPetID")]
        [HarmonyFinalizer]
        static void Picked(bool __state)
        {
            if (__state) drawing--;
            foreach (var copy in copies.Values)
                if (copy != null && copy.gameObject.activeSelf) copy.RefreshUI();
        }

        [HarmonyPatch(typeof(NSP.PetInfo_PetButton), "OnSelect")]
        [HarmonyPrefix]
        static void Hover(NSP.PetInfo_PetButton __instance) => Shown = cells.GetValueOrDefault(__instance.Pointer);

        [HarmonyPatch(typeof(NSP.PetInfo_PetButton), "RefreshUI")]
        [HarmonyPostfix]
        static void Mark(NSP.PetInfo_PetButton __instance)
        {
            int pet = Marshal.ReadInt32(__instance.Pointer, Id);
            var own = cells.GetValueOrDefault(__instance.Pointer);
            var picture = Field(__instance, Picture);
            if (picture != IntPtr.Zero) Dress(new Image(picture), own, pet);
            var pointer = Field(__instance, UnselectedMark);
            if (pointer == IntPtr.Zero) return;
            var mark = new Component(pointer);
            // A base pet and its packs share a number: only the one really picked may look selected.
            if (!mark.gameObject.activeSelf && own != ChosenByPet.GetValueOrDefault(pet)) mark.gameObject.SetActive(true);
        }

        [HarmonyPatch(typeof(NSP.Preset_PetInfo), "ShowDetailInfo", new[] { typeof(int) })]
        [HarmonyPrefix]
        static void DetailStart() => drawing++;

        [HarmonyPatch(typeof(NSP.Preset_PetInfo), "ShowDetailInfo", new[] { typeof(int) })]
        [HarmonyFinalizer]
        static void DetailEnd()
        {
            if (drawing > 0) drawing--;
        }

        [HarmonyPatch(typeof(PetSelector), "GetPetIcon")]
        [HarmonyPostfix]
        static void Icon(int __0, ref Sprite __result)
        {
            if (drawing == 0 || __result == null || !PackList.Pets.Exists(p => p.BaseSkin == __0)) return;
            var pack = Shown != null && Shown.BaseSkin == __0 ? Shown : null;
            __result = Portraits.Get(pack, __result) ?? __result;
        }

        [HarmonyPatch(typeof(PetSelector), "GetPetName")]
        [HarmonyPostfix]
        static void Name(int __0, ref string __result)
        {
            var pack = EquippedNames.Drawing ? ChosenByPet.GetValueOrDefault(__0)
                : Shown != null && Shown.BaseSkin == __0 ? Shown : null;
            if (pack != null) __result = pack.Name;
        }

        [HarmonyPatch(typeof(PetSelector), "GetPetInfo")]
        [HarmonyPostfix]
        static void Info(int __0, ref string __result)
        {
            if (Shown != null && Shown.BaseSkin == __0 && Shown.Description.Length > 0) __result = Shown.Description;
        }
    }
}
