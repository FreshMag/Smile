using System.Collections.Generic;
using System.IO;
using I2.Loc;
using Newtonsoft.Json;

namespace Smile.API
{
    /// <summary>
    /// Testi tradotti. I file <c>assets/lang/&lt;codice&gt;.json</c> (it, en, fr...) vengono letti da soli;
    /// in alternativa si usa <see cref="Add"/>. Se manca la lingua del gioco si usa l'inglese, poi l'italiano.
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
                catch (JsonException e) { context.Log.Error("Traduzione illeggibile " + file + ": " + e.Message); }
            }
        }

        /// <summary>Codice della lingua scelta nel gioco, es. <c>it</c>.</summary>
        public static string Current
        {
            get
            {
                string code = Game.IsReady ? LocalizationManager.CurrentLanguageCode : null;
                return string.IsNullOrEmpty(code) ? "it" : code.Split('-')[0].ToLowerInvariant();
            }
        }

        /// <summary>Aggiunge testi per una lingua.</summary>
        public void Add(string language, IDictionary<string, string> texts)
        {
            if (!tables.TryGetValue(language, out var table)) tables[language] = table = new Dictionary<string, string>();
            foreach (var pair in texts) table[pair.Key] = pair.Value;
        }

        /// <summary>Testo nella lingua del gioco; se la chiave non esiste restituisce la chiave stessa.</summary>
        public string this[string key]
        {
            get
            {
                if (key == null) return "";
                foreach (var language in new[] { Current, "en", "it" })
                    if (tables.TryGetValue(language, out var table) && table.TryGetValue(key, out var text)) return text;
                return key;
            }
        }

        /// <summary>
        /// Cambia un testo del gioco. <paramref name="term"/> è la chiave interna, es. <c>ui_start</c>
        /// (l'elenco si ottiene con <c>DevTools</c>, vedi la guida).
        /// </summary>
        public void ReplaceGameText(string term, string text)
        {
            GameTexts.Set(context, term, text);
            context.OnUndo(() => GameTexts.Remove(context, term));
        }
    }

    /// <summary>Sostituzioni dei testi del gioco; se più mod cambiano lo stesso testo vince l'ultima caricata.</summary>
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

        /// <summary>Postfix di LocalizationManager.TryGetTranslation.</summary>
        internal static void AfterGetTranslation(string Term, ref string Translation, ref bool __result)
        {
            if (changes.Count == 0 || Term == null || !changes.TryGetValue(Term, out var list)) return;
            Translation = list[list.Count - 1].Value;
            __result = true;
        }
    }
}
