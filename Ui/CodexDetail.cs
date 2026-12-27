using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SkinTool
{
    public static partial class Codex
    {
        // The detail popup takes its name and text from the same methods as the preset screen.
        [HarmonyPatch(typeof(NSP.Codex_CharacterInfo_Button), "ShowDetailInfo")]
        [HarmonyPrefix]
        static void Open(NSP.Codex_CharacterInfo_Button __instance)
        {
            var pack = cells.GetValueOrDefault(__instance.Pointer);
            SkinCells.Shown = pack != null && !pack.Pet ? pack : null;
            PetCells.Shown = pack != null && pack.Pet ? pack : null;
        }

        static SkinPack DetailPack(NSP.Codex_Character_Detail detail)
        {
            if (Marshal.ReadInt32(detail.Pointer, DetailType) == PetEntry)
            {
                var pet = PetCells.Shown;
                return pet != null && pet.BaseSkin == Marshal.ReadInt32(detail.Pointer, DetailId) ? pet : null;
            }
            var pack = SkinCells.Shown;
            return pack != null && Marshal.ReadInt32(detail.Pointer, DetailType) == SkinEntry
                && (int)pack.Character == Marshal.ReadInt32(detail.Pointer, DetailOwner)
                && pack.BaseSkin == Marshal.ReadInt32(detail.Pointer, DetailId) ? pack : null;
        }

        [HarmonyPatch(typeof(NSP.Codex_Character_Detail), "UpdateCharacterImage")]
        [HarmonyPostfix]
        static void Detail(NSP.Codex_Character_Detail __instance)
        {
            var pointer = Marshal.ReadIntPtr(__instance.Pointer + DetailPicture);
            if (pointer == IntPtr.Zero) return;
            Picture(new Image(pointer), Marshal.ReadInt32(__instance.Pointer, DetailType), DetailPack(__instance),
                Marshal.ReadInt32(__instance.Pointer, DetailOwner), Marshal.ReadInt32(__instance.Pointer, DetailId));
            FrameIllustration(__instance);
        }

        // The game frames its art with the skin's crop rectangle. A pack's picture gets its own,
        // so the popup shows head to thighs; the full-screen viewer still shows all of it.
        static void FrameIllustration(NSP.Codex_Character_Detail detail)
        {
            var pack = DetailPack(detail);
            if (pack == null || pack.Pet) return;
            var fitter = Marshal.ReadIntPtr(detail.Pointer + DetailArtFitter);
            var sprite = Illustrations.Get(pack);
            if (fitter == IntPtr.Zero || sprite == null) return;
            new NSP.ImageBoxFitter(fitter).Fit(sprite, Illustrations.Frame(pack, sprite));
        }

        // While these run, "current" is the pack being drawn. They nest, so the old value is put back afterwards.
        [HarmonyPatch]
        static class DrawingButton
        {
            static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(NSP.Codex_CharacterInfo_Button), "UpdateUI");
                yield return AccessTools.Method(typeof(NSP.Codex_CharacterInfo_Button), "UpdateOutline");
            }

            static void Prefix(NSP.Codex_CharacterInfo_Button __instance, out SkinPack __state)
            {
                __state = current;
                current = cells.GetValueOrDefault(__instance.Pointer);
            }

            static void Finalizer(SkinPack __state) => current = __state;
        }

        [HarmonyPatch(typeof(NSP.Codex_Character_Detail), "UpdateUI")]
        static class DrawingDetail
        {
            static void Prefix(NSP.Codex_Character_Detail __instance, out SkinPack __state)
            {
                __state = current;
                current = DetailPack(__instance);
            }

            static void Finalizer(SkinPack __state) => current = __state;
        }

        [HarmonyPatch(typeof(NSP.Codex_Character_Detail), "UpdateCharacterImage")]
        static class DrawingImage
        {
            static void Prefix(NSP.Codex_Character_Detail __instance, out SkinPack __state)
            {
                __state = current;
                current = DetailPack(__instance);
            }

            static void Finalizer(SkinPack __state) => current = __state;
        }

        [HarmonyPatch(typeof(NSP.Codex_Character_Detail), "OnIllustrationButtonClicked")]
        static class Magnifying
        {
            static void Prefix(NSP.Codex_Character_Detail __instance, out SkinPack __state)
            {
                __state = current;
                current = DetailPack(__instance);
            }

            static void Finalizer(SkinPack __state) => current = __state;
        }

        static bool Drawing(CharacterName character, int skin) =>
            current != null && !current.Pet && current.Character == character && current.BaseSkin == skin;

        // Count, level gauge and outline all read the skin's record.
        [HarmonyPatch(typeof(DataController), "GetEliminateSkinRecord")]
        [HarmonyPostfix]
        static void Count(CharacterName __0, int __1, ref long __result)
        {
            if (Drawing(__0, __1)) __result = Kills.Of(current);
        }

        [HarmonyPatch(typeof(DataController), "GetEliminatePetRecord")]
        [HarmonyPostfix]
        static void PetCount(int __0, ref long __result)
        {
            if (current != null && current.Pet && current.BaseSkin == __0) __result = Kills.Of(current);
        }

        // The game's own detailed-art buttons appear for a pack that has illustration.png.
        [HarmonyPatch(typeof(PlayerSelector), "HasCharacterIllustImage")]
        [HarmonyPostfix]
        static void HasArt(CharacterName __0, int __1, ref bool __result)
        {
            if (Drawing(__0, __1)) __result = Illustrations.Get(current) != null;
        }

        [HarmonyPatch(typeof(PlayerSelector), "GetCharacterIllustOriginalImage")]
        [HarmonyPostfix]
        static void Art(CharacterName __0, int __1, ref Sprite __result)
        {
            if (Drawing(__0, __1)) __result = Illustrations.Get(current);
        }

        // The base skin's crop rectangle does not fit a pack's picture.
        [HarmonyPatch(typeof(PlayerSkinData), "HasIllustCropRect", MethodType.Getter)]
        [HarmonyPostfix]
        static void Crop(ref bool __result)
        {
            if (current != null) __result = false;
        }
    }
}
