using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEngine;

namespace SkinTool
{
    /// <summary>A pack's illustration.png and the part of it the codex popup shows.</summary>
    static class Illustrations
    {
        // Matched to the game's own popup: about 60% of the figure's height, a little room above the ears.
        const float Shown = 0.60f, Headroom = 0.075f, Aspect = 0.72f, HeadPart = 0.2f;
        const byte Solid = 32;

        static readonly Dictionary<string, (string Stamp, Sprite Sprite)> loaded = new();
        static readonly Dictionary<int, Rect> frames = new();   // automatic crop, by sprite id

        /// <summary>The pack's illustration.png, or null if it has none or it cannot be read.</summary>
        public static Sprite Get(SkinPack pack)
        {
            try
            {
                var info = new FileInfo(Path.Combine(pack.Folder, "illustration.png"));
                if (!info.Exists) return null;
                var stamp = info.LastWriteTimeUtc.Ticks + ":" + info.Length;
                if (loaded.TryGetValue(info.FullName, out var old) && old.Stamp == stamp && old.Sprite != null)
                    return old.Sprite;
                // Mipmaps and smooth filtering: large art is drawn much smaller than it is.
                var texture = TextureIO.Decode(File.ReadAllBytes(info.FullName), FilterMode.Trilinear, true);
                var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
                sprite.name = pack.Id;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                Free(old.Sprite);
                loaded[info.FullName] = (stamp, sprite);
                return sprite;
            }
            catch (Exception e)
            {
                Log.Warn(pack.Id + " illustration: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// In sprite pixels, origin bottom left. From illustration_crop= (x,y,width,height from the top left)
        /// if the pack has it, otherwise worked out from the picture's opaque pixels.
        /// </summary>
        public static Rect Frame(SkinPack pack, Sprite sprite)
        {
            if (!string.IsNullOrEmpty(pack.Crop))
            {
                var p = pack.Crop.Split(',');
                var v = new float[4];
                bool ok = p.Length == 4;
                for (int i = 0; ok && i < 4; i++)
                    ok = float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]);
                if (ok && v[2] > 0 && v[3] > 0) return new Rect(v[0], sprite.rect.height - v[1] - v[3], v[2], v[3]);
                Log.Warn(pack.Id + ": illustration_crop must be x,y,width,height");
            }
            int id = sprite.GetInstanceID();
            if (!frames.TryGetValue(id, out var frame)) frames[id] = frame = Measure(sprite.texture);
            return frame;
        }

        static Rect Measure(Texture2D texture)
        {
            var pixels = texture.GetPixels32();
            int width = texture.width, height = texture.height, bottom = height, top = -1;
            for (int y = 0; y < height; y++)   // row 0 is the bottom one
                for (int x = 0; x < width; x++)
                    if (pixels[y * width + x].a > Solid)
                    {
                        if (y < bottom) bottom = y;
                        top = y;
                        break;
                    }
            if (top < 0) return new Rect(0, 0, width, height);

            // Centred on the head, so a tail, cape or weapon to one side does not push the figure over.
            int figure = top - bottom + 1, left = width, right = -1;
            for (int y = top; y > top - figure * HeadPart; y--)
                for (int x = 0; x < width; x++)
                    if (pixels[y * width + x].a > Solid)
                    {
                        if (x < left) left = x;
                        if (x > right) right = x;
                    }
            float h = figure * Shown, w = h * Aspect;
            return new Rect((left + right + 1) / 2f - w / 2, top + 1 + h * Headroom - h, w, h);
        }

        /// <summary>Frees the pictures of packs whose illustration.png is gone.</summary>
        public static void Prune()
        {
            var gone = new List<string>();
            foreach (var pair in loaded)
                if (!File.Exists(pair.Key)) gone.Add(pair.Key);
            foreach (var file in gone)
            {
                Free(loaded[file].Sprite);
                loaded.Remove(file);
            }
        }

        static void Free(Sprite sprite)
        {
            if (sprite == null) return;
            frames.Remove(sprite.GetInstanceID());
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }
    }
}
