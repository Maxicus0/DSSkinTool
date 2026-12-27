using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SkinTool
{
    /// <summary>Small pictures for the game's cells, cut from a pack's sheets.</summary>
    static class Portraits
    {
        static readonly Dictionary<string, Texture2D> pictures = new();   // pixels that portraits are cut from
        static readonly Dictionary<string, Sprite> portraits = new();

        /// <summary>
        /// The same cut of the sheet as a game sprite, from a pack's PNG; with no pack (or no PNG for that sheet)
        /// from the game's untouched pixels. The game's framing is kept, so it looks like its own portraits.
        /// </summary>
        public static Sprite Get(SkinPack pack, Sprite game)
        {
            try
            {
                var sheet = game.texture;
                if (sheet == null) return null;
                int id = sheet.GetInstanceID();
                string file = null, source = "original|" + id;
                if (pack != null && PackFiles.Of(pack).TryGetValue(SheetReplacer.Key(sheet).Match, out var found))
                {
                    file = found.File;
                    source = file + "|" + found.Saved;
                }
                if (!pictures.TryGetValue(source, out var texture) || texture == null)
                {
                    var bytes = file != null ? File.ReadAllBytes(file) : SheetReplacer.Original(id);
                    if (bytes != null) texture = TextureIO.Decode(bytes, sheet.filterMode);
                    else
                    {
                        // Copied straight from the game's texture: encoding a large sheet to PNG is slow.
                        texture = TextureIO.Copy(sheet, sheet.width, sheet.height);
                        texture.hideFlags = HideFlags.HideAndDontSave;
                        texture.filterMode = sheet.filterMode;
                        texture.wrapMode = TextureWrapMode.Clamp;
                    }
                    pictures[source] = texture;
                }
                // In an atlas, textureRect is where the sprite lies; elsewhere rect is the whole framing.
                var r = sheet.name.StartsWith("sactx") ? game.textureRect : game.rect;
                var spot = source + "|" + r.x + "," + r.y + "," + r.width + "," + r.height;
                if (!portraits.TryGetValue(spot, out var sprite) || sprite == null)
                {
                    float scale = (float)texture.width / sheet.width;
                    sprite = Sprite.Create(texture, new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale),
                        new Vector2(0.5f, 0.5f), game.pixelsPerUnit * scale, 0, SpriteMeshType.FullRect);
                    sprite.hideFlags = HideFlags.HideAndDontSave;
                    portraits[spot] = sprite;
                }
                return sprite;
            }
            catch (Exception e)
            {
                Log.Warn("Portrait " + game.name + ": " + e.Message);
                return null;
            }
        }

        /// <summary>Frees the old pictures after a reload; the screens are redrawn right after.</summary>
        public static void Clear()
        {
            foreach (var sprite in portraits.Values)
                if (sprite != null) UnityEngine.Object.Destroy(sprite);
            foreach (var texture in pictures.Values)
                if (texture != null) UnityEngine.Object.Destroy(texture);
            portraits.Clear();
            pictures.Clear();
        }
    }
}
