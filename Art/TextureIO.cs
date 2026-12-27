using System.IO;
using UnityEngine;

namespace SkinTool
{
    /// <summary>Loading, measuring, resizing and encoding textures.</summary>
    static class TextureIO
    {
        public static Texture2D Decode(byte[] bytes, FilterMode filter, bool mipmaps = false)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, mipmaps);
            texture.hideFlags = HideFlags.HideAndDontSave;
            if (!ImageConversion.LoadImage(texture, bytes))
            {
                Object.Destroy(texture);
                throw new InvalidDataException("not a readable picture");
            }
            texture.filterMode = filter;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        public static bool Size(byte[] png, out int width, out int height)
        {
            width = height = 0;
            if (png.Length < 24 || png[0] != 0x89 || png[1] != 'P' || png[2] != 'N' || png[3] != 'G') return false;
            width = png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19];
            height = png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23];
            return width > 0 && height > 0;
        }

        public static byte[] Resize(byte[] png, int width, int height)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                ImageConversion.LoadImage(source, png);
                source.filterMode = FilterMode.Point;   // keeps pixel art sharp
                return Png(source, width, height);
            }
            finally { Object.Destroy(source); }
        }

        // Game textures can't be read directly, so they are drawn to a render texture and copied from it.
        public static byte[] Png(Texture2D source, int width, int height)
        {
            var copy = Copy(source, width, height);
            byte[] png = ImageConversion.EncodeToPNG(copy);
            Object.Destroy(copy);
            return png;
        }

        public static Texture2D Copy(Texture2D source, int width, int height)
        {
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            copy.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            return copy;
        }
    }
}
