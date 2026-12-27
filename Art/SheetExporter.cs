using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace SkinTool
{
    /// <summary>F2 and F3: saves a character's or pet's sheets as a ready-made pack folder.</summary>
    static class SheetExporter
    {
        /// <summary>
        /// Saves only the current character's sheets: the skin (all its forms), its weapon effects,
        /// and the sheets of effect objects named after it.
        /// </summary>
        public static void Export(string root, PlayerMovement player, string character, int skin)
        {
            var number = skin.ToString("00", CultureInfo.InvariantCulture);
            var name = Regex.Escape(character);
            // "...-Werewolf 00 H-hash", "...-Werewolf 00-hash", "...-WerewolfWeapon000 Fx-hash"
            var mine = new Regex("(^|-)" + name + " " + number + "(?![0-9])|(^|-)" + name + "Weapon[0-9]+ Fx",
                RegexOptions.IgnoreCase);
            var sheets = new Dictionary<int, Texture2D>();
            void Take(Texture2D t) { if (t != null) sheets[t.GetInstanceID()] = t; }

            foreach (var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
                if (texture != null && mine.IsMatch(texture.name)) Take(texture);

            // The body on screen, in case a character's sheets are not named after it.
            var body = player.sr == null ? null : player.sr.sprite;
            if (body != null) Take(body.texture);

            var effect = character + " " + number + " ";
            foreach (var renderer in Resources.FindObjectsOfTypeAll<SpriteRenderer>())
            {
                if (renderer == null || renderer.sprite == null) continue;
                for (var t = renderer.transform; t != null; t = t.parent)
                    if (t.name.StartsWith(effect, StringComparison.OrdinalIgnoreCase))
                    {
                        Take(renderer.sprite.texture);
                        break;
                    }
            }

            Write(Path.Combine(root, character + " " + number), "skin.txt", "My " + character + " skin",
                character, skin, sheets);
        }

        /// <summary>Saves the sheets of the pet that is out: what it shows now, its icon and anything named after it.</summary>
        public static void ExportPet(string root)
        {
            PlayerPet pet = null;
            foreach (var candidate in Resources.FindObjectsOfTypeAll<PlayerPet>())
                if (candidate != null && candidate.gameObject.activeInHierarchy) { pet = candidate; break; }
            if (pet == null)
            {
                Plugin.Logger.LogWarning("No pet is out. Equip one and press F3 again.");
                return;
            }
            int id = pet.ID;
            var sheets = new Dictionary<int, Texture2D>();
            void Take(Texture2D t) { if (t != null) sheets[t.GetInstanceID()] = t; }

            // "Pet001", "Pet 1": the number must not run on into another digit.
            var mine = new Regex("(^|[- ])Pet ?0*" + id + "(?![0-9])", RegexOptions.IgnoreCase);
            foreach (var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
                if (texture != null && mine.IsMatch(texture.name)) Take(texture);
            foreach (var renderer in Resources.FindObjectsOfTypeAll<SpriteRenderer>())
                if (renderer != null && renderer.sprite != null && renderer.transform.IsChildOf(pet.transform))
                    Take(renderer.sprite.texture);
            var icon = PetSelector.GetPetIcon(id);
            if (icon != null) Take(icon.texture);

            var number = id.ToString("00", CultureInfo.InvariantCulture);
            Write(Path.Combine(root, "Pet " + number), "pet.txt", "My Pet skin", "pet", id, sheets);
        }

        // Laid out as a skin folder, ready to be copied into Skins.
        static void Write(string folder, string infoName, string name, string character, int number,
            Dictionary<int, Texture2D> sheets)
        {
            var textures = Path.Combine(folder, "textures");
            Directory.CreateDirectory(textures);
            var info = Path.Combine(folder, infoName);
            if (!File.Exists(info))   // a second dump keeps the id and any edits
                File.WriteAllLines(info, new[]
                {
                    "id=",   // for the skin's author to fill in
                    "name=" + name,
                    "description=",
                    "character=" + character,
                    "base=" + number,
                });
            foreach (var pair in sheets)
            {
                var texture = pair.Value;
                File.WriteAllBytes(Path.Combine(textures, SheetReplacer.Key(texture).Name + ".png"),
                    SheetReplacer.Original(pair.Key) ?? TextureIO.Png(texture, texture.width, texture.height));
            }
            Plugin.Logger.LogInfo("Exported " + sheets.Count + " sheet(s) to " + folder);
        }
    }
}
