// API -> test coverage check.
//
//   ApiCoverage <NOPE.Runtime.dll> <tests.dll> [<tests2.dll> ...] [--ignore-namespace <prefix>]
//
// Lists every public member (method, property accessor, operator, field) of the runtime assembly that
// no method of the test assemblies references in IL, and exits with 1 if there is any.
// A reference from a test helper counts; a reference from the runtime itself does not (Select calling
// Map internally does not make Map "tested").
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("usage: ApiCoverage <runtime.dll> <tests.dll>...");
            return 2;
        }

        var runtimePath = Path.GetFullPath(args[0]);
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(runtimePath));
        foreach (var t in args.Skip(1)) resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(t)));
        var readerParameters = new ReaderParameters { AssemblyResolver = resolver };

        var runtime = AssemblyDefinition.ReadAssembly(runtimePath, readerParameters);
        var runtimeName = runtime.Name.Name;

        var api = new SortedDictionary<string, string>(StringComparer.Ordinal); // key -> declaring type
        foreach (var type in AllTypes(runtime.MainModule.Types).Where(IsVisible))
        {
            foreach (var method in type.Methods.Where(m => m.IsPublic && !m.IsConstructor))
                api[method.FullName] = type.FullName;
            foreach (var field in type.Fields.Where(f => f.IsPublic && !f.IsSpecialName))
                api[field.FullName] = type.FullName;
        }

        var referenced = new HashSet<string>(StringComparer.Ordinal);
        foreach (var testPath in args.Skip(1))
        {
            var tests = AssemblyDefinition.ReadAssembly(Path.GetFullPath(testPath), readerParameters);
            foreach (var type in AllTypes(tests.MainModule.Types))
            {
                foreach (var method in type.Methods.Where(m => m.HasBody))
                {
                    foreach (var instruction in method.Body.Instructions)
                    {
                        switch (instruction.Operand)
                        {
                            case MethodReference methodReference when Scope(methodReference.DeclaringType) == runtimeName:
                                var definition = SafeResolve(methodReference);
                                if (definition != null) referenced.Add(definition.FullName);
                                break;
                            case FieldReference fieldReference when Scope(fieldReference.DeclaringType) == runtimeName:
                                var fieldDefinition = fieldReference.Resolve();
                                if (fieldDefinition != null) referenced.Add(fieldDefinition.FullName);
                                break;
                        }
                    }
                }
            }
        }

        var missing = api.Keys.Where(k => !referenced.Contains(k)).ToList();
        Console.WriteLine($"public members: {api.Count}, referenced by tests: {api.Count - missing.Count}, never referenced: {missing.Count}");
        foreach (var group in missing.GroupBy(k => api[k]).OrderBy(g => g.Key))
        {
            Console.WriteLine($"  {group.Key}: {group.Count()}");
            foreach (var member in group) Console.WriteLine("    " + member);
        }

        return missing.Count == 0 ? 0 : 1;
    }

    static IEnumerable<TypeDefinition> AllTypes(IEnumerable<TypeDefinition> types)
    {
        foreach (var type in types)
        {
            yield return type;
            foreach (var nested in AllTypes(type.NestedTypes)) yield return nested;
        }
    }

    static bool IsVisible(TypeDefinition type)
    {
        for (var t = type; t != null; t = t.DeclaringType)
        {
            if (!(t.IsPublic || t.IsNestedPublic)) return false;
        }

        return true;
    }

    static string Scope(TypeReference type)
    {
        if (type == null) return null;
        var element = type.GetElementType();
        return element.Scope is AssemblyNameReference reference ? reference.Name
            : element.Scope is ModuleDefinition module ? module.Assembly.Name.Name
            : element.Scope?.Name;
    }

    static MethodDefinition SafeResolve(MethodReference reference)
    {
        try
        {
            return reference.Resolve();
        }
        catch (AssemblyResolutionException)
        {
            return null;
        }
    }
}
