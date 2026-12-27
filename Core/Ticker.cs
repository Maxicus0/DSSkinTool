using System;
using System.IO;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SkinTool
{
    /// <summary>The per-frame work.</summary>
    public class Ticker : MonoBehaviour
    {
        bool ready;
        PackWatcher watcher;
        public Ticker(IntPtr pointer) : base(pointer) { }

        void Update()
        {
            if (ready) return;
            ready = true;   // textures are made here, once Unity is running
            Guard(() =>
            {
                Kills.Load(Plugin.Root);
                watcher = new PackWatcher(Path.Combine(Plugin.Root, "Skins"));
                PackList.Load(Plugin.Root);
                SkinCells.Restore();
            });
        }

        void OnApplicationQuit()
        {
            Kills.Save();
            watcher?.Dispose();
        }

        void LateUpdate()   // after the game's animators have set their frames
        {
            if (!ready) return;
            // Guarded one by one, so a fault in one does not stop the others.
            Guard(Reload);
            Guard(SheetReplacer.Frame);
            Guard(MenuSheets.Frame);
            Guard(Kills.Frame);
            Guard(Player);
        }

        void Reload()
        {
            if (watcher == null || !watcher.Changed()) return;
            Log.Reset();
            PackList.Load(Plugin.Root);
            PackFiles.Clear();
            Portraits.Clear();
            Illustrations.Prune();
            SheetReplacer.Invalidate();
            SkinCells.Restore();
            SkinCells.Refresh();
            PetCells.Refresh();
            Codex.Extend();
        }

        static void Player()
        {
            var keyboard = Keyboard.current;
            var export = Path.Combine(Plugin.Root, "Export");
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame) SheetExporter.ExportPet(export);
            var player = PlayerMovement.Instance;
            var game = GameManager.Instance;
            if (player == null || game == null) return;
            // A sheet that has just been loaded is replaced at once, not at the next scan.
            var sr = player.sr;
            if (sr != null && sr.sprite != null) SheetReplacer.Check(sr.sprite.texture);
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame)
                SheetExporter.Export(export, player, game.nowChar.ToString(), game.nowCharSkinID);
        }

        [HideFromIl2Cpp]
        static void Guard(Action action)
        {
            try { action(); }
            catch (Exception e) { Log.Warn(e.ToString()); }
        }
    }
}
