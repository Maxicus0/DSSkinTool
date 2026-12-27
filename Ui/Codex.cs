using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SkinTool
{
    /// <summary>
    /// Adds one entry per pack to the codex: skins after their character's last unlocked skin, pets after the last unlocked pet.
    /// The game's entry list is not changed, so its counts, rewards and save data stay as they were.
    /// </summary>
    [HarmonyPatch]
    public static partial class Codex   // the list; the popup is in CodexDetail.cs
    {
        // Private fields, read from the dump. A game update can move them.
        const int Tab = 96, ListView = 112, Entries = 120;                                  // Codex_CharacterInfo
        const int ButtonPicture = 32, ButtonDot = 72, ButtonType = 88, ButtonOwner = 92, ButtonId = 96;   // ..._Button
        const int DetailType = 104, DetailOwner = 108, DetailId = 112, DetailPicture = 160;
        const int DetailArtFitter = 248;
        const int CharacterEntry = 0, SkinEntry = 1, PetEntry = 3;      // Types.CodexCharacterType; the tabs use the same numbers

        static readonly Dictionary<IntPtr, SkinPack> cells = new();   // buttons showing a pack right now
        static readonly Dictionary<int, NSP.Codex_CharacterInfo> tabs = new();      // the skin and pet tabs

        static readonly Dictionary<int, string> states = new();   // unlocks at the last rebuild

        // The pack whose entry the game is drawing right now, so its questions about the base skin get our answers.
        static SkinPack current;

        [HarmonyPatch(typeof(NSP.Codex_CharacterInfo), "CreateButtons")]
        [HarmonyPostfix]
        static void Created(NSP.Codex_CharacterInfo __instance)
        {
            // One class serves every tab (characters, skins, weapons, pets): only two of them get packs.
            int tab = Marshal.ReadInt32(__instance.Pointer, Tab);
            if (tab != SkinEntry && tab != PetEntry) return;
            tabs[tab] = __instance;
            Extend();
        }

        // The buttons are created only once, so an opened tab is redone if something has been unlocked since.
        // Only then: rebuilding a list on every switch is wasted time.
        [HarmonyPatch(typeof(NSP.Codex_CharacterInfo), "OnTabToggled")]
        [HarmonyPostfix]
        static void Opened(NSP.Codex_CharacterInfo __instance, bool __0)
        {
            int tab = Marshal.ReadInt32(__instance.Pointer, Tab);
            if (__0 && states.TryGetValue(tab, out var old) && old != State(tab, __instance)) Extend(tab, __instance);
        }

        static bool Unlocked(int tab, int owner, int id)
        {
            var data = DataController.Instance;
            if (tab == PetEntry) return data.LoadPetUnlock(id);
            var character = (CharacterName)owner;
            return data.LoadPlayerUnlock(character) && (id == 0 || data.LoadPlayerSkinUnlock(character, id));
        }

        // Which of the game's entries are unlocked, as text.
        static string State(int tab, NSP.Codex_CharacterInfo codex)
        {
            var list = Marshal.ReadIntPtr(codex.Pointer + Entries);
            if (list == IntPtr.Zero) return "";
            var items = Marshal.ReadIntPtr(list + 16) + 32;
            var state = new System.Text.StringBuilder();
            for (int i = 0; i < Marshal.ReadInt32(list + 24); i++)
                state.Append(Unlocked(tab, Marshal.ReadInt32(items + i * 12, 4), Marshal.ReadInt32(items + i * 12, 8)) ? '1' : '0');
            return state.ToString();
        }

        internal static void Extend()
        {
            foreach (var tab in tabs) Extend(tab.Key, tab.Value);
        }

        static void Extend(int tab, NSP.Codex_CharacterInfo codex)
        {
            if (codex == null) return;
            var view = Marshal.ReadIntPtr(codex.Pointer + ListView);
            var list = Marshal.ReadIntPtr(codex.Pointer + Entries);
            if (view == IntPtr.Zero || list == IntPtr.Zero) return;

            int count = Marshal.ReadInt32(list + 24);          // List<T>._size
            var items = Marshal.ReadIntPtr(list + 16) + 32;    // first element of List<T>._items
            bool pets = tab == PetEntry;
            var packs = (pets ? PackList.Pets : PackList.All).ToArray();

            int Owner(int i) => Marshal.ReadInt32(items + i * 12, pets ? 8 : 4);
            var rows = new List<(int Index, SkinPack Pack)>();
            var placed = new HashSet<SkinPack>();
            // Within a group (a character's skins, or all pets), unlocked packs go after the last unlocked entry.
            int Section(int i) => pets ? 0 : Owner(i);
            int SectionOf(SkinPack pack) => pets ? 0 : (int)pack.Character;
            var lastUnlocked = new Dictionary<int, int>();
            for (int i = 0; i < count; i++)
                if (Unlocked(tab, Owner(i), Marshal.ReadInt32(items + i * 12, 8))) lastUnlocked[Section(i)] = i;

            for (int i = 0; i < count; i++)
            {
                rows.Add((i, null));
                if (lastUnlocked.TryGetValue(Section(i), out int anchor) && anchor == i)
                    foreach (var pack in packs)
                        if (SectionOf(pack) == Section(i) && Unlocked(tab, (int)pack.Character, pack.BaseSkin)
                            && placed.Add(pack)) rows.Add((-1, pack));
                if (pets || (i + 1 < count && Owner(i + 1) == Owner(i))) continue;
                foreach (var pack in packs)
                    if (SectionOf(pack) == Owner(i) && placed.Add(pack)) rows.Add((-1, pack));   // locked
            }
            foreach (var pack in packs)
                if (!placed.Contains(pack)) rows.Add((-1, pack));   // locked pets, and skins with nothing to go after
            states[tab] = State(tab, codex);

            Action<NSP.Codex_CharacterInfo_Button, int> fill = (button, index) =>
            {
                int type = tab, owner, id;
                cells.Remove(button.Pointer);
                var row = rows[index];
                if (row.Pack == null)
                {
                    var entry = items + row.Index * 12;            // (type, character, id)
                    type = Marshal.ReadInt32(entry);
                    owner = Marshal.ReadInt32(entry, 4);
                    id = Marshal.ReadInt32(entry, 8);
                }
                else
                {
                    var pack = row.Pack;
                    cells[button.Pointer] = pack;
                    owner = (int)pack.Character;
                    id = pack.BaseSkin;
                }
                button.Init((Types.CodexCharacterType)type, (CharacterName)owner, id);
            };
            new NSP.GUIList_Codex_CharacterInfo_Button(view).Setup(rows.Count, fill);
        }

        // A character's own entry shows its default skin, so it keeps the game's art while a pack is worn.
        static void Picture(Image picture, int type, SkinPack pack, int owner, int id)
        {
            if (type == SkinEntry) SkinCells.Dress(picture, pack, owner, id);
            else if (type == CharacterEntry) SkinCells.Dress(picture, null, owner, 0);
            else if (type == PetEntry) PetCells.Dress(picture, pack, id);
            else picture.overrideSprite = null;
        }

        [HarmonyPatch(typeof(NSP.Codex_CharacterInfo_Button), "UpdateUI")]
        [HarmonyPostfix]
        static void Button(NSP.Codex_CharacterInfo_Button __instance)
        {
            var pointer = Marshal.ReadIntPtr(__instance.Pointer + ButtonPicture);
            if (pointer == IntPtr.Zero) return;
            Picture(new Image(pointer), Marshal.ReadInt32(__instance.Pointer, ButtonType),
                cells.GetValueOrDefault(__instance.Pointer),
                Marshal.ReadInt32(__instance.Pointer, ButtonOwner), Marshal.ReadInt32(__instance.Pointer, ButtonId));
        }

        // The "new" dot belongs to the base skin, not to the pack.
        [HarmonyPatch(typeof(NSP.Codex_CharacterInfo_Button), "UpdateRedDotStatus")]
        [HarmonyPostfix]
        static void Dot(NSP.Codex_CharacterInfo_Button __instance)
        {
            if (!cells.ContainsKey(__instance.Pointer)) return;
            var dot = Marshal.ReadIntPtr(__instance.Pointer + ButtonDot);
            if (dot != IntPtr.Zero) new Component(dot).gameObject.SetActive(false);
        }
    }
}
