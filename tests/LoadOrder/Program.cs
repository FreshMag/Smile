using System;
using System.IO;
using System.Linq;
using Smile;

/// <summary>Checks the load order and the parsing of mod.json without starting the game.</summary>
internal static class Program
{
    private static int failed, passed;

    private static ModManifest M(string id, string version = "1.0.0", string deps = "", string after = "", string before = "", string bad = "", string loader = null)
    {
        string[] Split(string s) => s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return new ModManifest { Id = id, Name = id, Version = version, Dependencies = Split(deps), LoadAfter = Split(after), LoadBefore = Split(before), Incompatible = Split(bad), MinSmileVersion = loader };
    }

    private static void Check(string what, string expected, string actual)
    {
        if (expected == actual) { passed++; return; }
        failed++;
        Console.WriteLine("FAILED " + what + "\n  expected: " + expected + "\n  actual:   " + actual);
    }

    private static void Order(string what, string expected, params ModManifest[] mods) => Order(what, expected, mods, mods);

    private static void Order(string what, string expected, ModManifest[] enabled, ModManifest[] installed)
    {
        var r = LoadOrder.Resolve(enabled, installed, "1.0.0");
        string blocked = string.Join(" ", r.Blocked.OrderBy(b => b.Key, StringComparer.Ordinal).Select(b => "!" + b.Key + "(" + b.Value + ")"));
        Check(what, expected, (string.Join(" ", r.Order.Select(m => m.Id)) + " " + blocked).Trim());
    }

    private static string Manifest(string json)
    {
        string path = Path.GetTempFileName();
        try { File.WriteAllText(path, json); return ModManifest.Load(path).Id; }
        catch (InvalidDataException) { return "rejected"; }
        finally { File.Delete(path); }
    }

    private static int Main()
    {
        Order("user's order", "c a b", M("c"), M("a"), M("b"));
        Order("dependency first", "b a", M("a", deps: "b"), M("b"));
        Order("chain of dependencies", "c b a", M("a", deps: "b"), M("b", deps: "c"), M("c"));
        Order("sufficient version", "b a", M("a", deps: "b>=1.2"), M("b", "1.10.0"));
        Order("insufficient version", "b !a(requires b 2.0 or later)", M("a", deps: "b>=2.0"), M("b", "1.9"));
        Order("missing dependency", "c !a(missing mod b)", M("a", deps: "b"), M("c"));
        Order("disabled dependency", "!a(turn on first: b)", new[] { M("a", deps: "b") }, new[] { M("a", deps: "b"), M("b") });
        Order("chain of blocked mods", "!a(b is blocked) !b(missing mod x)", M("a", deps: "b"), M("b", deps: "x"));
        Order("circular dependencies", "c !a(circular dependencies) !b(circular dependencies)", M("a", deps: "b"), M("b", deps: "a"), M("c"));
        Order("loadAfter", "b a", M("a", after: "b"), M("b"));
        Order("loadAfter a missing mod", "a", M("a", after: "x"));
        Order("loadBefore", "b a", M("a"), M("b", before: "a"));
        Order("circular loadAfter is ignored", "a b", M("a", after: "b"), M("b", after: "a"));
        Order("incompatible: the first one stays", "a !b(incompatible with a)", M("a"), M("b", bad: "a"));
        Order("loader too old", "!a(requires Smile 9.0)", M("a", loader: "9.0"));

        Check("valid manifest", "trial.one", Manifest("{\"id\":\"trial.one\"}"));
        Check("missing id", "rejected", Manifest("{\"name\":\"x\"}"));
        Check("id with capitals", "rejected", Manifest("{\"id\":\"Trial\"}"));
        Check("broken json", "rejected", Manifest("{ broken"));
        Check("future format", "rejected", Manifest("{\"id\":\"trial\",\"format\":2}"));
        Check("dll outside the folder", "rejected", Manifest("{\"id\":\"trial\",\"assembly\":\"../x.dll\"}"));

        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
