using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SkinTool
{
    public static class PackList
    {
        public static readonly List<SkinPack> All = new();    // skins, in the order of their ids
        public static readonly List<SkinPack> Pets = new();
        static string choices;
        static readonly HashSet<string> known = new();

        public static void Load(string root)
        {
            choices = Path.Combine(root, "chosen.txt");
            var skins = Path.Combine(root, "Skins");
            Directory.CreateDirectory(skins);
            // On a reload a known skin keeps its object, so cells already on screen stay valid.
            var old = new Dictionary<string, SkinPack>();
            foreach (var pack in All) old[pack.Id] = pack;
            foreach (var pack in Pets) old[pack.Id] = pack;
            All.Clear();
            Pets.Clear();
            foreach (var folder in Directory.GetDirectories(skins))
                try
                {
                    var info = Path.Combine(folder, "pet.txt");
                    if (!File.Exists(info)) info = Path.Combine(folder, "skin.txt");
                    if (File.Exists(info)) Add(folder, info, old);
                }
                catch (IOException) { PackWatcher.Retry(); }   // still being copied: try again
                catch (Exception e) { Plugin.Logger.LogError(folder + ": " + e.Message); }
            All.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            Pets.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        }

        static void Add(string folder, string info, Dictionary<string, SkinPack> old)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadAllLines(info))
            {
                int at = line.IndexOf('=');
                if (at > 0) values[line[..at].Trim()] = line[(at + 1)..].Trim();
            }
            // The same rules as DSCharacters ids: unique, and not empty or "0".
            // With no id= line at all (older packs) the folder name is used; a line left empty must be filled in.
            if (!values.TryGetValue("id", out var id)) id = Path.GetFileName(folder);
            else if (id.Length == 0 || id.Any(char.IsWhiteSpace))
                throw new InvalidDataException("Fill in id= with a unique name without spaces, for example id=FrostWolf");
            if (id == "0" || All.Exists(p => p.Id == id) || Pets.Exists(p => p.Id == id))
                throw new InvalidDataException("Id is taken or not allowed (give this folder another id= line): " + id);
            bool pet = string.Equals(values.GetValueOrDefault("character"), "pet", StringComparison.OrdinalIgnoreCase);
            var character = pet ? default : Enum.Parse<CharacterName>(values["character"], true);
            // A pet must say which game pet it is; a skin without "base" goes over the default one.
            int baseSkin = int.Parse(pet ? values["base"] : values.GetValueOrDefault("base", "0"));
            var pack = old.GetValueOrDefault(id) ?? new SkinPack { Id = id };
            pack.Folder = folder;
            pack.Name = values.GetValueOrDefault("name", id);
            pack.Description = values.GetValueOrDefault("description", "");
            pack.Character = character;
            pack.BaseSkin = baseSkin;
            pack.Pet = pet;
            (pet ? Pets : All).Add(pack);
            if (known.Add(id)) Plugin.Logger.LogInfo((pet ? "Pet: " : "Skin: ") + id);
            pack.Crop = values.GetValueOrDefault("illustration_crop", "");
        }

        public static void SaveChoices()
        {
            var lines = new List<string>();
            foreach (var pack in SkinCells.Chosen) lines.Add((int)pack.Character + "\t" + pack.Id);
            foreach (var pack in PetCells.Chosen) lines.Add("pet" + pack.BaseSkin + "\t" + pack.Id);
            try
            {
                File.WriteAllLines(choices + ".tmp", lines);
                File.Move(choices + ".tmp", choices, true);   // a crash mid-write leaves the old file whole
            }
            catch (Exception e) { Log.Warn("chosen.txt: " + e.Message); }
        }

        public static void LoadChoices(Dictionary<int, SkinPack> skins, Dictionary<int, SkinPack> pets)
        {
            if (!File.Exists(choices)) return;
            foreach (var line in File.ReadAllLines(choices))
            {
                var parts = line.Split('\t');
                if (parts.Length != 2) continue;
                var skin = All.Find(p => p.Id == parts[1]);
                if (skin != null) skins[(int)skin.Character] = skin;
                var pet = Pets.Find(p => p.Id == parts[1]);
                if (pet != null) pets[pet.BaseSkin] = pet;
            }
        }
    }
}
