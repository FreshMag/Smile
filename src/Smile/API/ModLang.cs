using System.Collections.Generic;
using System.IO;
using System.Linq;
using I2.Loc;
using Newtonsoft.Json;

namespace Smile.API
{
    /// <summary>
    /// Translated text. <c>assets/lang/&lt;code&gt;.json</c> files (en, fr, it...) are read automatically;
    /// <see cref="Add"/> is the alternative. If the game's language is missing, English is used, then any other.
    /// </summary>
    public sealed class ModLang
    {
        private readonly ModContext context;
        private readonly Dictionary<string, Dictionary<string, string>> tables = new Dictionary<string, Dictionary<string, string>>();

        internal ModLang(ModContext context)
        {
            this.context = context;
            string dir = Path.Combine(context.Folder, "assets", "lang");
            if (!Directory.Exists(dir)) return;
            foreach (var file in Directory.GetFiles(dir, "*.json"))
            {
                try { Add(Path.GetFileNameWithoutExtension(file), JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(file))); }
                catch (JsonException e) { context.Log.Error("Unreadable translation " + file + ": " + e.Message); }
            }
        }

        /// <summary>Code of the language chosen in the game, e.g. <c>en</c>.</summary>
        public static string Current
        {
            get
            {
                string code = Game.IsReady ? LocalizationManager.CurrentLanguageCode : null;
                return string.IsNullOrEmpty(code) ? "en" : code.Split('-')[0].ToLowerInvariant();
            }
        }

        /// <summary>Adds text for a language.</summary>
        public void Add(string language, IDictionary<string, string> texts)
        {
            if (!tables.TryGetValue(language, out var table)) tables[language] = table = new Dictionary<string, string>();
            foreach (var pair in texts) table[pair.Key] = pair.Value;
        }

        /// <summary>Text in the game's language; if the key doesn't exist, the key itself is returned.</summary>
        public string this[string key]
        {
            get
            {
                if (key == null) return "";
                foreach (var language in new[] { Current, "en" }.Concat(tables.Keys))
                    if (tables.TryGetValue(language, out var table) && table.TryGetValue(key, out var text)) return text;
                return key;
            }
        }

        /// <summary>
        /// Changes one of the game's texts. <paramref name="term"/> is the internal key, e.g. <c>ui_start</c>
        /// (<c>DevTools</c> exports the list, see the guide).
        /// </summary>
        public void ReplaceGameText(string term, string text)
        {
            GameTexts.Set(context, term, text);
            context.OnUndo(() => GameTexts.Remove(context, term));
        }
    }

    /// <summary>Replacements for the game's texts; if several mods change the same one, the last to load wins.</summary>
    internal static class GameTexts
    {
        private static readonly Dictionary<string, List<KeyValuePair<ModContext, string>>> changes =
            new Dictionary<string, List<KeyValuePair<ModContext, string>>>();

        public static void Set(ModContext owner, string term, string text)
        {
            if (!changes.TryGetValue(term, out var list)) changes[term] = list = new List<KeyValuePair<ModContext, string>>();
            list.RemoveAll(p => p.Key == owner);
            list.Add(new KeyValuePair<ModContext, string>(owner, text));
            RefreshScreen();
        }

        public static void Remove(ModContext owner, string term)
        {
            if (!changes.TryGetValue(term, out var list)) return;
            list.RemoveAll(p => p.Key == owner);
            if (list.Count == 0) changes.Remove(term);
            RefreshScreen();
        }

        private static void RefreshScreen() { if (Game.IsReady) LocalizationManager.LocalizeAll(true); }

        /// <summary>Postfix of LocalizationManager.TryGetTranslation.</summary>
        internal static void AfterGetTranslation(string Term, ref string Translation, ref bool __result)
        {
            if (changes.Count == 0 || Term == null || !changes.TryGetValue(Term, out var list)) return;
            Translation = list[list.Count - 1].Value;
            __result = true;
        }
    }
}
