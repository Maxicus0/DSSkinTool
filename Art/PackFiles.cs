using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace SkinTool
{
    /// <summary>The PNGs of each pack's textures folder, listed once and kept until Skins changes.</summary>
    static class PackFiles
    {
        static readonly Regex AtlasHash = new("-[0-9a-f]{8}(?=__[0-9]+x[0-9]+$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Dictionary<string, Dictionary<string, (string File, string Saved)>> folders = new();

        /// <summary>The atlas hash in a sheet's name can change with a game update, so it is ignored when matching.</summary>
        public static string Match(string name) => AtlasHash.Replace(name, "");

        public static Dictionary<string, (string File, string Saved)> Of(SkinPack pack)
        {
            if (folders.TryGetValue(pack.Folder, out var files)) return files;
            files = new(StringComparer.OrdinalIgnoreCase);
            var folder = Path.Combine(pack.Folder, "textures");
            if (Directory.Exists(folder))
                foreach (var file in Directory.GetFiles(folder, "*.png"))
                {
                    var info = new FileInfo(file);
                    files[Match(Path.GetFileNameWithoutExtension(file))] = (file, info.LastWriteTimeUtc.Ticks + ":" + info.Length);
                }
            return folders[pack.Folder] = files;
        }

        public static void Clear() => folders.Clear();
    }
}
