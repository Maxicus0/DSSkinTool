using System;
using System.IO;
using UnityEngine;

namespace SkinTool
{
    /// <summary>
    /// Reports changes under Skins. The system tells us about them, so nothing is read from disk while idle.
    /// A burst of events (copying a folder, saving a PNG) is answered once, after it has gone quiet.
    /// </summary>
    sealed class PackWatcher : IDisposable
    {
        const float Quiet = 0.5f;
        readonly FileSystemWatcher watcher;
        volatile bool touched;   // set from the watcher's own thread
        bool pending;
        float due;

        public PackWatcher(string folder)
        {
            Directory.CreateDirectory(folder);
            watcher = new FileSystemWatcher(folder)
            {
                IncludeSubdirectories = true,
                InternalBufferSize = 64 * 1024,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
                    | NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            watcher.Changed += (_, _) => touched = true;
            watcher.Created += (_, _) => touched = true;
            watcher.Deleted += (_, _) => touched = true;
            watcher.Renamed += (_, _) => touched = true;
            watcher.Error += (_, _) => touched = true;   // events were lost: reload everything
            watcher.EnableRaisingEvents = true;
        }

        public bool Changed()
        {
            if (touched || (retry && !pending))
            {
                touched = retry = false;
                pending = true;
                due = Time.unscaledTime + Quiet;
            }
            if (!pending || Time.unscaledTime < due) return false;
            pending = false;
            return true;
        }

        /// <summary>Asks for another reload, for a file that could not be read yet.</summary>
        public static void Retry() => retry = true;
        static volatile bool retry;

        public void Dispose() => watcher.Dispose();
    }
}
