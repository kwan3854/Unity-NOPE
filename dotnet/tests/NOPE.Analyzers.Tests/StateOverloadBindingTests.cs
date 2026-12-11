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
    /// receiver as in; at the same level a helper that takes the receiver by ref is CS0121. A fourth layout: a helper
    /// whose state parameter has a concrete type (a class, an interface, object, long) is never CS0121 at the same
    /// level; it keeps an argument of exactly that type and loses one that needs a conversion to NOPE's overload,
    /// silently, while its own parameter names or a static call keep it. The CHANGELOG and behavior-contract.md
    /// (section 10) say so. Map stands for the 16 state overloads that add a parameter to an existing name;
    /// ToResultWith is the one new name. C# 9, on Roslyn 3.8, 4.3 and 5.6.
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

        // A user's helpers whose state parameter has a concrete type, the shape such a helper had before #81, named
        // after their own parameters (not NOPE's), with the types they take.
        private const string ConcreteStateHelpers = @"
    public class Ctx { public int Gold; }
    public class DerivedCtx : Ctx { }
    public interface ILog { void Write(string text); }
    public class ConsoleLog : ILog { public void Write(string text) { } }

    public static class UserState
    {
        public static Result<TNew, E> Map<T, TNew, E>(this Result<T, E> result, Ctx ctx, System.Func<T, Ctx, TNew> project) => default;

        public static Result<T, E> Tap<T, E>(this Result<T, E> result, ILog log, System.Action<T, ILog> write) => result;

        public static Result<T, E> TapError<T, E>(this Result<T, E> result, object owner, System.Action<E, object> onError) => result;

        public static Result<T, E> Ensure<T, E>(this Result<T, E> result, long limit, System.Func<T, long, bool> check, E error) => result;

        public static Maybe<T> Where<T>(this Maybe<T> maybe, Ctx ctx, System.Func<T, Ctx, bool> keep) => maybe;

        public static Result<T, string> ToResultWith<T>(this Maybe<T> maybe, Ctx ctx, System.Func<Ctx, string> describe) => default;
    }
";

        // Each helper with an argument of exactly its parameter's type, then with one that needs a conversion (a
        // subclass, an interface's implementation, a class or a string for object, an int for long), then the
        // remedies: the helper's own parameter names, and a static call.
        private const string ConcreteStateCalls = @"
    public static class Game
    {
        public static void Use(Result<int, string> r, Maybe<int> m, Ctx ctx, DerivedCtx derived, ILog log, ConsoleLog console, object owner)
        {
            r.Map(ctx, (x, c) => x + c.Gold);
            r.Map((Ctx)null, (x, c) => x);
            r.Tap(log, (x, l) => l.Write(""tap""));
            r.TapError(owner, (e, o) => { });
            r.Ensure(10L, (x, limit) => x < limit, ""too big"");
            m.Where(ctx, (x, c) => x > c.Gold);
            m.ToResultWith(ctx, c => ""missing"");

            r.Map(derived, (x, c) => x + c.Gold);
            r.Tap(console, (x, l) => l.Write(""tap""));
            r.TapError(ctx, (e, o) => { });
            r.TapError(""owner"", (e, o) => { });
            r.Ensure(10, (x, limit) => x < limit, ""too big"");
            m.Where(derived, (x, c) => x > c.Gold);
            m.ToResultWith(derived, c => ""missing"");

            r.Map(ctx: derived, project: (x, c) => x + c.Gold);
            r.TapError(owner: ""owner"", onError: (e, o) => { });
            UserState.Map(r, derived, (x, c) => x + c.Gold);
        }
    }
";

        private static readonly string[] ConcreteStateNames = { "Map", "Tap", "TapError", "Ensure", "Where", "ToResultWith" };

        [Test]
        public void StateCalls_AUserHelperWithAConcreteStateType_AtTheSameLevelAsNope_KeepsExactArguments_AndLosesConvertedOnes()
        {
            // The layout where a helper with NOPE's own parameters is CS0121: both imported at the top of the file.
            // A concrete state type is never CS0121 there. With an argument of exactly that type the helper wins (it
            // is less generic); with any conversion NOPE's overload wins, without a diagnostic, because it infers
            // TState as the argument's own type, an identity conversion. The fourth layout (behavior-contract.md,
            // section 10).
            var compilation = Compile(NopeUsings + @"
using Helpers;

namespace Helpers
{" + ConcreteStateHelpers + @"}

namespace Game
{" + ConcreteStateCalls + @"}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning), Is.Empty, "silent");
            var bound = BoundMethods(compilation, ConcreteStateNames).Select(method => method?.ContainingType.ToDisplayString() ?? "(nothing)").ToList();
            const string User = "Helpers.UserState";
            const string Result = "NOPE.Runtime.Core.Result.ResultExtensions";
            Assert.That(bound.Take(7), Is.EqualTo(Enumerable.Repeat(User, 7)), "an argument of exactly the helper's type");
            Assert.That(bound.Skip(7).Take(7), Is.EqualTo(new[]
            {
                Result, Result, Result, Result, Result, "NOPE.Runtime.Core.Maybe.MaybeWhereExtensions", "NOPE.Runtime.Core.Maybe.MaybeExtensions",
            }), "an argument that needs a conversion");
            Assert.That(bound.Skip(14), Is.EqualTo(Enumerable.Repeat(User, 3)), "the helper's own parameter names, or a static call");
        }

        [Test]
        public void StateCalls_AUserHelperWithAConcreteStateType_ThatTheCompilerFindsFirst_KeepsEveryCall()
        {
            var compilation = Compile(NopeUsings + @"
namespace Game
{" + ConcreteStateHelpers + ConcreteStateCalls + @"}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundMethods(compilation, ConcreteStateNames).Select(method => method?.ContainingType.ToDisplayString()), Is.EqualTo(Enumerable.Repeat("Game.UserState", 17)));
        }

        [Test]
        public void StateCalls_AUserHelperWithNopesParameters_ThatTakesTheReceiverByRef_AtTheSameLevelAsNope_IsCS0121()
        {
            var compilation = Compile(NopeUsings + @"
using Helpers;

namespace Helpers
{
    internal static class UserRefState
    {
        public static Result<TNew, E> Map<T, TNew, E, TState>(this ref Result<T, E> result, TState state, System.Func<T, TState, TNew> selector) => default;
    }
}

namespace Game
{
    public static class Game
    {
        public static void Use(Result<int, string> result)
        {
            result.Map(2, (x, bonus) => x + bonus); // expect CS0121
        }
    }
}
");

            Assert.That(Errors(compilation), Is.EqualTo(Expected(compilation)));
        }

        internal static CSharpCompilation Compile(string source)
        {
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
            return CSharpCompilation.Create("Game", new[] { CSharpSyntaxTree.ParseText(source, parse, "Game.cs") },
                References.All, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        }

        /// <summary>"line code" of every error, 1-based, in source order.</summary>
        internal static List<string> Errors(CSharpCompilation compilation)
        {
            return compilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
                .Select(diagnostic => (diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1) + " " + diagnostic.Id)
                .ToList();
        }

        /// <summary>"line code" of every <c>// expect CSxxxx</c> marker.</summary>
        internal static List<string> Expected(CSharpCompilation compilation)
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
            return BoundMethods(compilation, "Map", "ToResultWith").Select(method => method?.ContainingType.ToDisplayString() ?? "(nothing)").ToList();
        }

        /// <summary>The method each call of the given names binds to (null when it binds none), in source order.</summary>
        internal static List<IMethodSymbol> BoundMethods(CSharpCompilation compilation, params string[] names)
        {
            var tree = compilation.SyntaxTrees.Single();
            var model = compilation.GetSemanticModel(tree);
            return tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(call => call.Expression is MemberAccessExpressionSyntax access && names.Contains(access.Name.Identifier.ValueText))
                .OrderBy(call => call.SpanStart)
                .Select(call => model.GetSymbolInfo(call).Symbol as IMethodSymbol)
                .ToList();
        }
    }
}
