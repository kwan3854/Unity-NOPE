using System.Linq;
using Microsoft.CodeAnalysis;
using NUnit.Framework;
using static NOPE.Analyzers.Tests.StateOverloadBindingTests;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The overloads reserved for #105 with UniTask alone, as a Unity project with one backend compiles them
    /// (behavior-contract.md, section 10). For the 10 state overloads whose callback returns a type parameter or void,
    /// a callback that returns a task would bind the synchronous overload: Map would carry the task as its value, Tap
    /// would drop it. Each has a reserved overload with #105's callback type, obsolete as an error, so such a call is
    /// CS0619: with a lambda that returns a task, an async lambda, a lambda that only throws (it fits a callback with a
    /// return type better than an action), as a statement and in a chain. Synchronous lambdas, method groups, typed
    /// null states and typed null callbacks still bind the synchronous overloads. Both backends together:
    /// Assets/Tests/BothDefines (ReservedProbe, where an async lambda or a lambda that only throws is CS0121 between
    /// the two reserved overloads). C# 9, on Roslyn 3.8, 4.3 and 5.6.
    /// </summary>
    [TestFixture]
    public class ReservedStateOverloadTests
    {
        private const string Header = @"
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace Game
{
    public static class Calls
    {
        static UniTask SaveAsync(int x, CancellationToken ct) => UniTask.CompletedTask;
        static UniTask<int> LoadAsync(int x, CancellationToken ct) => UniTask.FromResult(x);
        static UniTask<string> ErrorAsync(CancellationToken ct) => UniTask.FromResult(""e"");
        static UniTask<int> DescribeAsync(Result<int, string> r, CancellationToken ct) => UniTask.FromResult(1);
        static void Log(int x, CancellationToken ct) { }
        static void Report(string e, CancellationToken ct) { }
        static int Add(int x, CancellationToken ct) => x;
        static int Code(string e, CancellationToken ct) => e.Length;
        static int Zero(CancellationToken ct) => 0;
        static string Error(CancellationToken ct) => ""e"";
        static int Describe(Result<int, string> r, CancellationToken ct) => 1;

        public static void Use(Result<int, string> r, Maybe<int> m, CancellationToken ct)
        {
";

        private const string Footer = @"
        }
    }
}
";

        private static readonly string[] Reserved = { "Map", "Tap", "Match", "MapError", "Finally", "TapError", "ToResultWith" };

        /// <summary>The declaration of a call's method: an extension method as declared, with its receiver.</summary>
        private static IMethodSymbol Definition(IMethodSymbol method) => (method.ReducedFrom ?? method).OriginalDefinition;

        private static bool IsReserved(IMethodSymbol method) =>
            method != null && Definition(method).GetAttributes().Any(attribute => attribute.AttributeClass?.Name == "ObsoleteAttribute");

        [Test]
        public void ACallbackThatReturnsATask_WithAState_IsCS0619_ForEachOfTheTenOperators()
        {
            var compilation = Compile(Header + @"
            _ = r.Map(ct, static (x, c) => LoadAsync(x, c)); // expect CS0619
            _ = r.Tap(ct, static (x, c) => SaveAsync(x, c)); // expect CS0619
            _ = r.Match(ct, static (x, c) => LoadAsync(x, c), static (e, c) => LoadAsync(0, c)); // expect CS0619
            _ = r.MapError(ct, static (e, c) => ErrorAsync(c)); // expect CS0619
            _ = r.Finally(ct, static (res, c) => DescribeAsync(res, c)); // expect CS0619
            _ = r.TapError(ct, static (e, c) => SaveAsync(0, c)); // expect CS0619
            _ = m.Map(ct, static (x, c) => LoadAsync(x, c)); // expect CS0619
            _ = m.Tap(ct, static (x, c) => SaveAsync(x, c)); // expect CS0619
            _ = m.Match(ct, static (x, c) => LoadAsync(x, c), static c => LoadAsync(0, c)); // expect CS0619
            _ = m.ToResultWith(ct, static c => ErrorAsync(c)); // expect CS0619
            _ = r.Map(ct, async (x, c) => await LoadAsync(x, c)); // expect CS0619
            _ = r.Tap(ct, async (x, c) => await SaveAsync(x, c)); // expect CS0619
            _ = r.Match(ct, async (x, c) => await LoadAsync(x, c), async (e, c) => await LoadAsync(0, c)); // expect CS0619
            _ = r.MapError(ct, async (e, c) => await ErrorAsync(c)); // expect CS0619
            _ = r.Finally(ct, async (res, c) => await DescribeAsync(res, c)); // expect CS0619
            _ = r.TapError(ct, async (e, c) => await SaveAsync(0, c)); // expect CS0619
            _ = m.Map(ct, async (x, c) => await LoadAsync(x, c)); // expect CS0619
            _ = m.Tap(ct, async (x, c) => await SaveAsync(x, c)); // expect CS0619
            _ = m.Match(ct, async (x, c) => await LoadAsync(x, c), async c => await LoadAsync(0, c)); // expect CS0619
            _ = m.ToResultWith(ct, async c => await ErrorAsync(c)); // expect CS0619
            r.Tap(ct, static (x, c) => SaveAsync(x, c)); // expect CS0619
            var chained = r.Tap(ct, static (x, c) => SaveAsync(x, c)).Map(x => x + 1); // expect CS0619
            _ = r.Tap(ct, static (x, c) => throw new Exception()); // expect CS0619
            _ = r.Tap(ct, static (x, c) => { throw new Exception(); }); // expect CS0619
            _ = r.TapError(ct, static (e, c) => throw new Exception()); // expect CS0619
            _ = m.Tap(ct, static (x, c) => throw new Exception()); // expect CS0619
" + Footer);

            Assert.That(Expected(compilation), Has.Count.EqualTo(26));
            Assert.That(Errors(compilation), Is.EqualTo(Expected(compilation)));
            var methods = BoundMethods(compilation, Reserved);
            Assert.That(methods.Count(IsReserved), Is.EqualTo(26), "each marked call binds a reserved overload");
            Assert.That(methods.Where(method => !IsReserved(method)).Select(method => method.ReceiverType.ToDisplayString()),
                Is.EqualTo(new[] { "Cysharp.Threading.Tasks.UniTask<NOPE.Runtime.Core.Result.Result<int, string>>" }), "and the chain goes on on its task");
        }

        [Test]
        public void SynchronousCallbacks_WithAState_StillBindTheSynchronousOverloads()
        {
            var compilation = Compile(Header + @"
            var a = r.Map(ct, static (x, c) => x + 1);
            var b = r.Map(ct, Add);
            var c1 = r.Tap(ct, static (x, c) => Log(x, c));
            var c2 = r.Tap(ct, Log);
            var d = r.Match(ct, Add, static (e, c) => 0);
            var e1 = r.MapError(ct, Code);
            var f = r.Finally(ct, Describe);
            var g = r.TapError(ct, Report);
            var h = m.Map(ct, Add);
            var i = m.Tap(ct, Log);
            var j = m.Match(ct, Add, Zero);
            var k = m.ToResultWith(ct, Error);
            var l = r.Map((string)null, static (x, s) => x);
            var n = m.ToResultWith((string)null, static s => ""e"");
            var o = r.Tap(ct, (Action<int, CancellationToken>)null);
            var p = r.Finally(ct, static (res, c) => SaveAsync(1, c));
" + Footer);

            Assert.That(Errors(compilation), Is.Empty);
            var methods = BoundMethods(compilation, Reserved);
            Assert.That(methods, Has.Count.EqualTo(16));
            Assert.That(methods.Select(method => method.ContainingNamespace.ToDisplayString()), Is.All.StartsWith("NOPE.Runtime.Core"));
            Assert.That(methods.Count(IsReserved), Is.Zero, "none binds a reserved overload");
            Assert.That(methods.Select(method => Definition(method).Parameters[1].Type.Name), Is.All.EqualTo("TState"), "each is a state overload");
            // Finally with a callback that returns UniTask (no result) is not reserved: Finally without a state has no
            // such overload either, so it binds the synchronous Finally with UniTask as TOut, as Finally(f) does.
            Assert.That(methods.Last().ReturnType.ToDisplayString(), Is.EqualTo("Cysharp.Threading.Tasks.UniTask"));
        }
    }
}
