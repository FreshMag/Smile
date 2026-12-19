using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Smile.API
{
    /// <summary>
    /// Changes game methods with Harmony. Every mod has its own instance: turning the mod off
    /// removes only its own patches.
    /// </summary>
    public sealed class ModPatches
    {
        private readonly ModContext context;
        private Harmony harmony;

        internal ModPatches(ModContext context) { this.context = context; }

        /// <summary>The mod's Harmony instance, for advanced uses.</summary>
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

        /// <summary>Applies every <c>[HarmonyPatch]</c> class in the mod's DLL.</summary>
        public void ApplyAll() => Harmony.PatchAll(context.Owner.Assembly);

        /// <summary>Applies a single <c>[HarmonyPatch]</c> class.</summary>
        public void Apply(Type patchClass) => Harmony.CreateClassProcessor(patchClass).Patch();

        /// <summary>Runs a mod method before the game's one. If it returns <c>false</c>, the original is skipped.</summary>
        /// <param name="type">Game class.</param>
        /// <param name="method">Method name, private ones included (for properties: <c>get_Name</c>, <c>set_Name</c>).</param>
        /// <param name="handler">Name of a static method in the mod's main class, with parameters that follow
        /// the Harmony convention: <c>__instance</c>, <c>ref __result</c>, original parameter names...</param>
        /// <param name="arguments">Parameter types, when the game has several overloads of the method.</param>
        /// <param name="handlerClass">Class that contains <paramref name="handler"/>, if it isn't the main one.</param>
        public void Prefix(Type type, string method, string handler, Type[] arguments = null, Type handlerClass = null) =>
            Harmony.Patch(Find(type, method, arguments), prefix: Handler(handler, handlerClass));

        /// <summary>Runs a mod method after the game's one. Use <c>ref __result</c> to change the returned value.</summary>
        /// <example><code>
        /// Patches.Postfix(typeof(Player), "GetMoveSpeed", nameof(Faster));
        /// static void Faster(ref float __result) => __result *= 2f;
        /// </code></example>
        /// <inheritdoc cref="Prefix"/>
        public void Postfix(Type type, string method, string handler, Type[] arguments = null, Type handlerClass = null) =>
            Harmony.Patch(Find(type, method, arguments), postfix: Handler(handler, handlerClass));

        private HarmonyMethod Handler(string name, Type owner)
        {
            owner = owner ?? context.Owner.Instance.GetType();
            var found = AccessTools.DeclaredMethod(owner, name);
            if (found == null) throw new MissingMethodException(owner.Name + "." + name + " does not exist");
            if (!found.IsStatic) throw new ArgumentException(owner.Name + "." + name + " must be static to be used as a patch");
            return new HarmonyMethod(found);
        }

        /// <summary>Looks a method up and, if it doesn't exist, says which similar names do.</summary>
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
                    throw new AmbiguousMatchException(type.Name + "." + name + " has " + found.Count + " overloads: specify the parameter types");
            }
            var similar = new List<string>();
            foreach (var m in type.GetMethods(flags))
                if (m.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf(m.Name, StringComparison.OrdinalIgnoreCase) >= 0)
                    similar.Add(m.Name);
            throw new MissingMethodException(type.Name + "." + name + " does not exist."
                + (similar.Count > 0 ? " Similar names: " + string.Join(", ", similar.Distinct().Take(8)) : ""));
        }
    }
}
