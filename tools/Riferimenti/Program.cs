using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

/// <summary>
/// Ricava dalle librerie del gioco i riferimenti minimi per compilare Smile dove il gioco non c'è (GitHub Actions).
/// Restano solo i nomi e le firme che Smile e le sue mod usano: niente codice, risorse o altri membri del gioco.
/// Uso: Riferimenti &lt;cartella Managed del gioco&gt; &lt;cartella core di BepInEx&gt; &lt;cartella di uscita&gt; &lt;dll compilate…&gt;
/// </summary>
internal static class Program
{
    private static readonly string[] KeptAttributes =
    {
        "System.Runtime.CompilerServices.ExtensionAttribute", "System.ParamArrayAttribute", "System.FlagsAttribute",
        "System.Reflection.DefaultMemberAttribute", "System.AttributeUsageAttribute", "System.Runtime.CompilerServices.IsReadOnlyAttribute"
    };

    private static string managed;
    private static readonly HashSet<TypeDefinition> types = new HashSet<TypeDefinition>();
    private static readonly HashSet<IMemberDefinition> members = new HashSet<IMemberDefinition>();

    private static int Main(string[] args)
    {
        if (args.Length < 4) { Console.Error.WriteLine("Uso: Riferimenti <Managed> <BepInEx\\core> <uscita> <dll...>"); return 2; }
        managed = Path.GetFullPath(args[0]);
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managed);
        resolver.AddSearchDirectory(args[1]);
        string output = args[2];
        var inputs = args.Skip(3).ToList();
        foreach (var dir in inputs.Select(Path.GetDirectoryName).Distinct()) resolver.AddSearchDirectory(dir);
        var reading = new ReaderParameters { AssemblyResolver = resolver };

        foreach (var dll in inputs) ReadUses(AssemblyDefinition.ReadAssembly(dll, reading).MainModule);

        Directory.CreateDirectory(output);
        foreach (var old in Directory.GetFiles(output, "*.dll")) File.Delete(old);
        var list = new StringBuilder("Nomi contenuti nei file di riferimento. Generato da «smile riferimenti»: non modificare a mano.\n");
        var modules = types.Select(t => t.Module).Distinct().ToList();
        // UnityEngine.dll non contiene tipi: inoltra ai suoi moduli. Lo usano BepInEx e altre librerie del gioco.
        modules.Add(resolver.Resolve(new AssemblyNameReference("UnityEngine", null)).MainModule);
        foreach (var module in modules.OrderBy(m => m.Name, StringComparer.Ordinal))
        {
            Trim(module, list);
            module.Write(Path.Combine(output, module.Assembly.Name.Name + ".dll"), new WriterParameters { DeterministicMvid = true });
        }
        File.WriteAllText(Path.Combine(output, "ELENCO.txt"), list.ToString().Replace("\r", ""), new UTF8Encoding(false));
        Console.WriteLine($"{modules.Count} librerie, {types.Count} tipi, {members.Count} membri.");
        return 0;
    }

    /// <summary>Vero per le librerie distribuite con il gioco, escluse quelle di .NET.</summary>
    private static bool FromGame(ModuleDefinition m)
    {
        string name = m.Assembly.Name.Name;
        return name != "mscorlib" && name != "netstandard" && name != "System" && !name.StartsWith("System.") && !name.StartsWith("Mono.")
            && string.Equals(Path.GetDirectoryName(m.FileName), managed, StringComparison.OrdinalIgnoreCase);
    }

    // ---- Che cosa usano le DLL compilate ----

    private static void ReadUses(ModuleDefinition module)
    {
        foreach (var t in module.GetTypeReferences()) Use(t);
        foreach (var m in module.GetMemberReferences()) Use(m);
        Attributes(module.Assembly);
        foreach (var type in module.GetTypes())
        {
            Attributes(type);
            foreach (var m in type.Methods) { Attributes(m); foreach (var p in m.Parameters) Attributes(p); Overridden(m); }
            foreach (var f in type.Fields) Attributes(f);
            foreach (var p in type.Properties) Attributes(p);
            // Chi deriva da una classe del gioco deve vederne i membri astratti; chi ne implementa un'interfaccia, tutti.
            foreach (var i in type.Interfaces) { var d = i.InterfaceType.Resolve(); if (d != null && FromGame(d.Module)) { Whole(d); } }
            for (var b = type.BaseType?.Resolve(); b != null; b = b.BaseType?.Resolve())
                if (FromGame(b.Module)) foreach (var m in b.Methods.Where(m => m.IsAbstract)) Keep(m);
        }
    }

    private static void Overridden(MethodDefinition method)
    {
        if (!method.IsVirtual || method.IsNewSlot) return;
        for (var b = method.GetBaseMethod(); b != null && b != method; method = b, b = b.GetBaseMethod()) if (FromGame(b.Module)) Keep(b);
    }

    // typeof(X) dentro un attributo non compare tra i riferimenti del modulo.
    private static void Attributes(ICustomAttributeProvider target)
    {
        foreach (var a in target.CustomAttributes)
            foreach (var arg in a.ConstructorArguments.Concat(a.Properties.Select(p => p.Argument)).Concat(a.Fields.Select(f => f.Argument))) Argument(arg);
    }

    private static void Argument(CustomAttributeArgument arg)
    {
        Use(arg.Type);
        if (arg.Value is TypeReference t) Use(t);
        else if (arg.Value is CustomAttributeArgument inner) Argument(inner);
        else if (arg.Value is CustomAttributeArgument[] many) foreach (var one in many) Argument(one);
    }

    private static void Use(MemberReference member)
    {
        Use(member.DeclaringType);
        if (member is MethodReference m)
        {
            Use(m.ReturnType);
            foreach (var p in m.Parameters) Use(p.ParameterType);
            var d = m.Resolve();
            if (d != null && FromGame(d.Module)) Keep(d);
        }
        else if (member is FieldReference f)
        {
            Use(f.FieldType);
            var d = f.Resolve();
            if (d != null && FromGame(d.Module)) Keep(d);
        }
    }

    private static void Use(TypeReference type)
    {
        if (type == null || type.IsGenericParameter) return;
        if (type is GenericInstanceType g) foreach (var a in g.GenericArguments) Use(a);
        if (type is IModifierType mod) Use(mod.ModifierType);
        if (type is TypeSpecification s) { Use(s.ElementType); return; }
        var d = type.Resolve();
        if (d == null || !FromGame(d.Module)) return;
        Keep(d);
    }

    // ---- Che cosa tenere ----

    private static void Keep(TypeDefinition type)
    {
        if (!types.Add(type)) return;
        if (type.DeclaringType != null) Keep(type.DeclaringType);
        Use(type.BaseType);
        foreach (var i in type.Interfaces) Use(i.InterfaceType);
        Constraints(type);
        if (type.IsEnum) foreach (var f in type.Fields) members.Add(f);
        else if (type.BaseType?.FullName == "System.MulticastDelegate") Whole(type);
        // Delle struct contano tutti i campi: decidono se una variabile è inizializzata. Le costanti spariscono dalle DLL compilate.
        foreach (var f in type.Fields.Where(f => f.HasConstant || (type.IsValueType && !f.IsStatic))) Keep(f);
    }

    private static void Whole(TypeDefinition type)
    {
        Keep(type);
        foreach (var m in type.Methods) Keep(m);
    }

    private static void Keep(FieldDefinition field)
    {
        if (!members.Add(field)) return;
        Keep(field.DeclaringType);
        Use(field.FieldType);
    }

    private static void Keep(MethodDefinition method)
    {
        if (!members.Add(method)) return;
        Keep(method.DeclaringType);
        Use(method.ReturnType);
        foreach (var p in method.Parameters) Use(p.ParameterType);
        Constraints(method);
        if (method.IsGetter || method.IsSetter)
        {
            var p = method.DeclaringType.Properties.First(x => x.GetMethod == method || x.SetMethod == method);
            members.Add(p);
            foreach (var m in new[] { p.GetMethod, p.SetMethod }) if (m != null) Keep(m);
        }
        else if (method.IsAddOn || method.IsRemoveOn)
        {
            var e = method.DeclaringType.Events.First(x => x.AddMethod == method || x.RemoveMethod == method);
            members.Add(e);
            Keep(e.AddMethod); Keep(e.RemoveMethod);
        }
    }

    private static void Constraints(IGenericParameterProvider owner)
    {
        foreach (var p in owner.GenericParameters) foreach (var c in p.Constraints) Use(c.ConstraintType);
    }

    // ---- Riduzione ----

    private static void Trim(ModuleDefinition module, StringBuilder list)
    {
        string name = module.Assembly.Name.Name;
        list.Append("\n# ").Append(name).Append('\n');
        module.Resources.Clear();
        module.ModuleReferences.Clear();
        module.EntryPoint = null;
        module.Assembly.CustomAttributes.Clear();
        module.Assembly.SecurityDeclarations.Clear();
        module.CustomAttributes.Clear();
        if (module.HasSymbols) throw new InvalidOperationException("Simboli inattesi in " + name);
        module.Attributes &= ~ModuleAttributes.StrongNameSigned;
        foreach (var e in module.ExportedTypes.Where(e => e.Resolve() is var d && (d == null || !types.Contains(d))).ToList()) module.ExportedTypes.Remove(e);

        // Prima gli attributi: alcuni sono definiti nella libreria stessa e stanno per sparire.
        foreach (var type in module.GetTypes())
        {
            Clean(type);
            foreach (var p in type.GenericParameters) Clean(p);
            foreach (var i in type.Interfaces) Clean(i);
            foreach (var m in type.Properties.Cast<ICustomAttributeProvider>().Concat(type.Events).Concat(type.Fields)) Clean(m);
            foreach (var m in type.Methods)
            {
                Clean(m); Clean(m.MethodReturnType);
                foreach (var p in m.Parameters) Clean(p);
                foreach (var p in m.GenericParameters) Clean(p);
            }
        }
        TrimTypes(module.Types, list);
        Reference(module);

        // Restano solo le librerie ancora nominate.
        var used = new HashSet<string>(module.GetTypeReferencesInUse().Concat(module.ExportedTypes.Select(e => e.Scope.Name)));
        foreach (var r in module.AssemblyReferences.Where(r => !used.Contains(r.Name) && r.Name != "mscorlib" && r.Name != "netstandard").ToList()) module.AssemblyReferences.Remove(r);
    }

    private static void TrimTypes(Mono.Collections.Generic.Collection<TypeDefinition> all, StringBuilder list)
    {
        foreach (var type in all.ToList())
        {
            if (type.Name == "<Module>") { type.Methods.Clear(); type.Fields.Clear(); type.CustomAttributes.Clear(); continue; }
            if (!types.Contains(type)) { all.Remove(type); continue; }
            list.Append(type.FullName).Append('\n');
            type.SecurityDeclarations.Clear();
            Retain(type.Properties, list); Retain(type.Events, list); Retain(type.Fields, list); Retain(type.Methods, list);
            foreach (var f in type.Fields) { f.InitialValue = new byte[0]; f.MarshalInfo = null; }
            foreach (var m in type.Methods) Empty(m);
            TrimTypes(type.NestedTypes, list);
        }
    }

    private static void Retain<T>(Mono.Collections.Generic.Collection<T> all, StringBuilder list) where T : IMemberDefinition
    {
        foreach (var m in all.ToList())
        {
            if (!members.Contains(m)) { all.Remove(m); continue; }
            if (!(m is MethodDefinition d) || !d.IsSpecialName || d.IsConstructor) list.Append("  ").Append(m.Name).Append('\n');
        }
    }

    /// <summary>Toglie il corpo: resta solo la firma.</summary>
    private static void Empty(MethodDefinition method)
    {
        method.SecurityDeclarations.Clear();
        method.MethodReturnType.MarshalInfo = null;
        foreach (var p in method.Parameters) p.MarshalInfo = null;
        for (int i = method.Overrides.Count - 1; i >= 0; i--)
        {
            var d = method.Overrides[i].Resolve();
            if (d != null && FromGame(d.Module) && !members.Contains(d)) method.Overrides.RemoveAt(i);
        }
        if (method.IsPInvokeImpl) { method.PInvokeInfo = null; method.IsPInvokeImpl = false; }
        if (method.DeclaringType.BaseType?.FullName == "System.MulticastDelegate") return;
        method.ImplAttributes = MethodImplAttributes.IL | MethodImplAttributes.Managed;
        if (method.IsAbstract) return;
        method.Body = new MethodBody(method);
        method.Body.Instructions.Add(Instruction.Create(OpCodes.Ldnull));
        method.Body.Instructions.Add(Instruction.Create(OpCodes.Throw));
    }

    private static void Clean(ICustomAttributeProvider target)
    {
        foreach (var a in target.CustomAttributes.Where(a => a.AttributeType is TypeDefinition || !KeptAttributes.Contains(a.AttributeType.FullName)).ToList()) target.CustomAttributes.Remove(a);
    }

    /// <summary>[ReferenceAssembly]: i programmi che provano a eseguire il file lo rifiutano.</summary>
    private static void Reference(ModuleDefinition module)
    {
        var corlib = (AssemblyNameReference)module.TypeSystem.CoreLibrary;
        var type = new TypeReference("System.Runtime.CompilerServices", "ReferenceAssemblyAttribute", module, corlib);
        module.Assembly.CustomAttributes.Add(new CustomAttribute(new MethodReference(".ctor", module.TypeSystem.Void, type) { HasThis = true }));
    }

    private static IEnumerable<string> GetTypeReferencesInUse(this ModuleDefinition module)
    {
        var found = new HashSet<string>();
        void See(TypeReference t)
        {
            if (t == null || t.IsGenericParameter) return;
            if (t is GenericInstanceType g) foreach (var a in g.GenericArguments) See(a);
            if (t is IModifierType m) See(m.ModifierType);
            if (t is TypeSpecification s) { See(s.ElementType); return; }
            found.Add(t.Scope.Name);
        }
        void SeeAttributes(ICustomAttributeProvider p) { foreach (var a in p.CustomAttributes) See(a.AttributeType); }
        foreach (var t in module.GetTypes())
        {
            See(t.BaseType); SeeAttributes(t);
            foreach (var i in t.Interfaces) See(i.InterfaceType);
            foreach (var p in t.GenericParameters) foreach (var c in p.Constraints) See(c.ConstraintType);
            foreach (var f in t.Fields) { See(f.FieldType); SeeAttributes(f); }
            foreach (var p in t.Properties) { See(p.PropertyType); SeeAttributes(p); }
            foreach (var e in t.Events) See(e.EventType);
            foreach (var m in t.Methods)
            {
                See(m.ReturnType); SeeAttributes(m);
                foreach (var p in m.Parameters) { See(p.ParameterType); SeeAttributes(p); }
                foreach (var p in m.GenericParameters) foreach (var c in p.Constraints) See(c.ConstraintType);
                foreach (var o in m.Overrides) { See(o.DeclaringType); See(o.ReturnType); foreach (var p in o.Parameters) See(p.ParameterType); }
            }
        }
        return found;
    }
}
