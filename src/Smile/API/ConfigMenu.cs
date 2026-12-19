using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Smile.API
{
    /// <summary>Anything that can go in a <see cref="ConfigMenu"/>: settings, submenus, headings, buttons...</summary>
    public abstract class ConfigItem
    {
        private Func<bool> condition;

        /// <summary>Text shown, or a translation key of <see cref="ModLang"/>.</summary>
        public string Label { get; internal set; }
        /// <summary>Explanation below the item (or translation key).</summary>
        public string Description { get; internal set; }
        /// <summary>If false, it never appears in the menu. To show it only at times: <c>ShowIf</c>.</summary>
        public bool Visible { get; set; } = true;

        internal void SetCondition(Func<bool> value) => condition = value;

        /// <summary>True if the item should be shown now.</summary>
        internal virtual bool IsShown(ModContext context)
        {
            if (!Visible) return false;
            if (condition == null) return true;
            bool shown = true;
            // It is checked continuously: if it fails it is dropped, rather than repeating the error on every frame.
            if (!context.Run("ShowIf of " + Label, () => shown = condition())) condition = null;
            return shown;
        }
    }

    public static class ConfigItemExtensions
    {
        /// <summary>
        /// Shows the item only while the condition is true. The page updates by itself:
        /// <c>menu.Slider(...).ShowIf(() => enabled)</c>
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
        public ConfigText(Func<string> text) { this.text = text; Label = "text"; }

        public string Read(ModContext context)
        {
            if (text != null && !context.Run("page text", () => last = context.Lang[text()])) text = null;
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
    /// A page of mod settings. <see cref="ModBase.Config"/> is the first one; <see cref="Menu"/> adds
    /// submenus, at any depth. Items appear in the order they are defined.
    /// </summary>
    /// <example><code>
    /// var enemies = Config.Menu("Enemies", "How many and how strong");
    /// count = enemies.Number("enemies.count", 3, 1, 10, "How many");
    /// var boss = enemies.Menu("Boss");
    /// bossOn = boss.Toggle("boss.on", true, "Appears");
    /// health = boss.Slider("boss.health", 2f, 1f, 5f, 0.5f, "Health").ShowIf(() => bossOn);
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

        /// <summary>Menu that contains this one; null for <see cref="ModBase.Config"/>.</summary>
        public ConfigMenu Parent { get; }
        /// <summary>Contents, in the order they are shown.</summary>
        public IReadOnlyList<ConfigItem> Items => items;
        internal ModConfig Root => root;

        // ---- Layout ----

        /// <summary>Submenu: a row that opens another page. It disappears by itself when it has nothing to show.</summary>
        public ConfigMenu Menu(string label, string description = null) => Put(new ConfigMenu(root, this, label, description));

        /// <summary>Heading with a line above the items that follow. It disappears when they are all hidden.</summary>
        public ConfigItem Section(string label) => Put(new ConfigSection { Label = label });

        /// <summary>Full-width text.</summary>
        public ConfigItem Text(string text) => Put(new ConfigText(() => text));

        /// <summary>Text that changes while the page is open, e.g. a record. It is read again on every frame.</summary>
        public ConfigItem Text(Func<string> text) => Put(new ConfigText(text ?? throw new ArgumentNullException(nameof(text))));

        /// <summary>Row with a button, for example "Clear the scores".</summary>
        /// <param name="label">Text on the left.</param>
        /// <param name="text">Text on the button.</param>
        public ConfigItem Button(string label, string text, Action clicked, string description = null) =>
            Put(new ConfigButton { Label = label, Text = text, Clicked = clicked, Description = description });

        /// <summary>Places here a key created with <see cref="ModKeys.Add"/>, instead of at the bottom of the mod's page.</summary>
        public ConfigItem Key(KeyBind bind)
        {
            if (bind == null) throw new ArgumentNullException(nameof(bind));
            if (bind.InMenu) throw new ArgumentException("Key \"" + bind.Id + "\" is already in a menu");
            bind.InMenu = true;
            return Put(new ConfigKey { Label = bind.Label, Bind = bind });
        }

        // ---- Settings. "key" is the name in config.json: unique in the whole mod, across menus too ----

        /// <summary>Yes/No.</summary>
        /// <param name="key">Name in <c>config.json</c>: must be unique in the whole mod, across menus too.</param>
        public ConfigEntry<bool> Toggle(string key, bool initial, string label, string description = null) =>
            Entry(new ConfigEntry<bool>(root, key, initial, label, description,
                new[] { false, true }, v => v ? Texts.Yes : Texts.No) { IsToggle = true });

        /// <summary>Decimal number, chosen in steps.</summary>
        /// <param name="format">.NET format, e.g. <c>0.0</c>, <c>0%</c>, <c>x0.00</c> (put literal letters in quotes: <c>'x'0.00</c>).</param>
        public ConfigEntry<float> Slider(string key, float initial, float min, float max, float step, string label,
            string description = null, string format = "0.##")
        {
            int count = (int)Math.Round((max - min) / step) + 1;
            if (step <= 0 || count < 2 || count > 1000) throw new ArgumentException("Invalid range for " + key);
            var steps = Enumerable.Range(0, count).Select(i => (float)Math.Round(min + i * (double)step, 5)).ToArray();
            return Entry(new ConfigEntry<float>(root, key, initial, label, description, steps,
                v => v.ToString(format, CultureInfo.InvariantCulture), v => Nearest(steps, v)));
        }

        /// <summary>Whole number.</summary>
        public ConfigEntry<int> Number(string key, int initial, int min, int max, string label, string description = null, int step = 1)
        {
            if (step <= 0 || max <= min) throw new ArgumentException("Invalid range for " + key);
            var steps = Enumerable.Range(0, (max - min) / step + 1).Select(i => min + i * step).ToArray();
            var asFloat = steps.Select(s => (float)s).ToArray();
            return Entry(new ConfigEntry<int>(root, key, initial, label, description, steps,
                v => v.ToString(), v => Nearest(asFloat, v)));
        }

        /// <summary>Choice between the values of an enum.</summary>
        /// <param name="names">Names to show, in the order of the values; without them, the enum's own names are used.</param>
        public ConfigEntry<T> Choice<T>(string key, T initial, string label, string description = null, params string[] names) where T : struct, Enum
        {
            var values = (T[])Enum.GetValues(typeof(T));
            return Entry(new ConfigEntry<T>(root, key, initial, label, description, values, v =>
            {
                int i = Array.IndexOf(values, v);
                return names != null && i >= 0 && i < names.Length ? root.Context.Lang[names[i]] : v.ToString();
            }));
        }

        /// <summary>Choice between texts.</summary>
        public ConfigEntry<string> Choice(string key, string initial, string[] options, string label, string description = null) =>
            Entry(new ConfigEntry<string>(root, key, initial, label, description, options, v => root.Context.Lang[v]));

        /// <summary>Restores the defaults of what is shown in this menu and its submenus, keys included.</summary>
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

        // ---- Internal use ----

        private T Put<T>(T item) where T : ConfigItem
        {
            items.Add(item);
            return item;
        }

        private ConfigEntry<T> Entry<T>(ConfigEntry<T> entry) => Put(root.Register(entry));

        /// <summary>The items to show now, without headings that were left empty.</summary>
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

        /// <summary>True if it contains, at any depth, something that can be restored to its default.</summary>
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
