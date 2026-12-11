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
    /// Where a deconstruction of Result and Maybe binds (#90). NOPE's Deconstruct is an extension method in
    /// NOPE.Runtime.Core.Result and NOPE.Runtime.Core.Maybe, not a member, so that user code with its own Deconstruct
    /// of the same arity does not silently change methods on upgrade: a member would win over every extension, even
    /// with var. With an extension, the compiler searches outward from the call, and at each level it looks at the
    /// namespace's own types first, then at the using directives of that namespace block. The first level that has a
    /// Deconstruct decides:
    /// <list type="bullet">
    /// <item>the user's method in the caller's namespace, NOPE's namespace imported at the top of the file: the user's;</item>
    /// <item>the user's method imported at the same level as NOPE's namespace: CS0121, which does not compile;</item>
    /// <item>NOPE's namespace not imported: no Deconstruct at all, which does not compile either;</item>
    /// <item>NOPE's namespace imported inside the caller's namespace block, the user's method in an outer namespace
    /// or imported at the top of the file: NOPE's, without an error at the call. This is the one layout where an
    /// existing call can still change methods; the README and behavior-contract.md say so.</item>
    /// </list>
    /// These are the compilers of Unity (this project runs on three, build/NOPE.AnalyzerTests.targets), at C# 9.
    /// Suite/Result/DeconstructInScopeTests runs the first case in every suite.
    /// </summary>
    [TestFixture]
    public class DeconstructBindingTests
    {
        private static readonly Regex Marker = new Regex(@"//\s*expect\s+(CS\d{4})\s*$", RegexOptions.CultureInvariant);

        // A user's own Deconstruct, written as NOPE's is: generic, the same parameters. Pasted into each case.
        private const string UserExtensions = @"
    internal static class UserDeconstruct
    {
        public static void Deconstruct<T, E>(this Result<T, E> result, out bool isSuccess, out T value, out E error)
        {
            isSuccess = result.IsSuccess;
            result.TryGetValue(out value);
            result.TryGetError(out error);
        }

        public static void Deconstruct<T>(this Maybe<T> maybe, out bool hasValue, out T value)
        {
            hasValue = maybe.HasValue;
            maybe.TryGetValue(out value);
        }
    }
";

        // What the calls of Calls bind to when NOPE's Deconstruct is chosen: var (...) = result, var (...) = maybe, the
        // two switch arms, is (true, var found).
        private static readonly string[] NopeBindings =
        {
            "NOPE.Runtime.Core.Result.ResultExtensions",
            "NOPE.Runtime.Core.Maybe.MaybeExtensions",
            "NOPE.Runtime.Core.Result.ResultExtensions",
            "NOPE.Runtime.Core.Result.ResultExtensions",
            "NOPE.Runtime.Core.Maybe.MaybeExtensions",
        };

        private const string Calls = @"
    public static class Game
    {
        public static int Use(Result<int, string> result, Maybe<int> maybe)
        {
            var (isSuccess, value, error) = result;
            var (hasValue, some) = maybe;
            int picked = result switch
            {
                (true, var v, _) => v,
                (false, _, var e) => e.Length,
            };
            if (maybe is (true, var found)) picked += found;
            return (isSuccess ? value : error.Length) + (hasValue ? some : 0) + picked;
        }
    }
";

        [Test]
        public void Deconstruct_OnlyNopeImported_BindsToNopesExtension_InDeconstructionsSwitchExpressionsAndPatterns()
        {
            var compilation = Compile(@"
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace Game
{" + Calls + @"}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundDeconstructs(compilation), Is.EqualTo(NopeBindings), "var (...) = result, var (...) = maybe, the two switch arms, is (true, var found)");
        }

        [Test]
        public void Deconstruct_AUserExtensionInTheCallersNamespace_NopeImportedAtTheTopOfTheFile_BindsToTheUsersMethod()
        {
            var compilation = Compile(@"
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace Game
{" + UserExtensions + Calls + @"}
");

            Assert.That(Errors(compilation), Is.Empty);
            Assert.That(BoundDeconstructs(compilation), Is.EqualTo(Enumerable.Repeat("Game.UserDeconstruct", 5)));
        }

        [Test]
        public void Deconstruct_NopeImportedInsideTheCallersNamespaceBlock_BindsToNopesExtension_BeforeAUserExtensionOfAnOuterScope()
        {
            // The user's method in an enclosing namespace.
            var outer = Compile(@"
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace Game
{" + UserExtensions + @"}

namespace Game.Battle
{
    using NOPE.Runtime.Core.Maybe;
    using NOPE.Runtime.Core.Result;
" + Calls + @"}
");
            // The user's method imported at the top of the file.
            var fileLevel = Compile(@"
using Utils;

namespace Utils
{
    using NOPE.Runtime.Core.Maybe;
    using NOPE.Runtime.Core.Result;
" + UserExtensions + @"}

namespace Game
{
    using NOPE.Runtime.Core.Maybe;
    using NOPE.Runtime.Core.Result;
" + Calls + @"}
");

            Assert.That(Errors(outer), Is.Empty, "the user's method in an enclosing namespace");
            Assert.That(BoundDeconstructs(outer), Is.EqualTo(NopeBindings), "the user's method in an enclosing namespace");
            Assert.That(Errors(fileLevel), Is.Empty, "the user's method imported at the top of the file");
            Assert.That(BoundDeconstructs(fileLevel), Is.EqualTo(NopeBindings), "the user's method imported at the top of the file");
        }

        [Test]
        public void Deconstruct_AUserExtensionImportedAtTheSameLevelAsNope_IsCS0121()
        {
            var compilation = Compile(@"
namespace Helpers
{
    using NOPE.Runtime.Core.Maybe;
    using NOPE.Runtime.Core.Result;
" + UserExtensions + @"}

namespace Game
{
    using Helpers;
    using NOPE.Runtime.Core.Maybe;
    using NOPE.Runtime.Core.Result;

    public static class Game
    {
        public static int Use(Result<int, string> result, Maybe<int> maybe)
        {
            var (isSuccess, value, error) = result; // expect CS0121
            var (hasValue, some) = maybe; // expect CS0121
            (bool ok, int number, string text) = result; // expect CS0121
            if (result is (true, var v, _)) return v; // expect CS0121
            if (maybe is (true, var found)) return found; // expect CS0121
            return isSuccess && hasValue && ok ? value + some + number : error.Length + text.Length;
        }
    }
}
");

            // The compiler cannot give the variables of a var deconstruction a type when it could not pick the
            // method: each of them gets CS8130 on that line too, next to its CS0121.
            var errors = Errors(compilation);
            var expected = Expected(compilation);
            var all = string.Join("\n", compilation.GetDiagnostics().Select(diagnostic => diagnostic.ToString()));
            var resultLine = expected[0].Split(' ')[0];
            var maybeLine = expected[1].Split(' ')[0];
            Assert.That(errors.Where(error => !error.EndsWith(" CS8130")), Is.EqualTo(expected), all);
            Assert.That(errors.Where(error => error.EndsWith(" CS8130")),
                Is.EqualTo(Enumerable.Repeat(resultLine + " CS8130", 3).Concat(Enumerable.Repeat(maybeLine + " CS8130", 2))), all);
        }

        [Test]
        public void Deconstruct_NopeNotImported_DoesNotCompile()
        {
            var compilation = Compile(@"
namespace Game
{
    public static class Game
    {
        public static bool Use(NOPE.Runtime.Core.Result.Result<int, string> result, NOPE.Runtime.Core.Maybe.Maybe<int> maybe)
        {
            var (isSuccess, value, error) = result;
            var (hasValue, some) = maybe;
            return isSuccess && hasValue;
        }
    }
}
");

            var deconstructions = compilation.SyntaxTrees.Single().GetText().Lines
                .Select((line, index) => (Text: line.ToString(), Number: (index + 1).ToString()))
                .Where(line => line.Text.Contains("= result;") || line.Text.Contains("= maybe;"))
                .Select(line => line.Number);
            var lines = Errors(compilation).Select(error => error.Split(' ')[0]).Distinct();

            Assert.That(lines, Is.EqualTo(deconstructions), string.Join("\n", Errors(compilation)));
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

        /// <summary>The type that declares the Deconstruct each deconstruction and positional pattern binds to, in source order.</summary>
        private static List<string> BoundDeconstructs(CSharpCompilation compilation)
        {
            var tree = compilation.SyntaxTrees.Single();
            var model = compilation.GetSemanticModel(tree);
            var bound = new List<(int, string)>();
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                IMethodSymbol method = null;
                if (node is AssignmentExpressionSyntax assignment && assignment.Left.IsKind(SyntaxKind.DeclarationExpression))
                    method = model.GetDeconstructionInfo(assignment).Method;
                else if (node is RecursivePatternSyntax pattern && pattern.PositionalPatternClause != null)
                    method = (model.GetOperation(pattern) as Microsoft.CodeAnalysis.Operations.IRecursivePatternOperation)?.DeconstructSymbol as IMethodSymbol;
                else
                    continue;
                bound.Add((node.SpanStart, method?.ContainingType.ToDisplayString() ?? "(nothing)"));
            }

            return bound.OrderBy(entry => entry.Item1).Select(entry => entry.Item2).ToList();
        }
    }
}
