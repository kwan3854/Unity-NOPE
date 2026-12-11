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
    /// Where a call of TapError, Check, EnsureWith or GetValueOrDefault on a Result binds when user code has its own
    /// extension method of that name (#91). NOPE's are extension methods in NOPE.Runtime.Core.Result, as every NOPE
    /// operator is. The compiler searches outward from the call, and at each level it looks at the namespace's own types
    /// first, then at the using directives of that namespace block. The first level that has an applicable method of the
    /// name decides, and within it overload resolution:
    /// <list type="bullet">
    /// <item>the user's method in the caller's namespace (NOPE's namespace imported at the top of the file or inside the
    /// block), or, with NOPE's namespace imported at the top of the file, in an enclosing namespace, in the global
    /// namespace or imported inside the caller's namespace block: the user's;</item>
    /// <item>the user's method with the same parameters, imported at the same level as NOPE's namespace (also by
    /// using static): CS0121, which does not compile;</item>
    /// <item>NOPE's namespace imported inside the caller's namespace block, the user's method in an enclosing
    /// namespace, in the global namespace or imported at the top of the file: NOPE's, without an error at the call;</item>
    /// <item>the user's method at the same level as NOPE's, but taking the call only with the default value of an
    /// optional parameter or as a params array: NOPE's, which takes the arguments as written, without an error at the
    /// call. Where both need a default value (GetValueOrDefault() against a helper with one more optional parameter),
    /// the call is CS0121.</item>
    /// <item>the user's method at the same level as NOPE's, with NOPE's parameters but the receiver passed as in: NOPE's
    /// in every call, GetValueOrDefault() included, because a by-value parameter is better for an argument passed without
    /// in, without an error at the call.</item>
    /// </list>
    /// The last three are the layouts in which an existing call changes methods without a diagnostic; the CHANGELOG and
    /// behavior-contract.md (section 10) say so. A using directive after a file-scoped namespace declaration acts as one
    /// inside the namespace block, but needs C# 10, so it is not compiled here. This project runs on Roslyn 3.8, 4.3 and
    /// 5.6 (build/NOPE.AnalyzerTests.targets), at C# 9. Suite/Result/UserParityHelperInScopeTests runs the first case in
    /// every suite.
    /// </summary>
    [TestFixture]
    public class ParityOperatorBindingTests
    {
        private static readonly Regex Marker = new Regex(@"//\s*expect\s+(CS\d{4})\s*$", RegexOptions.CultureInvariant);

        private const string NopeType = "NOPE.Runtime.Core.Result.ResultExtensions";

        // A user's own helpers, with NOPE's parameters. Pasted into each case.
        private const string UserHelpers = @"
    internal static class UserParity
    {
        public static Result<T, E> TapError<T, E>(this Result<T, E> result, System.Action<E> action) => result;

        public static Result<T, E> Check<T, K, E>(this Result<T, E> result, System.Func<T, Result<K, E>> binder) => result;

        public static Result<T, E> EnsureWith<T, E>(this Result<T, E> result, System.Func<T, bool> predicate, System.Func<T, E> errorFactory) => result;

        public static T GetValueOrDefault<T, E>(this Result<T, E> result, T defaultValue = default) => defaultValue;
    }
";

        // The same helpers with one more optional parameter, and TapError with a params array.
        private const string UserHelpersWithOptionalParameters = @"
    internal static class UserParity
    {
        public static Result<T, E> TapError<T, E>(this Result<T, E> result, params System.Action<E>[] actions) => result;

        public static Result<T, E> Check<T, K, E>(this Result<T, E> result, System.Func<T, Result<K, E>> binder, string step = null) => result;

        public static Result<T, E> EnsureWith<T, E>(this Result<T, E> result, System.Func<T, bool> predicate, System.Func<T, E> errorFactory, bool log = true) => result;

        public static T GetValueOrDefault<T, E>(this Result<T, E> result, T defaultValue = default, bool log = true) => defaultValue;
    }
";

        // TapError, Check, EnsureWith, GetValueOrDefault(), GetValueOrDefault(5), in that order.
        private const string Calls = @"
    public static class Game
    {
        private static void Log(string text)
        {
        }

        public static int Use(Result<int, string> result)
        {
            var tapped = result.TapError(e => Log(e));
            var checkedResult = result.Check(x => Result<int, string>.Success(x));
            var ensured = result.EnsureWith(x => x > 0, x => ""not positive: "" + x);
            int orDefault = result.GetValueOrDefault();
            int orFive = result.GetValueOrDefault(5);
            return tapped.IsSuccess && checkedResult.IsSuccess && ensured.IsSuccess ? orDefault + orFive : 0;
        }
    }
";

        private static readonly string[] Nope = Enumerable.Repeat(NopeType, 5).ToArray();

        [Test]
        public void ParityOperators_OnlyNopeImported_BindToNopesExtensions()
        {
            var compilation = Compile(@"
using NOPE.Runtime.Core.Result;

namespace Game
{" + Calls + @"}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundCalls(compilation), Is.EqualTo(Nope));
        }

        [Test]
        public void ParityOperators_AUserHelperThatTheCompilerFindsFirst_KeepsTheCall()
        {
            // The caller's namespace, NOPE's namespace imported at the top of the file.
            var callersNamespace = Compile(@"
using NOPE.Runtime.Core.Result;

namespace Game
{" + UserHelpers + Calls + @"}
");
            // The caller's namespace, NOPE's namespace imported inside its block.
            var callersNamespaceInside = Compile(@"
namespace Game
{
    using NOPE.Runtime.Core.Result;
" + UserHelpers + Calls + @"}
");
            // An enclosing namespace, NOPE's namespace imported at the top of the file.
            var enclosing = Compile(@"
using NOPE.Runtime.Core.Result;

namespace Game
{" + UserHelpers + @"}

namespace Game.Battle
{" + Calls + @"}
");
            // The global namespace, NOPE's namespace imported at the top of the file.
            var global = Compile(@"
using NOPE.Runtime.Core.Result;
" + UserHelpers + @"
namespace Game
{" + Calls + @"}
");
            // Another namespace imported inside the caller's block, NOPE's namespace at the top of the file.
            var importedInside = Compile(@"
using NOPE.Runtime.Core.Result;

namespace Helpers
{" + UserHelpers + @"}

namespace Game
{
    using Helpers;
" + Calls + @"}
");
            // The helper with one more optional parameter, in the caller's namespace: it is found first, so overload
            // resolution never sees NOPE's.
            var optionalInCallersNamespace = Compile(@"
using NOPE.Runtime.Core.Result;

namespace Game
{" + UserHelpersWithOptionalParameters + Calls + @"}
");

            Assert.That(Errors(callersNamespace), Is.Empty, "the caller's namespace");
            Assert.That(BoundCalls(callersNamespace), Is.EqualTo(Enumerable.Repeat("Game.UserParity", 5)), "the caller's namespace");
            Assert.That(Errors(callersNamespaceInside), Is.Empty, "the caller's namespace, NOPE imported inside the block");
            Assert.That(BoundCalls(callersNamespaceInside), Is.EqualTo(Enumerable.Repeat("Game.UserParity", 5)), "the caller's namespace, NOPE imported inside the block");
            Assert.That(Errors(enclosing), Is.Empty, "an enclosing namespace");
            Assert.That(BoundCalls(enclosing), Is.EqualTo(Enumerable.Repeat("Game.UserParity", 5)), "an enclosing namespace");
            Assert.That(Errors(global), Is.Empty, "the global namespace");
            Assert.That(BoundCalls(global), Is.EqualTo(Enumerable.Repeat("UserParity", 5)), "the global namespace");
            Assert.That(Errors(importedInside), Is.Empty, "imported inside the caller's block");
            Assert.That(BoundCalls(importedInside), Is.EqualTo(Enumerable.Repeat("Helpers.UserParity", 5)), "imported inside the caller's block");
            Assert.That(Errors(optionalInCallersNamespace), Is.Empty, "optional parameters, the caller's namespace");
            Assert.That(BoundCalls(optionalInCallersNamespace), Is.EqualTo(Enumerable.Repeat("Game.UserParity", 5)), "optional parameters, the caller's namespace");
        }

        [Test]
        public void ParityOperators_AUserHelperWithTheSameParameters_ImportedAtTheSameLevelAsNope_IsCS0121()
        {
            const string Marked = @"
    public static class Game
    {
        private static void Log(string text)
        {
        }

        public static void Use(Result<int, string> result)
        {
            result.TapError(e => Log(e)); // expect CS0121
            result.Check(x => Result<int, string>.Success(x)); // expect CS0121
            result.EnsureWith(x => x > 0, x => ""not positive: "" + x); // expect CS0121
            result.GetValueOrDefault(); // expect CS0121
            result.GetValueOrDefault(5); // expect CS0121
        }
    }
";
            var top = Compile(@"
using Helpers;
using NOPE.Runtime.Core.Result;

namespace Helpers
{" + UserHelpers + @"}

namespace Game
{" + Marked + @"}
");
            var inside = Compile(@"
namespace Helpers
{
    using NOPE.Runtime.Core.Result;
" + UserHelpers + @"}

namespace Game
{
    using Helpers;
    using NOPE.Runtime.Core.Result;
" + Marked + @"}
");
            var usingStatic = Compile(@"
using NOPE.Runtime.Core.Result;
using static Helpers.UserParity;

namespace Helpers
{" + UserHelpers + @"}

namespace Game
{" + Marked + @"}
");

            Assert.That(Errors(top), Is.EqualTo(Expected(top)), "both imported at the top of the file");
            Assert.That(Errors(inside), Is.EqualTo(Expected(inside)), "both imported inside the caller's block");
            Assert.That(Errors(usingStatic), Is.EqualTo(Expected(usingStatic)), "the helper imported by using static");
        }

        [Test]
        public void ParityOperators_NopeImportedInsideTheCallersNamespaceBlock_BindToNope_BeforeAUserHelperOfAnOuterScope()
        {
            // The user's helper in an enclosing namespace.
            var enclosing = Compile(@"
using NOPE.Runtime.Core.Result;

namespace Game
{" + UserHelpers + @"}

namespace Game.Battle
{
    using NOPE.Runtime.Core.Result;
" + Calls + @"}
");
            // The user's helper in the global namespace.
            var global = Compile(@"
using NOPE.Runtime.Core.Result;
" + UserHelpers + @"
namespace Game
{
    using NOPE.Runtime.Core.Result;
" + Calls + @"}
");
            // The user's helper imported at the top of the file.
            var fileLevel = Compile(@"
using Helpers;

namespace Helpers
{
    using NOPE.Runtime.Core.Result;
" + UserHelpers + @"}

namespace Game
{
    using NOPE.Runtime.Core.Result;
" + Calls + @"}
");

            Assert.That(Errors(enclosing), Is.Empty, "the user's helper in an enclosing namespace");
            Assert.That(BoundCalls(enclosing), Is.EqualTo(Nope), "the user's helper in an enclosing namespace");
            Assert.That(Errors(global), Is.Empty, "the user's helper in the global namespace");
            Assert.That(BoundCalls(global), Is.EqualTo(Nope), "the user's helper in the global namespace");
            Assert.That(Errors(fileLevel), Is.Empty, "the user's helper imported at the top of the file");
            Assert.That(BoundCalls(fileLevel), Is.EqualTo(Nope), "the user's helper imported at the top of the file");
        }

        [Test]
        public void ParityOperators_AUserHelperThatNeedsADefaultValueOrAParamsArray_AtTheSameLevelAsNope_LosesToNope()
        {
            var compilation = Compile(@"
using Helpers;
using NOPE.Runtime.Core.Result;

namespace Helpers
{" + UserHelpersWithOptionalParameters + @"}

namespace Game
{
    public static class Game
    {
        private static void Log(string text)
        {
        }

        public static int Use(Result<int, string> result)
        {
            var tapped = result.TapError(e => Log(e));
            var checkedResult = result.Check(x => Result<int, string>.Success(x));
            var ensured = result.EnsureWith(x => x > 0, x => ""not positive: "" + x);
            int orFive = result.GetValueOrDefault(5);
            result.GetValueOrDefault(); // expect CS0121
            return tapped.IsSuccess && checkedResult.IsSuccess && ensured.IsSuccess ? orFive : 0;
        }
    }
}
");

            // TapError (a params array), Check and EnsureWith (an optional parameter), GetValueOrDefault(5) (an optional
            // parameter): NOPE's, which needs neither. GetValueOrDefault() needs a default value with either method.
            Assert.That(Errors(compilation), Is.EqualTo(Expected(compilation)));
            Assert.That(BoundCalls(compilation), Is.EqualTo(new[] { NopeType, NopeType, NopeType, NopeType, "(nothing)" }));
        }

        [Test]
        public void ParityOperators_AUserHelperThatTakesTheResultAsIn_AtTheSameLevelAsNope_LosesToNope()
        {
            // NOPE's parameters, the receiver passed as in, as a helper for a readonly struct often is.
            var inHelpers = UserHelpers.Replace("(this Result<T, E> result", "(this in Result<T, E> result");
            Assert.That(Regex.Matches(inHelpers, @"\(this in Result<T, E> result").Count, Is.EqualTo(4), "every helper takes the receiver as in");

            var top = Compile(@"
using Helpers;
using NOPE.Runtime.Core.Result;

namespace Helpers
{" + inHelpers + @"}

namespace Game
{" + Calls + @"}
");
            var inside = Compile(@"
namespace Helpers
{
    using NOPE.Runtime.Core.Result;
" + inHelpers + @"}

namespace Game
{
    using Helpers;
    using NOPE.Runtime.Core.Result;
" + Calls + @"}
");

            Assert.That(Errors(top), Is.Empty, "both imported at the top of the file");
            Assert.That(BoundCalls(top), Is.EqualTo(Nope), "both imported at the top of the file");
            Assert.That(Errors(inside), Is.Empty, "both imported inside the caller's block");
            Assert.That(BoundCalls(inside), Is.EqualTo(Nope), "both imported inside the caller's block");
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

        /// <summary>The type that declares the method each call of the four operators binds to, in source order.</summary>
        private static List<string> BoundCalls(CSharpCompilation compilation)
        {
            var names = new HashSet<string> { "TapError", "Check", "EnsureWith", "GetValueOrDefault" };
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
