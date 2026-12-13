using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace NOPE.Tools.ApiCoverage
{
    /// <summary>One public member of the runtime assembly.</summary>
    internal sealed class ApiMember
    {
        public ApiMember(string name, string declaringType)
        {
            Name = name;
            DeclaringType = declaringType;
        }

        /// <summary>The full name with signature, as Mono.Cecil prints it.</summary>
        public string Name { get; }

        public string DeclaringType { get; }

        /// <summary>True when a method of the test assemblies references the member in IL.</summary>
        public bool Referenced { get; set; }

        /// <summary>The source file, when the scan was asked to locate members and the symbols name one.</summary>
        public string File { get; set; }

        public int Line { get; set; }

        /// <summary>A value of <see cref="BuildRegions"/>, or null when the member was not located.</summary>
        public string Region { get; set; }
    }

    /// <summary>
    /// Lists the public members (methods, property accessors, operators, fields) of the runtime
    /// assembly and marks those that the test assemblies reference in IL.
    ///
    /// What counts: a call, a method group, a call inside a lambda or a local function, a call of a
    /// generic instantiation, a property read, an operator, a field access. All of them are a method
    /// or field token in the IL of some method of a test assembly.
    /// What does not count: a reference from the runtime itself (Select calling Map does not make Map
    /// tested), and a reference from a type in an ignored namespace. <see cref="NotTests"/> are always
    /// ignored: the kit (a helper that calls a member is not a test of that member), the kit's
    /// self-tests (they test the kit), and the allocation tests (they measure, they do not check
    /// behavior).
    /// </summary>
    internal static class ApiScanner
    {
        public const string KitNamespace = "NOPE.TestKit";

        /// <summary>The namespaces whose references never count (test-architecture.md, sections 4 and 9).</summary>
        public static readonly IReadOnlyList<string> NotTests = new[] { KitNamespace, "NOPE.Tests.Suite.Kit", "NOPE.Tests.Suite.Allocation" };

        public static IReadOnlyList<ApiMember> Scan(
            string runtimePath,
            IReadOnlyCollection<string> testPaths,
            IReadOnlyCollection<string> ignoredNamespaces,
            IReadOnlyCollection<string> onlyNamespaces = null,
            bool locate = false)
        {
            runtimePath = Path.GetFullPath(runtimePath);
            using var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetDirectoryName(runtimePath));
            foreach (var testPath in testPaths) resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(testPath)));

            var runtimeParameters = new ReaderParameters { AssemblyResolver = resolver };
            if (locate)
            {
                runtimeParameters.ReadSymbols = true;
                runtimeParameters.SymbolReaderProvider = new DefaultSymbolReaderProvider(true);
            }

            using var runtime = AssemblyDefinition.ReadAssembly(runtimePath, runtimeParameters);
            var runtimeName = runtime.Name.Name;

            var sources = locate ? SourcesOf(runtime) : null;
            var members = new SortedDictionary<string, ApiMember>(StringComparer.Ordinal);
            foreach (var type in AllTypes(runtime.MainModule.Types).Where(IsVisible))
            {
                var documents = locate ? DocumentsOf(type, sources) : null;
                foreach (var method in type.Methods.Where(m => m.IsPublic && !m.IsConstructor))
                {
                    var member = new ApiMember(method.FullName, type.FullName);
                    if (locate) Locate(member, PointOf(method), MemberName(method), documents);
                    members[member.Name] = member;
                }

                // Not constants (an enum's members, #147): the compiler copies their value into the code that
                // uses them, so no test can reference one.
                foreach (var field in type.Fields.Where(f => f.IsPublic && !f.IsSpecialName && !f.IsLiteral))
                {
                    var member = new ApiMember(field.FullName, type.FullName);
                    if (locate) Locate(member, null, field.Name, documents);
                    members[member.Name] = member;
                }
            }

            var testParameters = new ReaderParameters { AssemblyResolver = resolver };
            foreach (var testPath in testPaths)
            {
                using var tests = AssemblyDefinition.ReadAssembly(Path.GetFullPath(testPath), testParameters);
                foreach (var type in AllTypes(tests.MainModule.Types))
                {
                    var typeNamespace = NamespaceOf(type);
                    if (ignoredNamespaces.Any(prefix => IsInNamespace(typeNamespace, prefix))) continue;
                    if (onlyNamespaces != null && onlyNamespaces.Count > 0
                        && !onlyNamespaces.Any(prefix => IsInNamespace(typeNamespace, prefix))) continue;

                    foreach (var method in type.Methods.Where(m => m.HasBody))
                    {
                        foreach (var instruction in method.Body.Instructions)
                        {
                            var name = instruction.Operand switch
                            {
                                MethodReference reference when ScopeOf(reference.DeclaringType) == runtimeName => Resolve(reference)?.FullName,
                                FieldReference reference when ScopeOf(reference.DeclaringType) == runtimeName => reference.Resolve()?.FullName,
                                _ => null,
                            };
                            if (name != null && members.TryGetValue(name, out var member)) member.Referenced = true;

                            var overridden = ConstrainedOverride(instruction, runtimeName);
                            if (overridden != null && members.TryGetValue(overridden, out member)) member.Referenced = true;
                        }
                    }
                }
            }

            return members.Values.ToList();
        }

        internal static bool IsInNamespace(string typeNamespace, string prefix)
        {
            return typeNamespace == prefix || typeNamespace.StartsWith(prefix + ".", StringComparison.Ordinal);
        }

        private static string NamespaceOf(TypeDefinition type)
        {
            // A lambda or an async method lives in a compiler-generated nested type: its namespace is that of the outermost type.
            while (type.DeclaringType != null) type = type.DeclaringType;
            return type.Namespace ?? string.Empty;
        }

        internal static IEnumerable<TypeDefinition> AllTypes(IEnumerable<TypeDefinition> types)
        {
            foreach (var type in types)
            {
                yield return type;
                foreach (var nested in AllTypes(type.NestedTypes)) yield return nested;
            }
        }

        internal static bool IsVisible(TypeDefinition type)
        {
            for (var t = type; t != null; t = t.DeclaringType)
            {
                if (!(t.IsPublic || t.IsNestedPublic)) return false;
            }

            return true;
        }

        internal static string ScopeOf(TypeReference type)
        {
            if (type == null) return null;
            var element = type.GetElementType();
            return element.Scope switch
            {
                AssemblyNameReference reference => reference.Name,
                ModuleDefinition module => module.Assembly.Name.Name,
                var scope => scope?.Name,
            };
        }

        /// <summary>
        /// A call of a virtual method of System.Object on a struct, such as <c>maybe.Equals(other)</c>, compiles
        /// to <c>constrained. Maybe`1&lt;int&gt;</c> followed by <c>callvirt Object::Equals(object)</c>: the operand
        /// names System.Object, and the method that runs is the override of the constrained type. Null when the
        /// instruction is not such a call, or the type is not in the runtime, or the type has no such override.
        /// </summary>
        private static string ConstrainedOverride(Instruction instruction, string runtimeName)
        {
            if (instruction.OpCode != OpCodes.Callvirt || instruction.Previous?.OpCode != OpCodes.Constrained) return null;
            if (!(instruction.Previous.Operand is TypeReference constrained) || ScopeOf(constrained) != runtimeName) return null;
            if (!(instruction.Operand is MethodReference called)) return null;

            TypeDefinition type;
            try
            {
                type = constrained.Resolve();
            }
            catch (AssemblyResolutionException)
            {
                return null;
            }

            var parameters = called.Parameters.Select(parameter => parameter.ParameterType.FullName).ToList();
            return type?.Methods
                .FirstOrDefault(candidate => candidate.IsVirtual && candidate.Name == called.Name
                    && candidate.Parameters.Select(parameter => parameter.ParameterType.FullName).SequenceEqual(parameters))
                ?.FullName;
        }

        private static MethodDefinition Resolve(MethodReference reference)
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

        // Locating members: file, line and build region, from the sequence points of the symbols.

        private static void Locate(ApiMember member, SequencePoint point, string name, IReadOnlyList<string> documents)
        {
            if (point != null)
            {
                member.File = SourcePath(point.Document.Url);
                member.Line = point.StartLine;
            }
            else
            {
                // An auto-property accessor, a field or an abstract method has no sequence point: find its declaration in the files of its type.
                var declaration = new Regex(@"\bpublic\b[^;{(=]*\b" + Regex.Escape(name) + @"\b");
                foreach (var document in documents)
                {
                    var lines = File.ReadAllLines(document);
                    var index = Array.FindIndex(lines, line => declaration.IsMatch(line));
                    if (index < 0) continue;
                    member.File = document;
                    member.Line = index + 1;
                    break;
                }
            }

            if (member.File == null || !File.Exists(member.File)) return;
            var regions = BuildRegions.OfLines(File.ReadAllText(member.File), member.File);
            if (member.Line >= 1 && member.Line <= regions.Length) member.Region = regions[member.Line - 1];
        }

        private static string MemberName(MethodDefinition method)
        {
            var name = method.Name;
            if (method.IsGetter || method.IsSetter) return name.Substring(4);
            return name.StartsWith("op_", StringComparison.Ordinal) ? "operator" : name;
        }

        /// <summary>The source files that hold code of the type; for a type without code, the files that declare it.</summary>
        internal static IReadOnlyList<string> DocumentsOf(TypeDefinition type, IReadOnlyList<string> sources)
        {
            var documents = DocumentsOf(new[] { type });
            if (documents.Count > 0) return documents;

            var name = type.Name;
            var arity = name.IndexOf('`', StringComparison.Ordinal);
            var declaration = new Regex(@"\b(struct|class|interface)\s+" + Regex.Escape(arity < 0 ? name : name.Substring(0, arity)) + @"\b");
            return sources.Where(source => declaration.IsMatch(File.ReadAllText(source))).ToList();
        }

        private static IReadOnlyList<string> DocumentsOf(IEnumerable<TypeDefinition> types)
        {
            var documents = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var type in AllTypes(types))
            {
                foreach (var method in type.Methods)
                {
                    var point = PointOf(method);
                    if (point != null) documents.Add(SourcePath(point.Document.Url));
                }
            }

            return documents.Where(File.Exists).ToList();
        }

        /// <summary>Every *.cs file below the directory that contains all source files the symbols name.</summary>
        private static IReadOnlyList<string> SourcesOf(AssemblyDefinition runtime)
        {
            var documents = DocumentsOf(runtime.MainModule.Types);
            if (documents.Count == 0) return documents;

            var root = Path.GetDirectoryName(documents[0]);
            while (!documents.All(document => document.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
            {
                root = Path.GetDirectoryName(root);
            }

            return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).OrderBy(file => file, StringComparer.Ordinal).ToList();
        }

        private static SequencePoint PointOf(MethodDefinition method)
        {
            return FirstPoint(method) ?? FirstPoint(StateMachineOf(method));
        }

        private static SequencePoint FirstPoint(MethodDefinition method)
        {
            if (method == null || !method.HasBody) return null;
            return method.DebugInformation.SequencePoints.FirstOrDefault(point => !point.IsHidden);
        }

        /// <summary>The MoveNext method that holds the body of an async or iterator method.</summary>
        private static MethodDefinition StateMachineOf(MethodDefinition method)
        {
            foreach (var attribute in method.CustomAttributes)
            {
                var name = attribute.AttributeType.Name;
                if (name != "AsyncStateMachineAttribute" && name != "IteratorStateMachineAttribute") continue;
                var stateMachine = (attribute.ConstructorArguments[0].Value as TypeReference)?.Resolve();
                return stateMachine?.Methods.FirstOrDefault(m => m.Name == "MoveNext");
            }

            return null;
        }

        /// <summary>A deterministic build writes /_/ for the repository root.</summary>
        private static string SourcePath(string url)
        {
            if (File.Exists(url)) return Path.GetFullPath(url);
            if (url.StartsWith("/_/", StringComparison.Ordinal))
            {
                for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory != null; directory = directory.Parent)
                {
                    var candidate = Path.Combine(directory.FullName, url.Substring(3));
                    if (File.Exists(candidate)) return candidate;
                }
            }

            return url;
        }
    }
}
