using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace SkinTool
{
    /// <summary>Kills made while wearing each pack, kept in the mod's own file beside the game's save.</summary>
    [HarmonyPatch]
    public static class Kills
    {
        static readonly Dictionary<string, long> counts = new();   // by pack id
        static string file;
        static bool dirty;
        static float next;

        public static long Of(SkinPack pack) => counts.GetValueOrDefault(pack.Id);

        public static void Load(string root)
        {
            file = Path.Combine(root, "kills.txt");
            try
            {
                if (!File.Exists(file)) return;
                foreach (var line in File.ReadAllLines(file))
                {
                    var parts = line.Split('\t');
                    if (parts.Length == 2 && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
                        counts[parts[0]] = n;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError("kills.txt could not be read, so it will not be overwritten: " + e.Message);
                file = null;
            }
        }

        // The game records a kill for the skin being played: the pack worn over that skin gets it too.
        [HarmonyPatch(typeof(DataController), "AddEliminateSkinRecord")]
        [HarmonyPostfix]
        static void Add(CharacterName __0, int __1)
        {
            var pack = SkinCells.Worn((int)__0);
            if (pack == null || pack.BaseSkin != __1) return;
            counts[pack.Id] = Of(pack) + 1;
            dirty = true;
        }

        [HarmonyPatch(typeof(DataController), "AddEliminatePetRecord")]
        [HarmonyPostfix]
        static void AddPet(int __0)
        {
            if (!PetCells.ChosenByPet.TryGetValue(__0, out var pack)) return;
            counts[pack.Id] = Of(pack) + 1;
            dirty = true;
        }

        /// <summary>Saves at most every few seconds, not on every kill.</summary>
        public static void Frame()
        {
            if (!dirty || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 3f;
            Save();
        }

        public static void Save()
        {
            if (!dirty || file == null) return;
            try
            {
                var lines = new List<string>();
                foreach (var pair in counts) lines.Add(pair.Key + "\t" + pair.Value.ToString(CultureInfo.InvariantCulture));
                File.WriteAllLines(file + ".tmp", lines);
                File.Move(file + ".tmp", file, true);   // a crash mid-write leaves the old file whole
                dirty = false;
            }
            catch (Exception e) { Log.Warn("kills.txt: " + e.Message); }
        }
    }
}
