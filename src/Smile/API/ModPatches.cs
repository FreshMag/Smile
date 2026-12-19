using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Smile.API
{
    /// <summary>
    /// Modifica i metodi del gioco con Harmony. Ogni mod ha la propria istanza: alla disattivazione
    /// vengono tolte solo le sue patch.
    /// </summary>
    public sealed class ModPatches
    {
        private readonly ModContext context;
        private Harmony harmony;

        internal ModPatches(ModContext context) { this.context = context; }

        /// <summary>Istanza Harmony della mod, per gli usi avanzati.</summary>
        public Harmony Harmony
        {
            get
            {
                if (harmony == null)
                {
                    harmony = new Harmony("smile." + context.Manifest.Id);
                    context.OnUndo(() => { harmony.UnpatchSelf(); harmony = null; });
                }
                return harmony;
            }
        }

        /// <summary>Applica tutte le classi <c>[HarmonyPatch]</c> contenute nella DLL della mod.</summary>
        public void ApplyAll() => Harmony.PatchAll(context.Owner.Assembly);

        /// <summary>Applica una singola classe <c>[HarmonyPatch]</c>.</summary>
        public void Apply(Type patchClass) => Harmony.CreateClassProcessor(patchClass).Patch();

        /// <summary>Esegue un metodo della mod prima di quello del gioco. Se restituisce <c>false</c>, l'originale viene saltato.</summary>
        /// <param name="type">Classe del gioco.</param>
        /// <param name="method">Nome del metodo, anche privato (per le proprietà: <c>get_Nome</c>, <c>set_Nome</c>).</param>
        /// <param name="handler">Nome di un metodo statico della classe principale della mod, con i parametri
        /// nella convenzione Harmony: <c>__instance</c>, <c>ref __result</c>, nomi dei parametri originali...</param>
        /// <param name="arguments">Tipi dei parametri, se nel gioco ci sono più versioni del metodo.</param>
        /// <param name="handlerClass">Classe che contiene <paramref name="handler"/>, se non è quella principale.</param>
        public void Prefix(Type type, string method, string handler, Type[] arguments = null, Type handlerClass = null) =>
            Harmony.Patch(Find(type, method, arguments), prefix: Handler(handler, handlerClass));

        /// <summary>Esegue un metodo della mod dopo quello del gioco. Con <c>ref __result</c> si cambia il valore restituito.</summary>
        /// <example><code>
        /// Patches.Postfix(typeof(Player), "GetMoveSpeed", nameof(PiuVeloce));
        /// static void PiuVeloce(ref float __result) => __result *= 2f;
        /// </code></example>
        /// <inheritdoc cref="Prefix"/>
        public void Postfix(Type type, string method, string handler, Type[] arguments = null, Type handlerClass = null) =>
            Harmony.Patch(Find(type, method, arguments), postfix: Handler(handler, handlerClass));

        private HarmonyMethod Handler(string name, Type owner)
        {
            owner = owner ?? context.Owner.Instance.GetType();
            var found = AccessTools.DeclaredMethod(owner, name);
            if (found == null) throw new MissingMethodException(owner.Name + "." + name + " non esiste");
            if (!found.IsStatic) throw new ArgumentException(owner.Name + "." + name + " deve essere static per essere usato come patch");
            return new HarmonyMethod(found);
        }

        /// <summary>Cerca un metodo e, se non esiste, spiega quali nomi simili ci sono.</summary>
        internal static MethodInfo Find(Type type, string name, Type[] arguments)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            for (var t = type; t != null; t = t.BaseType)
            {
                var found = t.GetMethods(flags | BindingFlags.DeclaredOnly).Where(m => m.Name == name).ToList();
                if (arguments != null)
                    found = found.Where(m => m.GetParameters().Select(p => p.ParameterType).SequenceEqual(arguments)).ToList();
                if (found.Count == 1) return found[0];
                if (found.Count > 1)
                    throw new AmbiguousMatchException(type.Name + "." + name + " ha " + found.Count + " versioni: indica i tipi dei parametri");
            }
            var similar = new List<string>();
            foreach (var m in type.GetMethods(flags))
                if (m.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf(m.Name, StringComparison.OrdinalIgnoreCase) >= 0)
                    similar.Add(m.Name);
            throw new MissingMethodException(type.Name + "." + name + " non esiste."
                + (similar.Count > 0 ? " Nomi simili: " + string.Join(", ", similar.Distinct().Take(8)) : ""));
        }
    }
}
