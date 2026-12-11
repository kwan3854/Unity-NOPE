using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using NUnit.Framework;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// The public surface of CSharpFunctionalExtensions and of NOPE, by method name, as the guide counts it.
    /// </summary>
    internal static class Surface
    {
        public const string Result = "result";
        public const string Maybe = "maybe";

        private static Assembly _cfeNetStandard;

        /// <summary>
        /// CFE's netstandard2.0 asset, the one Unity loads, in its own load context: the tests themselves run on the
        /// net8.0 asset (same name and version), which the default context has already loaded.
        /// </summary>
        public static Assembly CfeNetStandard
        {
            get
            {
                if (_cfeNetStandard != null) return _cfeNetStandard;
                var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "cfe-netstandard2.0", "CSharpFunctionalExtensions.dll");
                Assert.That(File.Exists(path), Is.True, path + " is missing: the project copies it from the NuGet package");
                return _cfeNetStandard = new AssemblyLoadContext("cfe-netstandard2.0").LoadFromAssemblyPath(path);
            }
        }

        public static Assembly CfeLoaded => typeof(CSharpFunctionalExtensions.Maybe<>).Assembly;

        public static Assembly Nope => typeof(NOPE.Runtime.Core.Result.Result<,>).Assembly;

        /// <summary>
        /// CFE's families: the names of the public extension methods, by what they extend. An extension belongs to the
        /// result types when its first parameter is a Result, Result&lt;T&gt;, Result&lt;T, E&gt;, UnitResult&lt;E&gt;
        /// or one of their interfaces (also inside a Task, a ValueTask or an IEnumerable), to Maybe when it is a
        /// Maybe; otherwise by what it returns (Maybe.AsMaybe on a value, TryFind on a dictionary).
        /// </summary>
        public static IReadOnlyDictionary<string, SortedSet<string>> CfeFamilies(Assembly cfe)
        {
            var families = new Dictionary<string, SortedSet<string>>
            {
                [Result] = new SortedSet<string>(StringComparer.Ordinal),
                [Maybe] = new SortedSet<string>(StringComparer.Ordinal),
            };
            foreach (var method in Extensions(cfe))
            {
                var kind = CfeKind(method.GetParameters()[0].ParameterType) ?? CfeKind(method.ReturnType);
                if (kind != null) families[kind].Add(method.Name);
            }

            return families;
        }

        /// <summary>
        /// The static and instance methods that CFE's result and Maybe types declare, by name, without the equality
        /// members (Equals, GetHashCode, CompareTo) and without operators or property accessors.
        /// </summary>
        public static SortedSet<string> CfeMembers(Assembly cfe) =>
            new SortedSet<string>(CfeMemberKinds(cfe).Keys, StringComparer.Ordinal);

        /// <summary>
        /// For each method of <see cref="CfeMembers"/>, the kinds of CFE's types that declare it: TryGetValue is on
        /// Result&lt;T&gt;, Result&lt;T, E&gt; and Maybe&lt;T&gt;, so on the result types and on Maybe.
        /// </summary>
        public static IReadOnlyDictionary<string, SortedSet<string>> CfeMemberKinds(Assembly cfe)
        {
            var kinds = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
            var types = new[] { "Result", "Result`1", "Result`2", "UnitResult", "UnitResult`1", "Maybe", "Maybe`1" };
            foreach (var type in cfe.GetExportedTypes())
            {
                if (type.Namespace != "CSharpFunctionalExtensions" || !types.Contains(type.Name)) continue;
                var kind = type.Name.StartsWith("Maybe", StringComparison.Ordinal) ? Maybe : Result;
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (method.IsSpecialName || method.IsDefined(typeof(ExtensionAttribute), false)) continue;
                    if (method.Name is "Equals" or "GetHashCode" or "CompareTo") continue;
                    if (!kinds.TryGetValue(method.Name, out var set))
                        kinds[method.Name] = set = new SortedSet<string>(StringComparer.Ordinal);
                    set.Add(kind);
                }
            }

            return kinds;
        }

        /// <summary>Every public method name of NOPE's runtime: static, instance and extension.</summary>
        public static SortedSet<string> NopeMethodNames()
        {
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var type in Nope.GetExportedTypes())
            {
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (!method.IsSpecialName) names.Add(method.Name);
                }
            }

            return names;
        }

        /// <summary>NOPE's public extension methods and the static methods of its Result class, by what they act on.</summary>
        public static IReadOnlyDictionary<string, SortedSet<string>> NopeFamilies()
        {
            var families = new Dictionary<string, SortedSet<string>>
            {
                [Result] = new SortedSet<string>(StringComparer.Ordinal),
                [Maybe] = new SortedSet<string>(StringComparer.Ordinal),
            };
            foreach (var method in Extensions(Nope))
            {
                var kind = NopeKind(method.GetParameters()[0].ParameterType) ?? NopeKind(method.ReturnType);
                if (kind != null) families[kind].Add(method.Name);
            }

            foreach (var method in typeof(NOPE.Runtime.Core.Result.Result).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                families[Result].Add(method.Name);
            return families;
        }

        /// <summary>
        /// NOPE's public methods by the kind of type they act on: <see cref="NopeFamilies"/>, and the static and instance
        /// methods that Result&lt;T, E&gt; and Maybe&lt;T&gt; declare.
        /// </summary>
        public static IReadOnlyDictionary<string, SortedSet<string>> NopeMethodsByKind()
        {
            var byKind = NopeFamilies().ToDictionary(p => p.Key, p => new SortedSet<string>(p.Value, StringComparer.Ordinal));
            foreach (var (kind, type) in new[] { (Result, typeof(NOPE.Runtime.Core.Result.Result<,>)), (Maybe, typeof(NOPE.Runtime.Core.Maybe.Maybe<>)) })
            {
                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (!method.IsSpecialName) byKind[kind].Add(method.Name);
                }
            }

            return byKind;
        }

        private static IEnumerable<MethodInfo> Extensions(Assembly assembly) =>
            assembly.GetExportedTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(m => m.IsDefined(typeof(ExtensionAttribute), false));

        private static string CfeKind(Type type)
        {
            type = Unwrap(type);
            if (type.IsGenericParameter || type.Namespace != "CSharpFunctionalExtensions") return null;
            var name = type.Name;
            if (name.StartsWith("Result", StringComparison.Ordinal) || name.StartsWith("UnitResult", StringComparison.Ordinal)
                || name.StartsWith("IResult", StringComparison.Ordinal) || name.StartsWith("IUnitResult", StringComparison.Ordinal))
                return Result;
            return name.StartsWith("Maybe", StringComparison.Ordinal) ? Maybe : null;
        }

        private static string NopeKind(Type type)
        {
            type = Unwrap(type);
            if (type.IsGenericParameter) return null;
            if (type.Namespace == "NOPE.Runtime.Core.Result" && type.Name == "Result`2") return Result;
            if (type.Namespace == "NOPE.Runtime.Core.Maybe" && type.Name == "Maybe`1") return Maybe;
            return null;
        }

        private static Type Unwrap(Type type)
        {
            if (type.IsByRef) type = type.GetElementType();
            while (type.IsGenericType)
            {
                var definition = type.GetGenericTypeDefinition();
                if (definition.Name is "Task`1" or "ValueTask`1" or "IEnumerable`1" or "UniTask`1" or "Awaitable`1")
                {
                    type = type.GetGenericArguments()[0];
                    continue;
                }

                return definition;
            }

            return type;
        }
    }
}
