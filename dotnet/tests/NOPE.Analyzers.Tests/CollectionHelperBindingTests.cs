using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// Where the calls of <c>TryFind</c>, <c>Combine</c> and <c>CombineValues</c> bind after #103. #103 adds
    /// <c>TryFind</c> for <c>Dictionary&lt;TKey, TValue&gt;</c> and for <c>IReadOnlyDictionary&lt;TKey, TValue&gt;</c>
    /// (the second takes its key as <c>in</c>), and <c>Combine</c> / <c>CombineValues</c> for
    /// <c>IReadOnlyList&lt;Result&lt;T, E&gt;&gt;</c>.
    /// <list type="bullet">
    /// <item>A <c>Dictionary</c>, or a class derived from it, binds to the new <c>Dictionary</c> overload. Before #103 it
    /// bound to the <c>IDictionary</c> overload, which calls the same <c>TryGetValue</c>.</item>
    /// <item>A type that implements both <c>IDictionary</c> and <c>IReadOnlyDictionary</c> but is not a <c>Dictionary</c>
    /// keeps the <c>IDictionary</c> overload, without CS0121. Examples are <c>SortedDictionary</c>,
    /// <c>ConcurrentDictionary</c>, <c>ReadOnlyDictionary</c>, <c>SortedList</c> and a user's own class. Neither
    /// interface conversion is better, so the compiler compares the key parameters. For a key passed without
    /// <c>in</c>, a by-value parameter is better than an <c>in</c> parameter. With a by-value key on both overloads,
    /// every such call would be CS0121.</item>
    /// <item>A user's own <c>TryFind(this Dictionary&lt;K, V&gt;, K)</c> imported at the same level as NOPE's namespace
    /// is CS0121. A user's own <c>TryFind(this IReadOnlyDictionary&lt;K, V&gt;, K)</c> keeps the call, for the same
    /// <c>in</c> reason.</item>
    /// <item>An array, <c>null</c> and the arguments of an expanded call keep the <c>params</c> overloads of
    /// <c>Combine</c> / <c>CombineValues</c>. An array converts to <c>IReadOnlyList</c>, but not the other way, so the
    /// array parameter is the better target. A list binds to the new overloads; before #103 it did not compile.</item>
    /// </list>
    /// Compiled at C# 9 (Unity's level) on Roslyn 3.8, 4.3 and 5.6 (build/NOPE.AnalyzerTests.targets), against
    /// NOPE.Runtime with UniTask. Suite/Collections/TryFindOverloadTests and Suite/Combine/CombineListTests run the
    /// runtime half of these pins in every Unity build.
    /// </summary>
    [TestFixture]
    public class CollectionHelperBindingTests
    {
        private static readonly Regex Marker = new Regex(@"//\s*expect\s+(CS\d{4})\s*$", RegexOptions.CultureInvariant);

        private const string ByInterface = "TryFind(IDictionary<TKey, TValue>, TKey)";
        private const string ByDictionary = "TryFind(Dictionary<TKey, TValue>, TKey)";
        private const string ByReadOnly = "TryFind(IReadOnlyDictionary<TKey, TValue>, in TKey)";
        private const string CombineArray = "Combine(params Result<Unit, E>[])";
        private const string CombineList = "Combine(IReadOnlyList<Result<T, E>>)";
        private const string ValuesArray = "CombineValues(params Result<T, E>[])";
        private const string ValuesList = "CombineValues(IReadOnlyList<Result<T, E>>)";

        // A type of the user's that implements both interfaces, as a hand-written dictionary does.
        private const string Both = @"
    public sealed class Both : IDictionary<int, string>, IReadOnlyDictionary<int, string>
    {
        public string this[int key] { get => null; set { } }
        public ICollection<int> Keys => null;
        public ICollection<string> Values => null;
        IEnumerable<int> IReadOnlyDictionary<int, string>.Keys => null;
        IEnumerable<string> IReadOnlyDictionary<int, string>.Values => null;
        public int Count => 0;
        public bool IsReadOnly => false;
        public void Add(int key, string value) { }
        public void Add(KeyValuePair<int, string> item) { }
        public void Clear() { }
        public bool Contains(KeyValuePair<int, string> item) => false;
        public bool ContainsKey(int key) => false;
        public void CopyTo(KeyValuePair<int, string>[] array, int arrayIndex) { }
        public IEnumerator<KeyValuePair<int, string>> GetEnumerator() => null;
        public bool Remove(int key) => false;
        public bool Remove(KeyValuePair<int, string> item) => false;
        public bool TryGetValue(int key, out string value) { value = null; return false; }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
    }

    public class Derived : Dictionary<int, string>
    {
    }
";

        [Test]
        public void TryFind_EachReceiver_BindsToTheExpectedOverload_WithoutCS0121()
        {
            var compilation = Compile(@"
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using NOPE.Runtime.Core.Maybe;

namespace Game
{" + Both + @"
    public static class Calls
    {
        public static void Use(int key)
        {
            var dictionary = new Dictionary<int, string>();
            IDictionary<int, string> asInterface = dictionary;
            IReadOnlyDictionary<int, string> asReadOnly = dictionary;
            dictionary.TryFind(key);
            new Derived().TryFind(key);
            asInterface.TryFind(key);
            asReadOnly.TryFind(key);
            asReadOnly.TryFind(in key);
            new SortedDictionary<int, string>().TryFind(key);
            new ConcurrentDictionary<int, string>().TryFind(key);
            new ReadOnlyDictionary<int, string>(dictionary).TryFind(key);
            new SortedList<int, string>().TryFind(key);
            new Both().TryFind(key);
            MaybeDictionaryExtensions.TryFind(new SortedDictionary<int, string>(), key);
            MaybeDictionaryExtensions.TryFind(new Both(), 1);
            Func<Dictionary<int, string>, int, Maybe<string>> byDictionary = MaybeDictionaryExtensions.TryFind;
            Func<SortedDictionary<int, string>, int, Maybe<string>> bySorted = MaybeDictionaryExtensions.TryFind;
            Func<Both, int, Maybe<string>> byBoth = MaybeDictionaryExtensions.TryFind;
        }
    }
}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundCalls(compilation, "TryFind"), Is.EqualTo(new[]
            {
                ByDictionary, ByDictionary, ByInterface, ByReadOnly, ByReadOnly,
                ByInterface, ByInterface, ByInterface, ByInterface, ByInterface,
                ByInterface, ByInterface,
            }));
            Assert.That(BoundMethodGroups(compilation, "TryFind"), Is.EqualTo(new[] { ByDictionary, ByInterface, ByInterface }));
        }

        [Test]
        public void TryFind_WithAByValueKeyOnBothOverloads_WouldBeCS0121()
        {
            // The reason for `in`: the same receivers against two by-value overloads. This compiles the shape #103
            // rejected, with stand-ins for NOPE's two overloads, so that the comment on the overload stays true.
            var compilation = Compile(@"
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Game
{" + Both + @"
    public static class StandIns
    {
        public static int Find<TKey, TValue>(this IDictionary<TKey, TValue> dict, TKey key) => 1;

        public static int Find<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dict, TKey key) => 2;
    }

    public static class Calls
    {
        public static void Use(int key)
        {
            new SortedDictionary<int, string>().Find(key); // expect CS0121
            new ConcurrentDictionary<int, string>().Find(key); // expect CS0121
            new ReadOnlyDictionary<int, string>(new Dictionary<int, string>()).Find(key); // expect CS0121
            new SortedList<int, string>().Find(key); // expect CS0121
            new Both().Find(key); // expect CS0121
        }
    }
}
");

            Assert.That(Errors(compilation), Is.EqualTo(Expected(compilation)));
        }

        [Test]
        public void TryFind_AUsersOwnDictionaryOverload_AtTheSameLevel_IsCS0121()
        {
            var compilation = Compile(@"
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using UserHelpers;

namespace UserHelpers
{
    public static class Lookups
    {
        public static Maybe<TValue> TryFind<TKey, TValue>(this Dictionary<TKey, TValue> dict, TKey key) => default;
    }
}

namespace Game
{
    public static class Calls
    {
        public static void Use(Dictionary<int, string> dictionary, IDictionary<int, string> asInterface)
        {
            dictionary.TryFind(1); // expect CS0121
            asInterface.TryFind(1);
        }
    }
}
");

            Assert.That(Errors(compilation), Is.EqualTo(Expected(compilation)));
        }

        [Test]
        public void TryFind_AUsersOwnReadOnlyOverload_KeepsTheCall()
        {
            // At the same level: the user's by-value key is better than NOPE's `in` key. In the caller's namespace: the
            // compiler finds the user's first. Either way the call keeps the method it had before #103.
            var sameLevel = Compile(@"
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using UserHelpers;

namespace UserHelpers
{
    public static class Lookups
    {
        public static Maybe<TValue> TryFind<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dict, TKey key) => default;
    }
}

namespace Game
{
    public static class Calls
    {
        public static void Use(IReadOnlyDictionary<int, string> asReadOnly)
        {
            asReadOnly.TryFind(1);
        }
    }
}
");
            var callersNamespace = Compile(@"
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;

namespace Game
{
    public static class Lookups
    {
        public static Maybe<TValue> TryFind<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dict, TKey key) => default;
    }

    public static class Calls
    {
        public static void Use(IReadOnlyDictionary<int, string> asReadOnly)
        {
            asReadOnly.TryFind(1);
        }
    }
}
");

            Assert.That(Errors(sameLevel), Is.Empty);
            Assert.That(BoundTypes(sameLevel, "TryFind"), Is.EqualTo(new[] { "UserHelpers.Lookups" }));
            Assert.That(Errors(callersNamespace), Is.Empty);
            Assert.That(BoundTypes(callersNamespace, "TryFind"), Is.EqualTo(new[] { "Game.Lookups" }));
        }

        [Test]
        public void TryFind_AUsersOwnReadOnlyOverload_SearchedAfterNopes_StopsBeingCalled()
        {
            // The one silent change of #103, as in #91: `using NOPE.Runtime.Core.Maybe;` inside the caller's
            // namespace block (StyleCop's SA1200 layout) is searched before the global namespace and the file's own
            // `using`s. Before #103 NOPE had no TryFind for an IReadOnlyDictionary receiver, so the search went on
            // and found the user's; now it stops at NOPE's. A receiver typed as IDictionary or Dictionary already
            // stopped at NOPE's before #103.
            var compilation = Compile(@"
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;

public static class GlobalLookups
{
    public static Maybe<TValue> TryFind<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dict, TKey key) => default;
}

namespace Game
{
    using NOPE.Runtime.Core.Maybe;

    public static class Calls
    {
        public static void Use(IReadOnlyDictionary<int, string> asReadOnly)
        {
            asReadOnly.TryFind(1);
        }
    }
}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(
                BoundTypes(compilation, "TryFind"),
                Is.EqualTo(new[] { "NOPE.Runtime.Core.Maybe.MaybeDictionaryExtensions" }));
        }

        [Test]
        public void TryFind_BothUsingsInsideTheNamespaceBlock_KeepTheUsersReadOnlyOverload()
        {
            // StyleCop's SA1200 layout with both namespaces imported inside the block: the same level, as both at the
            // top of the file. Only NOPE's `using` in an inner scope relative to the helper's moves the call (the test
            // above). CSharpFunctionalExtensions' TryFind has the helper's signature; the guides document this table.
            var compilation = Compile(@"
using System.Collections.Generic;

namespace UserHelpers
{
    public static class Lookups
    {
        public static NOPE.Runtime.Core.Maybe.Maybe<TValue> TryFind<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dict, TKey key) => default;
    }
}

namespace Game
{
    using NOPE.Runtime.Core.Maybe;
    using UserHelpers;

    public static class Calls
    {
        public static void Use(IReadOnlyDictionary<int, string> asReadOnly, Dictionary<int, string> dictionary)
        {
            asReadOnly.TryFind(1);
            dictionary.TryFind(1);
        }
    }
}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(
                BoundTypes(compilation, "TryFind"),
                Is.EqualTo(new[] { "UserHelpers.Lookups", "NOPE.Runtime.Core.Maybe.MaybeDictionaryExtensions" }));
        }

        [Test]
        public void TryFind_OnADictionary_WithAReadOnlyOverloadAtTheSameLevel_NowCompiles()
        {
            // CSharpFunctionalExtensions' TryFind takes an IReadOnlyDictionary. Imported at the same level as NOPE's
            // namespace, a Dictionary receiver was CS0121 before #103 (neither interface conversion is better). The
            // Dictionary overload is better than both, so the call now compiles and binds NOPE's. An
            // IReadOnlyDictionary receiver keeps the user's (TryFind_AUsersOwnReadOnlyOverload_KeepsTheCall).
            var compilation = Compile(@"
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using UserHelpers;

namespace UserHelpers
{
    public static class Lookups
    {
        public static Maybe<TValue> TryFind<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dict, TKey key) => default;
    }
}

namespace Game
{
    public static class Calls
    {
        public static void Use(Dictionary<int, string> dictionary)
        {
            dictionary.TryFind(1);
        }
    }
}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(
                BoundTypes(compilation, "TryFind"),
                Is.EqualTo(new[] { "NOPE.Runtime.Core.Maybe.MaybeDictionaryExtensions" }));
            Assert.That(BoundCalls(compilation, "TryFind"), Is.EqualTo(new[] { ByDictionary }));
        }

        [Test]
        public void Combine_ArraysNullAndArguments_KeepTheParamsOverloads_ListsBindTheNewOnes()
        {
            var compilation = Compile(@"
using System.Collections.Generic;
using System.Collections.ObjectModel;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;

namespace Game
{
    public static class Calls
    {
        public static void Use(Result<Unit, string> u, Result<int, string> r)
        {
            var units = new[] { u, u };
            var values = new[] { r, r };
            Result.Combine(units);
            Result.Combine(new[] { u, u });
            Result.Combine(u, u, u, u, u, u);
            Result.Combine(u);
            Result.Combine((Result<Unit, string>[])null);
            Result.Combine(new List<Result<Unit, string>> { u });
            Result.Combine(new List<Result<int, string>> { r });
            Result.Combine(values);
            Result.Combine(new ReadOnlyCollection<Result<Unit, string>>(units));
            Result.Combine((IReadOnlyList<Result<Unit, string>>)null);
            Result.CombineValues(values);
            Result.CombineValues(new[] { r, r });
            Result.CombineValues(r, r, r, r, r, r);
            Result.CombineValues(r);
            Result.CombineValues((Result<int, string>[])null);
            Result.CombineValues(new List<Result<int, string>> { r });
            Result.CombineValues((IReadOnlyList<Result<int, string>>)values);
        }
    }
}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundCalls(compilation, "Combine", "CombineValues"), Is.EqualTo(new[]
            {
                CombineArray, CombineArray, CombineArray, CombineArray, CombineArray,
                CombineList, CombineList, CombineList, CombineList, CombineList,
                ValuesArray, ValuesArray, ValuesArray, ValuesArray, ValuesArray,
                ValuesList, ValuesList,
            }));
        }

        [Test]
        public void Combine_AnUntypedNull_IsCS0121AsOnDevelop()
        {
            // With a backend, an untyped null fits the synchronous params array and the backend's params array of
            // tasks equally well: CS0121 since 1.0, before #103 and after it. #103's list overload is not part of it:
            // Combine's has two type parameters, and for CombineValues an array is the better target than
            // IReadOnlyList. Without a backend (NOPE.Runtime.Plain) the call binds the synchronous params overload;
            // Suite/Combine/CombineListTests pins a typed null array, which binds it with or without a backend.
            var compilation = Compile(@"
using NOPE.Runtime.Core.Result;

namespace Game
{
    public static class Calls
    {
        public static void Use()
        {
            Result.Combine<string>(null); // expect CS0121
            Result.CombineValues<int, string>(null); // expect CS0121
        }
    }
}
");

            Assert.That(Errors(compilation), Is.EqualTo(Expected(compilation)));
            var messages = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .Select(diagnostic => diagnostic.GetMessage()).ToList();
            Assert.That(messages, Has.All.Contains("params Cysharp.Threading.Tasks.UniTask<").Or.All.Contains("params UniTask<"));
            Assert.That(messages, Has.None.Contains("IReadOnlyList"));
        }

        [Test]
        public void Combine_TwoToFiveArguments_KeepTheFixedArityOverloads()
        {
            var compilation = Compile(@"
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;

namespace Game
{
    public static class Calls
    {
        public static void Use(Result<Unit, string> u, Result<int, string> r)
        {
            Result.Combine(u, u);
            Result.Combine(r, r, r, r, r);
            Result.CombineValues(r, r);
            Result.CombineValues(r, r, r, r, r);
        }
    }
}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundCalls(compilation, "Combine", "CombineValues"), Is.EqualTo(new[]
            {
                "Combine(Result<T1, E>, Result<T2, E>)",
                "Combine(Result<T1, E>, Result<T2, E>, Result<T3, E>, Result<T4, E>, Result<T5, E>)",
                "CombineValues(Result<T1, E>, Result<T2, E>)",
                "CombineValues(Result<T1, E>, Result<T2, E>, Result<T3, E>, Result<T4, E>, Result<T5, E>)",
            }));
        }

        [Test]
        public void Combine_ACollectionExpression_KeepsTheParamsOverloads()
        {
            // C# 12, not Unity's level: a collection expression converts to the array and to IReadOnlyList, and the
            // array is the better conversion. Compilers without C# 12 (Roslyn 3.8, 4.3) cannot parse it.
            const string source = @"
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;

namespace Game
{
    public static class Calls
    {
        public static void Use(Result<Unit, string> u, Result<int, string> r)
        {
            Result.Combine([u, u]);
            Result.CombineValues([r, r]);
        }
    }
}
";
            var newest = LanguageVersionFacts.MapSpecifiedToEffectiveVersion(LanguageVersion.Latest);
            if ((int)newest < 1200)
            {
                Assert.That(Errors(Compile(source, newest)), Is.Not.Empty);
                return;
            }

            var compilation = Compile(source, newest);
            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundCalls(compilation, "Combine", "CombineValues"), Is.EqualTo(new[] { CombineArray, ValuesArray }));
        }

        private static CSharpCompilation Compile(string source, LanguageVersion language = LanguageVersion.CSharp9)
        {
            var parse = new CSharpParseOptions(language);
            return CSharpCompilation.Create("Game", new[] { CSharpSyntaxTree.ParseText(source, parse, "Game.cs") },
                References.All, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        }

        /// <summary>"line code" of every error, 1-based, in source order.</summary>
        private static List<string> Errors(CSharpCompilation compilation)
        {
            return compilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
                .Select(diagnostic => (diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1) + " " + diagnostic.Id)
                .ToList();
        }

        /// <summary>"line code" of every <c>// expect CSxxxx</c> marker.</summary>
        private static List<string> Expected(CSharpCompilation compilation)
        {
            var lines = compilation.SyntaxTrees.Single().GetText().Lines;
            return lines.Select(line => Marker.Match(line.ToString()))
                .Select((match, index) => match.Success ? (index + 1) + " " + match.Groups[1].Value : null)
                .Where(entry => entry != null)
                .ToList();
        }

        /// <summary>NOPE's method each call of these names binds to, as <c>Name(parameter types)</c>, in source order.</summary>
        private static List<string> BoundCalls(CSharpCompilation compilation, params string[] names)
        {
            var model = compilation.GetSemanticModel(compilation.SyntaxTrees.Single());
            return Calls(compilation, names)
                .Select(call => Signature(model.GetSymbolInfo(call).Symbol as IMethodSymbol))
                .ToList();
        }

        /// <summary>The type that declares the method each call of this name binds to, in source order.</summary>
        private static List<string> BoundTypes(CSharpCompilation compilation, string name)
        {
            var model = compilation.GetSemanticModel(compilation.SyntaxTrees.Single());
            return Calls(compilation, name)
                .Select(call => (model.GetSymbolInfo(call).Symbol as IMethodSymbol)?.ContainingType.ToDisplayString() ?? "(nothing)")
                .ToList();
        }

        /// <summary>NOPE's method each method group of this name converts to, in source order.</summary>
        private static List<string> BoundMethodGroups(CSharpCompilation compilation, string name)
        {
            var tree = compilation.SyntaxTrees.Single();
            var model = compilation.GetSemanticModel(tree);
            return tree.GetRoot().DescendantNodes().OfType<MemberAccessExpressionSyntax>()
                .Where(access => access.Name.Identifier.ValueText == name && !(access.Parent is InvocationExpressionSyntax))
                .OrderBy(access => access.SpanStart)
                .Select(access => Signature(model.GetSymbolInfo(access).Symbol as IMethodSymbol))
                .ToList();
        }

        private static IEnumerable<InvocationExpressionSyntax> Calls(CSharpCompilation compilation, params string[] names)
        {
            return compilation.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(call => call.Expression is MemberAccessExpressionSyntax access && names.Contains(access.Name.Identifier.ValueText))
                .OrderBy(call => call.SpanStart);
        }

        private static string Signature(IMethodSymbol method)
        {
            if (method == null) return "(nothing)";
            var definition = (method.ReducedFrom ?? method).OriginalDefinition;
            var parameters = definition.Parameters.Select(parameter =>
                (parameter.IsParams ? "params " : "") + (parameter.RefKind == RefKind.In ? "in " : "")
                + parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
            return definition.Name + "(" + string.Join(", ", parameters) + ")";
        }
    }
}
