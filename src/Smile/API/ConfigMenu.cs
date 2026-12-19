using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Smile.API
{
    /// <summary>Qualsiasi cosa si possa mettere in un <see cref="ConfigMenu"/>: impostazioni, sotto-menù, titoli, pulsanti...</summary>
    public abstract class ConfigItem
    {
        private Func<bool> condition;

        /// <summary>Testo mostrato, oppure chiave di traduzione di <see cref="ModLang"/>.</summary>
        public string Label { get; internal set; }
        /// <summary>Spiegazione sotto la voce (o chiave di traduzione).</summary>
        public string Description { get; internal set; }
        /// <summary>Se falso non compare mai nel menu. Per farla comparire solo a volte: <c>ShowIf</c>.</summary>
        public bool Visible { get; set; } = true;

        internal void SetCondition(Func<bool> value) => condition = value;

        /// <summary>Vero se la voce va mostrata adesso.</summary>
        internal virtual bool IsShown(ModContext context)
        {
            if (!Visible) return false;
            if (condition == null) return true;
            bool shown = true;
            // Viene ricontrollata di continuo: se sbaglia si abbandona, invece di ripetere l'errore a ogni fotogramma.
            if (!context.Run("ShowIf di " + Label, () => shown = condition())) condition = null;
            return shown;
        }
    }

    public static class ConfigItemExtensions
    {
        /// <summary>
        /// Mostra la voce solo quando la condizione è vera. La pagina si aggiorna da sola:
        /// <c>menu.Slider(...).ShowIf(() => attivo)</c>
        /// </summary>
        public static T ShowIf<T>(this T item, Func<bool> condition) where T : ConfigItem
        {
            item.SetCondition(condition);
            return item;
        }
    }

    internal sealed class ConfigSection : ConfigItem { }

    internal sealed class ConfigText : ConfigItem
    {
        private Func<string> text;
        private string last = "";
        public ConfigText(Func<string> text) { this.text = text; Label = "testo"; }

        public string Read(ModContext context)
        {
            if (text != null && !context.Run("testo di una pagina", () => last = context.Lang[text()])) text = null;
            return last;
        }
    }

    internal sealed class ConfigButton : ConfigItem
    {
        public string Text;
        public Action Clicked;
    }

    internal sealed class ConfigKey : ConfigItem
    {
        public KeyBind Bind;
    }

    /// <summary>
    /// Una pagina di impostazioni della mod. <see cref="ModBase.Config"/> è la prima; con <see cref="Menu"/> si aggiungono
    /// sotto-menù, a qualsiasi profondità. Le voci compaiono nell'ordine in cui sono definite.
    /// </summary>
    /// <example><code>
    /// var nemici = Config.Menu("Nemici", "Quanti e quanto forti");
    /// quanti = nemici.Number("nemici.quanti", 3, 1, 10, "Quanti");
    /// var boss = nemici.Menu("Boss");
    /// attivo = boss.Toggle("boss.attivo", true, "Compare");
    /// vita = boss.Slider("boss.vita", 2f, 1f, 5f, 0.5f, "Vita").ShowIf(() => attivo);
    /// </code></example>
    public class ConfigMenu : ConfigItem
    {
        private readonly ModConfig root;
        private readonly List<ConfigItem> items = new List<ConfigItem>();

        internal ConfigMenu(ModConfig root, ConfigMenu parent, string label, string description)
        {
            this.root = root ?? (ModConfig)this;
            Parent = parent;
            Label = label;
            Description = description;
        }

        /// <summary>Menu che contiene questo; null per <see cref="ModBase.Config"/>.</summary>
        public ConfigMenu Parent { get; }
        /// <summary>Contenuto, nell'ordine in cui si vede.</summary>
        public IReadOnlyList<ConfigItem> Items => items;
        internal ModConfig Root => root;

        // ---- Organizzazione ----

        /// <summary>Sotto-menù: una riga che apre un'altra pagina. Scompare da solo se non ha niente da mostrare.</summary>
        public ConfigMenu Menu(string label, string description = null) => Put(new ConfigMenu(root, this, label, description));

        /// <summary>Titolo con linea sopra le voci che seguono. Scompare se sono tutte nascoste.</summary>
        public ConfigItem Section(string label) => Put(new ConfigSection { Label = label });

        /// <summary>Testo su tutta la larghezza.</summary>
        public ConfigItem Text(string text) => Put(new ConfigText(() => text));

        /// <summary>Testo che cambia mentre la pagina è aperta, es. un record. Viene riletto a ogni fotogramma.</summary>
        public ConfigItem Text(Func<string> text) => Put(new ConfigText(text ?? throw new ArgumentNullException(nameof(text))));

        /// <summary>Riga con un pulsante, per esempio "Azzera i punteggi".</summary>
        /// <param name="label">Testo a sinistra.</param>
        /// <param name="text">Scritta sul pulsante.</param>
        public ConfigItem Button(string label, string text, Action clicked, string description = null) =>
            Put(new ConfigButton { Label = label, Text = text, Clicked = clicked, Description = description });

        /// <summary>Mette qui un tasto creato con <see cref="ModKeys.Add"/>, invece che in fondo alla pagina della mod.</summary>
        public ConfigItem Key(KeyBind bind)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            if (bind.InMenu) throw new ArgumentException("Il tasto \"" + bind.Id + "\" è già in un menu");
            bind.InMenu = true;
            return Put(new ConfigKey { Label = bind.Label, Bind = bind });
        }

        // ---- Impostazioni. "key" è il nome in config.json: unico in tutta la mod, anche tra menu diversi ----

        /// <summary>Sì/No.</summary>
        /// <param name="key">Nome in <c>config.json</c>: deve essere unico in tutta la mod, anche tra menu diversi.</param>
        public ConfigEntry<bool> Toggle(string key, bool initial, string label, string description = null) =>
            Entry(new ConfigEntry<bool>(root, key, initial, label, description,
                new[] { false, true }, v => v ? Texts.Yes : Texts.No) { IsToggle = true });

        /// <summary>Numero con decimali, scelto a passi.</summary>
        /// <param name="format">Formato .NET, es. <c>0.0</c>, <c>0%</c>, <c>x0.00</c> (le lettere fisse vanno tra apici: <c>'x'0.00</c>).</param>
        public ConfigEntry<float> Slider(string key, float initial, float min, float max, float step, string label,
            string description = null, string format = "0.##")
        {
            int count = (int)Math.Round((max - min) / step) + 1;
            if (step <= 0 || count < 2 || count > 1000) throw new ArgumentException("Intervallo non valido per " + key);
            var steps = Enumerable.Range(0, count).Select(i => (float)Math.Round(min + i * (double)step, 5)).ToArray();
            return Entry(new ConfigEntry<float>(root, key, initial, label, description, steps,
                v => v.ToString(format, CultureInfo.CurrentCulture), v => Nearest(steps, v)));
        }

        /// <summary>Numero intero.</summary>
        public ConfigEntry<int> Number(string key, int initial, int min, int max, string label, string description = null, int step = 1)
        {
            if (step <= 0 || max <= min) throw new ArgumentException("Intervallo non valido per " + key);
            var steps = Enumerable.Range(0, (max - min) / step + 1).Select(i => min + i * step).ToArray();
            var asFloat = steps.Select(s => (float)s).ToArray();
            return Entry(new ConfigEntry<int>(root, key, initial, label, description, steps,
                v => v.ToString(), v => Nearest(asFloat, v)));
        }

        /// <summary>Scelta tra i valori di un enum.</summary>
        /// <param name="names">Nomi da mostrare, nell'ordine dei valori; se manca si usano quelli dell'enum.</param>
        public ConfigEntry<T> Choice<T>(string key, T initial, string label, string description = null, params string[] names) where T : struct, Enum
        {
            var values = (T[])Enum.GetValues(typeof(T));
            return Entry(new ConfigEntry<T>(root, key, initial, label, description, values, v =>
            {
                int i = Array.IndexOf(values, v);
                return names != null && i >= 0 && i < names.Length ? root.Context.Lang[names[i]] : v.ToString();
            }));
        }

        /// <summary>Scelta tra testi.</summary>
        public ConfigEntry<string> Choice(string key, string initial, string[] options, string label, string description = null) =>
            Entry(new ConfigEntry<string>(root, key, initial, label, description, options, v => root.Context.Lang[v]));

        /// <summary>Riporta ai valori iniziali ciò che si vede in questo menu e nei suoi sotto-menù, tasti compresi.</summary>
        public void ResetAll()
        {
            foreach (var item in items)
            {
                if (!item.Visible) continue;
                if (item is ConfigEntry entry) entry.Reset();
                else if (item is ConfigKey key) key.Bind.Reset();
                else if (item is ConfigMenu menu) menu.ResetAll();
            }
        }

        // ---- Uso interno ----

        private T Put<T>(T item) where T : ConfigItem
        {
            items.Add(item);
            return item;
        }

        private ConfigEntry<T> Entry<T>(ConfigEntry<T> entry) => Put(root.Register(entry));

        /// <summary>Le voci da mostrare adesso, senza i titoli rimasti vuoti.</summary>
        internal List<ConfigItem> Shown(ModContext context)
        {
            var shown = new List<ConfigItem>();
            ConfigItem section = null;
            foreach (var item in items)
            {
                if (item is ConfigSection) { section = item.IsShown(context) ? item : null; continue; }
                if (!item.IsShown(context)) continue;
                if (section != null) { shown.Add(section); section = null; }
                shown.Add(item);
            }
            return shown;
        }

        internal override bool IsShown(ModContext context) => base.IsShown(context) && Shown(context).Count > 0;

        /// <summary>Vero se contiene, anche più in basso, qualcosa da riportare al valore iniziale.</summary>
        internal bool CanReset => items.Any(i => i.Visible && (i is ConfigEntry || i is ConfigKey || i is ConfigMenu m && m.CanReset));

        private static int Nearest(float[] steps, float value)
        {
            int best = 0;
            for (int i = 1; i < steps.Length; i++)
                if (Math.Abs(steps[i] - value) < Math.Abs(steps[best] - value)) best = i;
            return best;
        }
    }
}
