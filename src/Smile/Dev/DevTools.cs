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
    /// Strumenti per chi sviluppa mod. Si accendono mettendo un file vuoto <c>dev.txt</c> nella cartella Mods:
    /// F9 ricarica le mod modificate, F10 esporta in <c>Mods/_export</c> nomi e file della grafica caricata.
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
            if (Input.GetKeyDown(KeyCode.F10)) UI.Toasts.Show("Esportati in Mods/_export: " + ExportAll(), 5f);
        }

        private static DateTime StampOf(ModContainer mod) => mod.Manifest.Assembly == null
            ? Directory.GetFiles(mod.Folder, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith("config.json") && !f.EndsWith(".log")).Max(File.GetLastWriteTimeUtc)
            : File.GetLastWriteTimeUtc(Path.Combine(mod.Folder, mod.Manifest.Assembly));

        private static void RememberTimes() { foreach (var m in ModManager.All) seen[m] = StampOf(m); }

        /// <summary>Ricarica le mod il cui file è cambiato dall'ultimo controllo.</summary>
        public static int ReloadChanged()
        {
            ModManager.Refresh();
            var changed = ModManager.All.Where(m => !seen.TryGetValue(m, out var t) || t != StampOf(m)).ToList();
            foreach (var mod in changed) ModManager.Reload(mod);
            RememberTimes();
            UI.Toasts.Show(changed.Count == 0 ? "Nessuna mod modificata" : "Ricaricate: " + string.Join(", ", changed.Select(m => m.Manifest.Name)), 3f);
            return changed.Count;
        }

        /// <summary>Scrive elenchi e file di tutto ciò che il gioco ha in memoria in questo momento.</summary>
        public static string ExportAll()
        {
            Directory.CreateDirectory(ExportFolder);
            int textures = ExportTextures(), models = ExportModels();
            File.WriteAllLines(Path.Combine(ExportFolder, "suoni.txt"), SoundNames());
            File.WriteAllLines(Path.Combine(ExportFolder, "testi.txt"), LocalizationManager.GetTermsList().OrderBy(t => t)
                .Select(t => t + "\t" + LocalizationManager.GetTranslation(t)));
            File.WriteAllText(Path.Combine(ExportFolder, "menu.txt"), Hierarchy(Game.Menus.GetMenu(UIMenuBase.MenuType.Main).transform.parent));
            if (Game.CurrentLevel != null)
                File.WriteAllText(Path.Combine(ExportFolder, "mappa " + Safe(Game.CurrentLevel.name) + ".txt"), Hierarchy(Game.CurrentLevel.transform));
            return textures + " texture, " + models + " modelli";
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

        /// <summary>Percorsi di tutti i suoni e le musiche del gioco.</summary>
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

        /// <summary>Albero degli oggetti con i loro componenti.</summary>
        public static string Hierarchy(Transform root)
        {
            var text = new StringBuilder();
            void Walk(Transform t, int depth)
            {
                text.Append(' ', depth * 2).Append(t.gameObject.activeSelf ? "" : "(spento) ").Append(t.name);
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
