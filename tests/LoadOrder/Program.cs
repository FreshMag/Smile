using System;
using System.IO;
using System.Linq;
using Smile;

/// <summary>Verifica l'ordine di caricamento e la lettura di mod.json senza avviare il gioco.</summary>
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
        Console.WriteLine("FALLITO " + what + "\n  atteso:   " + expected + "\n  ottenuto: " + actual);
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
        catch (InvalidDataException) { return "rifiutato"; }
        finally { File.Delete(path); }
    }

    private static int Main()
    {
        Order("ordine dell'utente", "c a b", M("c"), M("a"), M("b"));
        Order("dipendenza prima", "b a", M("a", deps: "b"), M("b"));
        Order("catena di dipendenze", "c b a", M("a", deps: "b"), M("b", deps: "c"), M("c"));
        Order("versione sufficiente", "b a", M("a", deps: "b>=1.2"), M("b", "1.10.0"));
        Order("versione insufficiente", "b !a(richiede b 2.0 o successiva)", M("a", deps: "b>=2.0"), M("b", "1.9"));
        Order("dipendenza assente", "c !a(manca la mod b)", M("a", deps: "b"), M("c"));
        Order("dipendenza spenta", "!a(attiva prima b)", new[] { M("a", deps: "b") }, new[] { M("a", deps: "b"), M("b") });
        Order("blocco a catena", "!a(b è bloccata) !b(manca la mod x)", M("a", deps: "b"), M("b", deps: "x"));
        Order("dipendenze circolari", "c !a(dipendenze circolari) !b(dipendenze circolari)", M("a", deps: "b"), M("b", deps: "a"), M("c"));
        Order("loadAfter", "b a", M("a", after: "b"), M("b"));
        Order("loadAfter di una mod assente", "a", M("a", after: "x"));
        Order("loadBefore", "b a", M("a"), M("b", before: "a"));
        Order("loadAfter in ciclo: si ignora", "a b", M("a", after: "b"), M("b", after: "a"));
        Order("incompatibili: resta la prima", "a !b(incompatibile con a)", M("a"), M("b", bad: "a"));
        Order("loader troppo vecchio", "!a(richiede Smile 9.0)", M("a", loader: "9.0"));

        Check("manifest valido", "prova.uno", Manifest("{\"id\":\"prova.uno\"}"));
        Check("id mancante", "rifiutato", Manifest("{\"name\":\"x\"}"));
        Check("id con maiuscole", "rifiutato", Manifest("{\"id\":\"Prova\"}"));
        Check("json rotto", "rifiutato", Manifest("{ rotto"));
        Check("formato futuro", "rifiutato", Manifest("{\"id\":\"prova\",\"format\":2}"));
        Check("dll fuori cartella", "rifiutato", Manifest("{\"id\":\"prova\",\"assembly\":\"../x.dll\"}"));

        Console.WriteLine(passed + " riusciti, " + failed + " falliti");
        return failed == 0 ? 0 : 1;
    }
}
