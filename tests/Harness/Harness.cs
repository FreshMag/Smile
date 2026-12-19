using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace FuHarness
{
    /// <summary>
    /// Solo per i collaudi, mai distribuito. Attivo soltanto se SMILE_HARNESS indica una cartella:
    /// lì finiscono i salvataggi di prova e da lì vengono letti gli script da eseguire nel gioco.
    /// Protocollo: "run.txt" contiene il percorso di una DLL; il metodo statico Script.Run(string) può
    /// restituire una stringa o un IEnumerator. L'esito va in "result.txt".
    /// </summary>
    [BepInPlugin("smile.harness", "FuHarness", "1.0.0")]
    public sealed class Harness : BaseUnityPlugin
    {
        public static string Dir;
        public static StringBuilder Out = new StringBuilder();

        private void Awake()
        {
            Dir = Environment.GetEnvironmentVariable("SMILE_HARNESS");
            if (string.IsNullOrEmpty(Dir)) { enabled = false; return; }
            Directory.CreateDirectory(Dir);
            var h = new Harmony("smile.harness");
            foreach (var t in new[] { typeof(PlatformData), typeof(PCPlatformData) })
            {
                var m = AccessTools.DeclaredMethod(t, "GetPath");
                if (m != null) h.Patch(m, new HarmonyMethod(typeof(Harness), nameof(SandboxPath)));
            }
            foreach (var m in typeof(AchievementManager).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                if (m.ReturnType == typeof(void) && !m.IsGenericMethod) h.Patch(m, new HarmonyMethod(typeof(Harness), nameof(Skip)));
            var go = new GameObject("FuHarness") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
            Application.runInBackground = true;
            Logger.LogInfo("Collaudo attivo, salvataggi in " + Dir);
        }

        private static bool SandboxPath(string filename, ref string __result) { __result = Path.Combine(Dir, filename); return false; }
        private static bool Skip() => false;
    }

    internal sealed class Runner : MonoBehaviour
    {
        private bool busy;

        private void Update()
        {
            Application.runInBackground = true;
            string run = Path.Combine(Harness.Dir, "run.txt");
            if (busy || !File.Exists(run)) return;
            string[] lines;
            try { lines = File.ReadAllLines(run); File.Delete(run); } catch (IOException) { return; }
            if (lines.Length == 0) return;
            busy = true;
            StartCoroutine(Execute(lines[0], lines.Length > 1 ? lines[1] : ""));
        }

        private IEnumerator Execute(string dll, string arg)
        {
            Harness.Out.Length = 0;
            while (!Singleton<UIManager>.InstanceExists || !Singleton<GameManager>.InstanceExists) yield return null;
            object result = null;
            try
            {
                var asm = Assembly.Load(File.ReadAllBytes(dll));
                var method = asm.GetTypes().First(t => t.Name == "Script").GetMethod("Run", BindingFlags.Static | BindingFlags.Public);
                result = method.Invoke(null, new object[] { arg });
            }
            catch (Exception e) { Harness.Out.AppendLine("ECCEZIONE: " + e); }
            if (result is IEnumerator it)
            {
                var stack = new Stack<IEnumerator>();
                stack.Push(it);
                while (stack.Count > 0)
                {
                    object current;
                    try
                    {
                        if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                        current = stack.Peek().Current;
                    }
                    catch (Exception e) { Harness.Out.AppendLine("ECCEZIONE: " + e); break; }
                    if (current is IEnumerator inner && !(current is CustomYieldInstruction)) { stack.Push(inner); continue; }
                    yield return current;
                }
            }
            else if (result != null) Harness.Out.AppendLine(result.ToString());
            string path = Path.Combine(Harness.Dir, "result.txt");
            File.WriteAllText(path + ".tmp", Harness.Out.ToString());
            if (File.Exists(path)) File.Delete(path);
            File.Move(path + ".tmp", path);
            busy = false;
        }
    }
}
