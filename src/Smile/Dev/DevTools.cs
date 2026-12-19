using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FMODUnity;
using Smile.API;
using I2.Loc;
using UnityEngine;

namespace Smile.Dev
{
    /// <summary>
    /// Tools for mod developers. Turn them on by placing an empty <c>dev.txt</c> file in the Mods folder:
    /// F9 reloads changed mods, F10 exports the names and files of the loaded graphics to <c>Mods/_export</c>.
    /// </summary>
    public static class DevTools
    {
        private static readonly Dictionary<ModContainer, DateTime> seen = new Dictionary<ModContainer, DateTime>();
        private static bool? enabled;

        public static bool Enabled
        {
            get
            {
                if (!enabled.HasValue) enabled = File.Exists(Path.Combine(ModManager.ModsFolder, "dev.txt"));
                return enabled.Value;
            }
        }

        private static string ExportFolder => Path.Combine(ModManager.ModsFolder, "_export");

        internal static void Update()
        {
            if (!Game.IsReady || !Enabled) return;
            if (seen.Count == 0) RememberTimes();
            if (Input.GetKeyDown(KeyCode.F9)) ReloadChanged();
            if (Input.GetKeyDown(KeyCode.F10)) UI.Toasts.Show("Exported to Mods/_export: " + ExportAll(), 5f);
        }

        private static DateTime StampOf(ModContainer mod) => mod.Manifest.Assembly == null
            ? Directory.GetFiles(mod.Folder, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith("config.json") && !f.EndsWith(".log")).Max(File.GetLastWriteTimeUtc)
            : File.GetLastWriteTimeUtc(Path.Combine(mod.Folder, mod.Manifest.Assembly));

        private static void RememberTimes() { foreach (var m in ModManager.All) seen[m] = StampOf(m); }

        /// <summary>Reloads the mods whose files changed since the last check.</summary>
        public static int ReloadChanged()
        {
            ModManager.Refresh();
            var changed = ModManager.All.Where(m => !seen.TryGetValue(m, out var t) || t != StampOf(m)).ToList();
            foreach (var mod in changed) ModManager.Reload(mod);
            RememberTimes();
            UI.Toasts.Show(changed.Count == 0 ? "No mods changed" : "Reloaded: " + string.Join(", ", changed.Select(m => m.Manifest.Name)), 3f);
            return changed.Count;
        }

        /// <summary>Writes lists and files of everything the game has in memory right now.</summary>
        public static string ExportAll()
        {
            Directory.CreateDirectory(ExportFolder);
            int textures = ExportTextures(), models = ExportModels();
            File.WriteAllLines(Path.Combine(ExportFolder, "sounds.txt"), SoundNames());
            File.WriteAllLines(Path.Combine(ExportFolder, "texts.txt"), LocalizationManager.GetTermsList().OrderBy(t => t)
                .Select(t => t + "\t" + LocalizationManager.GetTranslation(t)));
            File.WriteAllText(Path.Combine(ExportFolder, "menu.txt"), Hierarchy(Game.Menus.GetMenu(UIMenuBase.MenuType.Main).transform.parent));
            if (Game.CurrentLevel != null)
                File.WriteAllText(Path.Combine(ExportFolder, "map " + Safe(Game.CurrentLevel.name) + ".txt"), Hierarchy(Game.CurrentLevel.transform));
            return textures + " textures, " + models + " models";
        }

        public static int ExportTextures()
        {
            string dir = Path.Combine(ExportFolder, "textures");
            Directory.CreateDirectory(dir);
            int n = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                string file = Path.Combine(dir, Safe(t.name) + ".png");
                if (t.name.Length == 0 || t.hideFlags != HideFlags.None || t.width < 4 || File.Exists(file)) continue;
                File.WriteAllBytes(file, TextureTools.ToPng(t));
                n++;
            }
            return n;
        }

        public static int ExportModels()
        {
            string dir = Path.Combine(ExportFolder, "models");
            Directory.CreateDirectory(dir);
            int n = 0;
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>())
            {
                string file = Path.Combine(dir, Safe(m.name) + ".obj");
                if (m.name.Length == 0 || m.hideFlags != HideFlags.None || !m.isReadable || m.vertexCount == 0 || File.Exists(file)) continue;
                ObjMesh.Write(m, file);
                n++;
            }
            return n;
        }

        /// <summary>Paths of all the game's sounds and music.</summary>
        public static List<string> SoundNames()
        {
            var names = new List<string>();
            RuntimeManager.StudioSystem.getBankList(out var banks);
            foreach (var bank in banks)
            {
                bank.getEventList(out var events);
                foreach (var e in events) if (e.getPath(out string path) == FMOD.RESULT.OK) names.Add(path);
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        /// <summary>Tree of objects with their components.</summary>
        public static string Hierarchy(Transform root)
        {
            var text = new StringBuilder();
            void Walk(Transform t, int depth)
            {
                text.Append(' ', depth * 2).Append(t.gameObject.activeSelf ? "" : "(inactive)").Append(t.name);
                foreach (var c in t.GetComponents<Component>()) if (c != null && !(c is Transform)) text.Append(" [").Append(c.GetType().Name).Append(']');
                text.Append('\n');
                foreach (Transform child in t) Walk(child, depth + 1);
            }
            Walk(root, 0);
            return text.ToString();
        }

        private static string Safe(string name) => string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
    }
}
