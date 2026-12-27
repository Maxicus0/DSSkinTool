using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace SkinTool
{
    /// <summary>
    /// Replaces the pixels of the game's own textures, the way DSTranslator does: the sprites, animators and
    /// effects stay as they are and simply show the new picture.
    /// </summary>
    static class SheetReplacer
    {
        static readonly Dictionary<int, (string Name, string Match)> keys = new();   // by texture id
        static readonly Dictionary<int, byte[]> originals = new();     // pixels before the first replacement
        static readonly Dictionary<int, string> applied = new();       // texture id -> file and save time now in it
        static readonly Dictionary<string, (string File, string Saved)> wanted = new(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<int> unmatched = new();                // textures no worn pack replaces
        // Set on a texture that holds our pixels. The game unloads unused assets at every loading screen, and a
        // sheet loaded again can come back with the same id but the game's own pixels, and without this flag.
        const HideFlags Mark = HideFlags.DontSaveInEditor;   // no effect in the built game
        static bool stale = true;
        static float next;

        /// <summary>The file name a texture is exported as, and the name it is matched by.</summary>
        public static (string Name, string Match) Key(Texture2D t)
        {
            int id = t.GetInstanceID();
            if (keys.TryGetValue(id, out var key)) return key;
            var name = string.Join("_", t.name.Split(Path.GetInvalidFileNameChars())) + "__" + t.width + "x" + t.height;
            return keys[id] = (name, PackFiles.Match(name));
        }

        /// <summary>The untouched pixels of a texture that has been replaced, or null.</summary>
        public static byte[] Original(int id) => originals.GetValueOrDefault(id);

        /// <summary>Call after the chosen skins or their files change.</summary>
        public static void Invalidate()
        {
            stale = true;
            next = 0;
        }

        public static void ScanSoon() => Invalidate();

        /// <summary>Looks at all loaded textures this frame instead of waiting for the next scan.</summary>
        public static void ScanNow() => next = 0;

        /// <summary>Once a second, picks up sheets the game has loaded since the last look.</summary>
        public static void Frame()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;

            if (stale)
            {
                wanted.Clear();
                unmatched.Clear();
                foreach (var pack in SkinCells.Chosen.Concat(PetCells.Chosen))
                    foreach (var file in PackFiles.Of(pack)) wanted[file.Key] = file.Value;
                stale = false;
            }
            if (wanted.Count == 0 && applied.Count == 0) return;
            foreach (var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
                Check(texture);
        }

        public static void Check(Texture2D texture)
        {
            if (texture == null) return;
            try
            {
                int id = texture.GetInstanceID();
                bool replaced = applied.TryGetValue(id, out var current);
                if (!replaced && (wanted.Count == 0 || unmatched.Contains(id))) return;

                if (!wanted.TryGetValue(Key(texture).Match, out var source))
                {
                    unmatched.Add(id);
                    if (!replaced) return;
                    if (originals.TryGetValue(id, out var old)) ImageConversion.LoadImage(texture, old);   // skin taken off
                    texture.hideFlags &= ~Mark;
                    applied.Remove(id);
                    return;
                }
                var file = source.File;
                var stamp = file + "|" + source.Saved;
                // Saving the file again changes the stamp; loading the sheet again drops the mark.
                if (replaced && current == stamp && (texture.hideFlags & Mark) != 0) return;
                var bytes = File.ReadAllBytes(file);        // throws while an editor is writing: tried again
                applied[id] = stamp;   // set now, so a bad file is not retried every frame
                texture.hideFlags |= Mark;
                if (!TextureIO.Size(bytes, out int width, out int height)
                    || (long)width * texture.height != (long)height * texture.width)
                {
                    Log.Warn(file + " must be a PNG with the aspect ratio of " + texture.width + "x" + texture.height);
                    return;
                }
                if (width != texture.width || height != texture.height)
                    bytes = TextureIO.Resize(bytes, texture.width, texture.height);
                if (!originals.ContainsKey(id)) originals[id] = TextureIO.Png(texture, texture.width, texture.height);
                if (!ImageConversion.LoadImage(texture, bytes)) Log.Warn("Could not replace with " + file);
            }
            catch (Exception e) { Log.Warn(texture.name + ": " + e.Message); }
        }
    }
}
