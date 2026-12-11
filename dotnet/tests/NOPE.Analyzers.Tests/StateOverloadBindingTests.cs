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
    /// Where a call with a state binds when user code has its own extension method of that shape (#81): a
    /// Map(state, selector) on Result and a ToResultWith(state, errorFactory) on Maybe. Until #81 NOPE had no method
    /// that takes these calls, so the compiler always went on to the user's. Now it competes with NOPE's exactly as a
    /// user's own TapError does (<see cref="ParityOperatorBindingTests"/>, #91): the user's keeps the call where the
    /// compiler finds it first; the same parameters imported at the same level are CS0121; and in three layouts the call
    /// moves to NOPE's without an error or a warning: NOPE's namespaces imported inside the caller's namespace block
    /// with the user's helper further out, and at the same level a helper that needs a default value or takes the
    /// receiver as in. The CHANGELOG and behavior-contract.md (section 10) say so. Map stands for the 16 state overloads
    /// that add a parameter to an existing name; ToResultWith is the one new name. C# 9, on Roslyn 3.8, 4.3 and 5.6.
    /// </summary>
    [TestFixture]
    public class StateOverloadBindingTests
    {
        private static readonly Regex Marker = new Regex(@"//\s*expect\s+(CS\d{4})\s*$", RegexOptions.CultureInvariant);

        private static readonly string[] Nope = { "NOPE.Runtime.Core.Result.ResultExtensions", "NOPE.Runtime.Core.Maybe.MaybeExtensions" };

        private const string NopeUsings = @"
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
";

        private const string NopeUsingsInside = @"
    using NOPE.Runtime.Core.Maybe;
    using NOPE.Runtime.Core.Result;
";

        // A user's own helpers with NOPE's parameters. Pasted into each case.
        private const string UserHelpers = @"
    internal static class UserState
    {
        public static Result<TNew, E> Map<T, TNew, E, TState>(this Result<T, E> result, TState state, System.Func<T, TState, TNew> selector) => default;

        public static Result<T, E> ToResultWith<T, E, TState>(this Maybe<T> maybe, TState state, System.Func<TState, E> errorFactory) => default;
    }
";

        // The same helpers with one more optional parameter.
        private const string UserHelpersWithOptionalParameters = @"
    internal static class UserState
    {
        public static Result<TNew, E> Map<T, TNew, E, TState>(this Result<T, E> result, TState state, System.Func<T, TState, TNew> selector, string step = null) => default;

        public static Result<T, E> ToResultWith<T, E, TState>(this Maybe<T> maybe, TState state, System.Func<TState, E> errorFactory, bool log = true) => default;
    }
";

        // Map, then ToResultWith.
        private const string Calls = @"
    public static class Game
    {
        public static bool Use(Result<int, string> result, Maybe<int> maybe)
        {
            var mapped = result.Map(2, (x, bonus) => x + bonus);
            var found = maybe.ToResultWith(""id 7"", id => ""missing "" + id);
            return mapped.IsSuccess && found.IsSuccess;
        }
    }
";

        [Test]
        public void StateCalls_OnlyNopeImported_BindToNopesOverloads()
        {
            var compilation = Compile(NopeUsings + @"
namespace Game
{" + Calls + @"}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundCalls(compilation), Is.EqualTo(Nope));
        }

        [Test]
        public void StateCalls_AUserHelperThatTheCompilerFindsFirst_KeepsTheCall()
        {
            // The caller's namespace, NOPE's namespaces imported at the top of the file.
            var callersNamespace = Compile(NopeUsings + @"
namespace Game
{" + UserHelpers + Calls + @"}
");
            // An enclosing namespace, NOPE's namespaces imported at the top of the file.
            var enclosing = Compile(NopeUsings + @"
namespace Game
{" + UserHelpers + @"}

namespace Game.Battle
{" + Calls + @"}
");
            // The global namespace, NOPE's namespaces imported at the top of the file.
            var global = Compile(NopeUsings + UserHelpers + @"
namespace Game
{" + Calls + @"}
");
            // Another namespace imported inside the caller's block, NOPE's namespaces at the top of the file.
            var importedInside = Compile(NopeUsings + @"
namespace Helpers
{" + UserHelpers + @"}

namespace Game
{
    using Helpers;
" + Calls + @"}
");

            Assert.That(Errors(callersNamespace), Is.Empty, "the caller's namespace");
            Assert.That(BoundCalls(callersNamespace), Is.EqualTo(Enumerable.Repeat("Game.UserState", 2)), "the caller's namespace");
            Assert.That(Errors(enclosing), Is.Empty, "an enclosing namespace");
            Assert.That(BoundCalls(enclosing), Is.EqualTo(Enumerable.Repeat("Game.UserState", 2)), "an enclosing namespace");
            Assert.That(Errors(global), Is.Empty, "the global namespace");
            Assert.That(BoundCalls(global), Is.EqualTo(Enumerable.Repeat("UserState", 2)), "the global namespace");
            Assert.That(Errors(importedInside), Is.Empty, "imported inside the caller's block");
            Assert.That(BoundCalls(importedInside), Is.EqualTo(Enumerable.Repeat("Helpers.UserState", 2)), "imported inside the caller's block");
        }

        [Test]
        public void StateCalls_AUserHelperWithTheSameParameters_ImportedAtTheSameLevelAsNope_IsCS0121()
        {
            const string Marked = @"
    public static class Game
    {
        public static void Use(Result<int, string> result, Maybe<int> maybe)
        {
            result.Map(2, (x, bonus) => x + bonus); // expect CS0121
            maybe.ToResultWith(""id 7"", id => ""missing "" + id); // expect CS0121
        }
    }
";
            var top = Compile(NopeUsings + @"
using Helpers;

namespace Helpers
{" + UserHelpers + @"}

namespace Game
{" + Marked + @"}
");
            var usingStatic = Compile(NopeUsings + @"
using static Helpers.UserState;

namespace Helpers
{" + UserHelpers + @"}

namespace Game
{" + Marked + @"}
");

            Assert.That(Errors(top), Is.EqualTo(Expected(top)), "both imported at the top of the file");
            Assert.That(Errors(usingStatic), Is.EqualTo(Expected(usingStatic)), "the helper imported by using static");
        }

        [Test]
        public void StateCalls_NopeImportedInsideTheCallersNamespaceBlock_BindToNope_BeforeAUserHelperOfAnOuterScope()
        {
            // The user's helper in an enclosing namespace.
            var enclosing = Compile(NopeUsings + @"
namespace Game
{" + UserHelpers + @"}

namespace Game.Battle
{" + NopeUsingsInside + Calls + @"}
");
            // The user's helper in the global namespace.
            var global = Compile(NopeUsings + UserHelpers + @"
namespace Game
{" + NopeUsingsInside + Calls + @"}
");
            // The user's helper imported at the top of the file.
            var fileLevel = Compile(@"
using Helpers;

namespace Helpers
{" + NopeUsingsInside + UserHelpers + @"}

namespace Game
{" + NopeUsingsInside + Calls + @"}
");

            Assert.That(Errors(enclosing), Is.Empty, "the user's helper in an enclosing namespace");
            Assert.That(BoundCalls(enclosing), Is.EqualTo(Nope), "the user's helper in an enclosing namespace");
            Assert.That(Errors(global), Is.Empty, "the user's helper in the global namespace");
            Assert.That(BoundCalls(global), Is.EqualTo(Nope), "the user's helper in the global namespace");
            Assert.That(Errors(fileLevel), Is.Empty, "the user's helper imported at the top of the file");
            Assert.That(BoundCalls(fileLevel), Is.EqualTo(Nope), "the user's helper imported at the top of the file");
        }

        [Test]
        public void StateCalls_AUserHelperThatNeedsADefaultValue_AtTheSameLevelAsNope_LosesToNope()
        {
            var compilation = Compile(NopeUsings + @"
using Helpers;

namespace Helpers
{" + UserHelpersWithOptionalParameters + @"}

namespace Game
{" + Calls + @"}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundCalls(compilation), Is.EqualTo(Nope));
        }

        [Test]
        public void StateCalls_AUserHelperThatTakesTheReceiverAsIn_AtTheSameLevelAsNope_LosesToNope()
        {
            var inHelpers = UserHelpers.Replace("(this Result<T, E> result", "(this in Result<T, E> result").Replace("(this Maybe<T> maybe", "(this in Maybe<T> maybe");
            Assert.That(Regex.Matches(inHelpers, @"\(this in ").Count, Is.EqualTo(2), "every helper takes the receiver as in");

            var top = Compile(NopeUsings + @"
using Helpers;

namespace Helpers
{" + inHelpers + @"}

namespace Game
{" + Calls + @"}
");

            Assert.That(Errors(top), Is.Empty);
            Assert.That(BoundCalls(top), Is.EqualTo(Nope));
        }

        private static CSharpCompilation Compile(string source)
        {
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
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

        /// <summary>The type that declares the method each call of Map and ToResultWith binds to, in source order.</summary>
        private static List<string> BoundCalls(CSharpCompilation compilation)
        {
            var names = new HashSet<string> { "Map", "ToResultWith" };
            var tree = compilation.SyntaxTrees.Single();
            var model = compilation.GetSemanticModel(tree);
            return tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(call => call.Expression is MemberAccessExpressionSyntax access && names.Contains(access.Name.Identifier.ValueText))
                .OrderBy(call => call.SpanStart)
                .Select(call => (model.GetSymbolInfo(call).Symbol as IMethodSymbol)?.ContainingType.ToDisplayString() ?? "(nothing)")
                .ToList();
        }
    }
}
