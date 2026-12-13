using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Mono.Cecil;

namespace NOPE.Tools.ApiCoverage
{
    /// <summary>
    /// The two IL checks of the coexistence smoke test (#109, dotnet/tests/NOPE.Coexistence/README.md).
    ///
    /// Coverage. The class <see cref="SurfaceType"/> must use every public type of the runtime, one overload of every
    /// extension-method family and one overload of every other static method name (Result.Of, Maybe.From). A family is the declaring type, the
    /// name and the receiver, with the method's type parameters written "_": <c>Map(this Result&lt;_, _&gt;)</c> and
    /// <c>Map(this UniTask&lt;Result&lt;_, _&gt;&gt;)</c> are two families, and the overloads of Map on
    /// <c>Result&lt;_, _&gt;</c> are one. The list comes from the compiled runtime. Its public surface is the one the
    /// PublicAPI analyzer holds equal to dotnet/api/*/PublicAPI.*.txt (RS0016, RS0017), so API declared there is
    /// required here at once. A method that is obsolete (the overloads reserved for #105) cannot be called and is not
    /// required.
    ///
    /// Binding. <see cref="WithNopeType"/> imports NOPE's namespaces and <see cref="WithoutNopeType"/> does not (it spells
    /// NOPE's types in full). They declare the same methods with the same bodies. Each pair must call the same methods
    /// outside its class, counting the calls in its lambdas, local functions and async state machines, and must call at
    /// least one method of a library in <see cref="ForeignNamespaces"/>. A NOPE extension that wins over a library
    /// method once NOPE's namespaces are imported makes the pair differ. One that ties with it fails the build with
    /// CS0121 before this check runs.
    /// </summary>
    internal static class Coexistence
    {
        public const string SurfaceType = "Coexistence.NopeSurface";
        public const string WithNopeType = "Coexistence.ForeignCalls";
        public const string WithoutNopeType = "Coexistence.ForeignCallsWithoutNope";

        public const string TypeKind = "type";
        public const string ExtensionKind = "extension";
        public const string StaticKind = "static";

        /// <summary>The libraries of the smoke test: UniTask, MessagePipe, R3, VContainer and MemoryPack.</summary>
        public static readonly IReadOnlyList<string> ForeignNamespaces = new[] { "Cysharp.Threading.Tasks", "MemoryPack", "MessagePipe", "R3", "VContainer" };

        /// <summary>
        /// What the surface must use: "type T", "extension T.Name(this Receiver)" and "static T.Name", T in full (as in
        /// typeof: <c>Maybe&lt;&gt;</c>) and the receiver with short names. Enums are listed in <paramref name="enums"/> as well: their members are constants,
        /// so a use of the type is enough (<see cref="Covered"/>).
        /// </summary>
        public static SortedSet<string> Required(ModuleDefinition runtime, ISet<string> enums = null)
        {
            var required = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var type in ApiScanner.AllTypes(runtime.Types).Where(ApiScanner.IsVisible))
            {
                var typeName = TypeKey(type);
                required.Add(TypeKind + " " + typeName);
                if (type.IsEnum) enums?.Add(typeName);
                foreach (var method in type.Methods.Where(m => m.IsPublic && m.IsStatic && !m.IsSpecialName && !m.IsConstructor))
                {
                    if (method.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == "System.ObsoleteAttribute")) continue;
                    var isExtension = method.CustomAttributes.Any(
                        attribute => attribute.AttributeType.FullName == "System.Runtime.CompilerServices.ExtensionAttribute");
                    required.Add(isExtension ? ExtensionKey(typeName, method) : StaticKind + " " + typeName + "." + method.Name);
                }
            }

            return required;
        }

        /// <summary>
        /// What the IL of <paramref name="surfaceType"/> uses of the runtime <paramref name="runtimeName"/>, in the keys of
        /// <see cref="Required"/>. Its nested types count: they hold the code of its lambdas and async methods. A type is
        /// used when one of its members is; an enum of <paramref name="enums"/> also when it is named in a signature, a
        /// type token or a local.
        /// </summary>
        public static SortedSet<string> Covered(ModuleDefinition module, string surfaceType, string runtimeName, ISet<string> enums)
        {
            var root = module.GetType(surfaceType) ?? throw new InvalidOperationException("no type " + surfaceType + " in " + module.Name);
            var covered = new SortedSet<string>(StringComparer.Ordinal);
            var named = new HashSet<string>(StringComparer.Ordinal);
            foreach (var method in ApiScanner.AllTypes(new[] { root }).SelectMany(type => type.Methods).Where(m => m.HasBody))
            {
                foreach (var variable in method.Body.Variables) Name(variable.VariableType, named);
                foreach (var instruction in method.Body.Instructions)
                {
                    switch (instruction.Operand)
                    {
                        case MethodReference reference:
                            Name(reference.ReturnType, named);
                            foreach (var parameter in reference.Parameters) Name(parameter.ParameterType, named);
                            if (ApiScanner.ScopeOf(reference.DeclaringType) != runtimeName) break;

                            var typeName = TypeKey(reference.DeclaringType);
                            covered.Add(TypeKind + " " + typeName);
                            covered.Add(StaticKind + " " + typeName + "." + reference.Name);
                            var open = reference is GenericInstanceMethod instance ? instance.ElementMethod : reference;
                            if (!(reference.DeclaringType is GenericInstanceType) && open.Parameters.Count > 0) covered.Add(ExtensionKey(typeName, open));
                            break;
                        case FieldReference reference:
                            Name(reference.FieldType, named);
                            if (ApiScanner.ScopeOf(reference.DeclaringType) == runtimeName)
                            {
                                covered.Add(TypeKind + " " + TypeKey(reference.DeclaringType));
                            }

                            break;
                        case TypeReference reference:
                            Name(reference, named);
                            break;
                    }
                }
            }

            foreach (var name in enums.Where(named.Contains)) covered.Add(TypeKind + " " + name);
            return covered;
        }

        /// <summary>
        /// The differences between the methods of <paramref name="withNope"/> and <paramref name="withoutNope"/> (see the
        /// class summary); empty when every pair calls the same methods. <paramref name="compared"/> counts the pairs.
        /// </summary>
        public static IReadOnlyList<string> CompareBindings(
            ModuleDefinition module, string withNope, string withoutNope, IReadOnlyCollection<string> foreignNamespaces, out int compared)
        {
            var problems = new List<string>();
            compared = 0;
            var with = module.GetType(withNope);
            var without = module.GetType(withoutNope);
            if (with == null || without == null)
            {
                problems.Add("no type " + (with == null ? withNope : withoutNope) + " in " + module.Name);
                return problems;
            }

            var withMethods = Callable(with);
            var withoutMethods = Callable(without);
            foreach (var key in withMethods.Keys.Except(withoutMethods.Keys)) problems.Add(withNope + "." + key + " has no twin in " + withoutNope);
            foreach (var key in withoutMethods.Keys.Except(withMethods.Keys)) problems.Add(withoutNope + "." + key + " has no twin in " + withNope);
            if (withMethods.Count == 0) problems.Add(withNope + " declares no public method");

            foreach (var pair in withMethods.Where(pair => withoutMethods.ContainsKey(pair.Key)))
            {
                compared++;
                var withTargets = Targets(pair.Value, with);
                var withoutTargets = Targets(withoutMethods[pair.Key], without);
                if (!withTargets.Values.Any(target => IsForeign(target.DeclaringType, foreignNamespaces)))
                {
                    problems.Add(withNope + "." + pair.Key + " calls no method of " + string.Join(", ", foreignNamespaces) + ": it checks nothing");
                }

                var onlyWith = withTargets.Keys.Except(withoutTargets.Keys).ToList();
                var onlyWithout = withoutTargets.Keys.Except(withTargets.Keys).ToList();
                if (onlyWith.Count == 0 && onlyWithout.Count == 0) continue;

                problems.Add(
                    pair.Key + " binds differently with NOPE's namespaces imported."
                    + string.Concat(onlyWith.OrderBy(name => name, StringComparer.Ordinal).Select(name => " With: " + name + "."))
                    + string.Concat(onlyWithout.OrderBy(name => name, StringComparer.Ordinal).Select(name => " Without: " + name + ".")));
            }

            return problems;
        }

        /// <summary>
        /// The methods outside <paramref name="root"/> (and its nested types) that <paramref name="method"/> calls or takes
        /// a delegate of, directly or from the lambdas, local functions and state machines of <paramref name="root"/> it
        /// reaches, by their full name. The types of <paramref name="root"/> in those names, such as the state machine in
        /// the type arguments of the builder's Start, are written "&lt;own&gt;": they differ between two twins.
        /// </summary>
        public static IReadOnlyDictionary<string, MethodReference> Targets(MethodDefinition method, TypeDefinition root)
        {
            var own = new Regex(
                string.Join("|", ApiScanner.AllTypes(new[] { root }).Select(type => type.FullName).OrderByDescending(name => name.Length).Select(Regex.Escape))
                + @"(?![\w`])",
                RegexOptions.CultureInvariant);
            var targets = new SortedDictionary<string, MethodReference>(StringComparer.Ordinal);
            var visited = new HashSet<MethodDefinition>();
            var pending = new Queue<MethodDefinition>();
            pending.Enqueue(method);
            while (pending.Count > 0)
            {
                var current = pending.Dequeue();
                if (!visited.Add(current) || !current.HasBody) continue;

                var touched = new List<TypeReference>();
                touched.AddRange(current.Body.Variables.Select(variable => variable.VariableType));
                foreach (var instruction in current.Body.Instructions)
                {
                    switch (instruction.Operand)
                    {
                        case MethodReference reference when IsInside(reference.DeclaringType, root):
                            touched.Add(reference.DeclaringType);
                            if (reference is GenericInstanceMethod inner) touched.AddRange(inner.GenericArguments);
                            var definition = Resolve(reference);
                            if (definition != null) pending.Enqueue(definition);
                            break;
                        case MethodReference reference:
                            targets[own.Replace(reference.FullName, "<own>")] = reference;
                            if (reference is GenericInstanceMethod outer) touched.AddRange(outer.GenericArguments);
                            break;
                        case FieldReference reference:
                            touched.Add(reference.DeclaringType);
                            break;
                        case TypeReference reference:
                            touched.Add(reference);
                            break;
                    }
                }

                // An async method or an iterator starts a state machine of root: the machine is named in its IL (a local,
                // a field or the type argument of the builder's Start), and its MoveNext holds the method's code.
                foreach (var type in touched.Where(type => IsInside(type, root)).Select(Resolve).Where(type => type != null))
                {
                    var moveNext = type.Methods.FirstOrDefault(m => m.Name == "MoveNext" && m.Parameters.Count == 0);
                    if (moveNext != null) pending.Enqueue(moveNext);
                }
            }

            return targets;
        }

        /// <summary>A C#-like name: generic arguments in angle brackets, the method's type parameters written "_".</summary>
        public static string Display(TypeReference type, bool shortName)
        {
            switch (type)
            {
                case GenericParameter parameter:
                    return parameter.Type == GenericParameterType.Method ? "_" : parameter.Name;
                case ByReferenceType reference:
                    return "ref " + Display(reference.ElementType, shortName);
                case ArrayType array:
                    return Display(array.ElementType, shortName) + "[" + new string(',', array.Rank - 1) + "]";
                case GenericInstanceType instance:
                    return Plain(instance.ElementType, shortName, false) + "<" + string.Join(", ", instance.GenericArguments.Select(argument => Display(argument, shortName))) + ">";
                default:
                    return Plain(type, shortName, true);
            }
        }

        /// <summary>The name of a type as C# writes it in typeof, whatever its generic arguments: <c>NOPE.Runtime.Core.Result.Result&lt;,&gt;</c>.</summary>
        public static string TypeKey(TypeReference type)
        {
            return Plain(type.GetElementType(), false, true);
        }

        /// <summary>The name without its generic arguments; with <paramref name="arity"/>, "&lt;,&gt;" for each generic level.</summary>
        private static string Plain(TypeReference type, bool shortName, bool arity)
        {
            var tick = type.Name.IndexOf('`', StringComparison.Ordinal);
            var name = tick < 0 ? type.Name : type.Name.Substring(0, tick);
            if (arity && tick >= 0) name += "<" + new string(',', int.Parse(type.Name.Substring(tick + 1), System.Globalization.CultureInfo.InvariantCulture) - 1) + ">";
            if (type.DeclaringType != null) return Plain(type.DeclaringType, shortName, arity) + "." + name;
            return shortName || string.IsNullOrEmpty(type.Namespace) ? name : type.Namespace + "." + name;
        }

        private static string ExtensionKey(string typeName, MethodReference method)
        {
            return ExtensionKind + " " + typeName + "." + method.Name + "(this " + Display(method.Parameters[0].ParameterType, true) + ")";
        }

        private static void Name(TypeReference type, ISet<string> named)
        {
            switch (type)
            {
                case null:
                case GenericParameter _:
                    return;
                case GenericInstanceType instance:
                    named.Add(TypeKey(instance));
                    foreach (var argument in instance.GenericArguments) Name(argument, named);
                    return;
                case TypeSpecification specification:
                    Name(specification.ElementType, named);
                    return;
                default:
                    named.Add(TypeKey(type));
                    return;
            }
        }

        private static Dictionary<string, MethodDefinition> Callable(TypeDefinition type)
        {
            return type.Methods
                .Where(method => method.IsPublic && !method.IsConstructor)
                .ToDictionary(
                    method => method.Name + "(" + string.Join(", ", method.Parameters.Select(parameter => Display(parameter.ParameterType, true))) + ")",
                    StringComparer.Ordinal);
        }

        private static bool IsInside(TypeReference type, TypeDefinition root)
        {
            var name = type.GetElementType().FullName;
            return name == root.FullName || name.StartsWith(root.FullName + "/", StringComparison.Ordinal);
        }

        private static bool IsForeign(TypeReference type, IReadOnlyCollection<string> foreignNamespaces)
        {
            var outermost = type.GetElementType();
            while (outermost.DeclaringType != null) outermost = outermost.DeclaringType;
            return foreignNamespaces.Any(prefix => ApiScanner.IsInNamespace(outermost.Namespace ?? string.Empty, prefix));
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

        private static TypeDefinition Resolve(TypeReference reference)
        {
            try
            {
                return reference.GetElementType().Resolve();
            }
            catch (AssemblyResolutionException)
            {
                return null;
            }
        }
    }
}
