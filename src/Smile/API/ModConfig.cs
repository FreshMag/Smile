using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Smile.API
{
    /// <summary>
    /// Impostazioni della mod. Si definiscono in <see cref="ModBase.OnLoad"/>; Smile le salva in
    /// <c>config.json</c> e crea da solo la pagina nel menu Mods. Con <see cref="ConfigMenu.Menu"/> si dividono in sotto-menù.
    /// </summary>
    public sealed class ModConfig : ConfigMenu
    {
        internal readonly ModContext Context;
        private readonly string path;
        private readonly JObject stored;
        private readonly List<ConfigEntry> entries = new List<ConfigEntry>();

        internal ModConfig(ModContext context) : base(null, null, context.Manifest.Name, null)
        {
            Context = context;
            path = Path.Combine(context.Folder, "config.json");
            stored = new JObject();
            if (!File.Exists(path)) return;
            try { stored = JObject.Parse(File.ReadAllText(path)); }
            catch (JsonException e) { context.Log.Warn("config.json illeggibile, uso i valori iniziali: " + e.Message); }
        }

        /// <summary>Tutte le impostazioni, anche quelle dei sotto-menù, nell'ordine in cui sono state definite.</summary>
        public IReadOnlyList<ConfigEntry> Entries => entries;

        /// <summary>Valore salvato ma non mostrato nel menu: punteggi, sblocchi, qualsiasi oggetto serializzabile in JSON.</summary>
        public ConfigEntry<T> Hidden<T>(string key, T initial) =>
            Register(new ConfigEntry<T>(this, key, initial, key, null, new T[0], v => Convert.ToString(v)) { Visible = false });

        internal ConfigEntry<T> Register<T>(ConfigEntry<T> entry)
        {
            if (entries.Any(e => e.Key == entry.Key)) throw new ArgumentException("Impostazione già definita: " + entry.Key);
            if (stored.TryGetValue(entry.Key, out var token))
            {
                try { entry.Load(token.ToObject<T>(Serializer)); }
                catch (Exception e) when (e is JsonException || e is FormatException || e is ArgumentException || e is InvalidCastException || e is OverflowException)
                {
                    Context.Log.Warn("Valore non valido per \"" + entry.Key + "\", uso quello iniziale");
                }
            }
            entries.Add(entry);
            return entry;
        }

        internal void OnChanged(ConfigEntry entry, Action notify)
        {
            stored[entry.Key] = entry.ToToken();
            Save();
            Context.Run("modifica di " + entry.Key, notify);
        }

        /// <summary>Salva subito. Serve solo dopo aver modificato dall'interno un oggetto di <see cref="Hidden{T}"/>.</summary>
        public void Save()
        {
            foreach (var e in entries) stored[e.Key] = e.ToToken();
            try { SafeFile.WriteAllText(path, stored.ToString(Formatting.Indented)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Context.Log.Error("Impossibile salvare config.json: " + e.Message);
            }
        }

        /// <summary>Gli enum sono scritti per nome, così il file resta leggibile.</summary>
        internal static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            Converters = { new Newtonsoft.Json.Converters.StringEnumConverter() }
        });
    }

    /// <summary>Impostazione senza tipo, usata dalle pagine del menu.</summary>
    public abstract class ConfigEntry : ConfigItem
    {
        public string Key { get; protected set; }
        internal bool IsToggle;

        internal abstract int OptionCount { get; }
        internal abstract int OptionIndex { get; set; }
        internal abstract string OptionText(int index);
        internal abstract JToken ToToken();
        /// <summary>Torna al valore iniziale.</summary>
        public abstract void Reset();
    }

    /// <summary>Impostazione di una mod. Si usa come se fosse il valore: <c>if (attivo) ...</c></summary>
    public sealed class ConfigEntry<T> : ConfigEntry
    {
        private readonly ModConfig owner;
        private readonly T[] options;
        private readonly Func<T, string> format;
        private readonly Func<T, int> indexOf;
        private T value;

        internal ConfigEntry(ModConfig owner, string key, T initial, string label, string description, T[] options,
            Func<T, string> format, Func<T, int> indexOf = null)
        {
            this.owner = owner;
            this.options = options;
            this.format = format;
            this.indexOf = indexOf ?? (v => Math.Max(0, Array.IndexOf(options, v)));
            Key = key;
            Label = label ?? key;
            Description = description;
            Initial = value = initial;
        }

        public T Initial { get; }

        /// <summary>Chiamato dopo ogni modifica, con il nuovo valore.</summary>
        public event Action<T> Changed;

        public T Value
        {
            get => value;
            set
            {
                if (EqualityComparer<T>.Default.Equals(this.value, value)) return;
                this.value = value;
                owner.OnChanged(this, () => Changed?.Invoke(value));
            }
        }

        internal void Load(T stored) { if (stored != null) value = stored; }
        internal override int OptionCount => options.Length;
        internal override int OptionIndex { get => indexOf(value); set => Value = options[value]; }
        internal override string OptionText(int index) => format(options[index]);
        internal override JToken ToToken() => value == null ? JValue.CreateNull() : JToken.FromObject(value, ModConfig.Serializer);
        public override void Reset() => Value = Initial;

        public static implicit operator T(ConfigEntry<T> entry) => entry.value;
        public override string ToString() => format(value);
    }
}
