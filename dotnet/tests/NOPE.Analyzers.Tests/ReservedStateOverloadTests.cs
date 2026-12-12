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

        // Two forms choose the synchronous overload for a callback that returns a task, as without a state: named
        // arguments with the synchronous parameter names (the reserved overloads carry #105's names: asyncSelector,
        // asyncAction, ...; Finally's finalFunc is the same, so its named form is CS0619), and explicit type arguments,
        // which put the task inside the reserved overload's task. Not for Tap and TapError: their callback returns a
        // task without a type argument, so the reserved overload still applies and fits better. These calls pin the
        // reserved overloads' parameter names: if #105 named a callback as the synchronous overload does, the named
        // call would move to it. behavior-contract.md, section 10.
        [Test]
        public void NamedArgumentsAndExplicitTypeArguments_ChooseTheSynchronousOverload_ExceptTypeArgumentsForTapAndTapError()
        {
            var compilation = Compile(Header + @"
            var v01 = r.Map(ct, selector: static (x, c) => LoadAsync(x, c));
            var v02 = r.Tap(ct, action: static (x, c) => SaveAsync(x, c));
            var v03 = r.Match(ct, onSuccess: static (x, c) => LoadAsync(x, c), onFailure: static (e, c) => LoadAsync(0, c));
            var v04 = r.MapError(ct, errorSelector: static (e, c) => ErrorAsync(c));
            var v05 = r.TapError(ct, action: static (e, c) => SaveAsync(0, c));
            var v06 = m.Map(ct, selector: static (x, c) => LoadAsync(x, c));
            var v07 = m.Tap(ct, action: static (x, c) => SaveAsync(x, c));
            var v08 = m.Match(ct, onValue: static (x, c) => LoadAsync(x, c), onNone: static c => LoadAsync(0, c));
            var v09 = m.ToResultWith(ct, errorFactory: static c => ErrorAsync(c));
            var v10 = r.Map<int, UniTask<int>, string, CancellationToken>(ct, static (x, c) => LoadAsync(x, c));
            var v11 = r.Match<int, string, UniTask<int>, CancellationToken>(ct, static (x, c) => LoadAsync(x, c), static (e, c) => LoadAsync(0, c));
            var v12 = r.MapError<int, string, UniTask<string>, CancellationToken>(ct, static (e, c) => ErrorAsync(c));
            var v13 = r.Finally<int, string, UniTask<int>, CancellationToken>(ct, static (res, c) => DescribeAsync(res, c));
            var v14 = m.Map<int, UniTask<int>, CancellationToken>(ct, static (x, c) => LoadAsync(x, c));
            var v15 = m.Match<int, UniTask<int>, CancellationToken>(ct, static (x, c) => LoadAsync(x, c), static c => LoadAsync(0, c));
            var v16 = m.ToResultWith<int, UniTask<string>, CancellationToken>(ct, static c => ErrorAsync(c));
            _ = r.Finally(ct, finalFunc: static (res, c) => DescribeAsync(res, c)); // expect CS0619
            _ = r.Tap<int, string, CancellationToken>(ct, static (x, c) => SaveAsync(x, c)); // expect CS0619
            _ = r.TapError<int, string, CancellationToken>(ct, static (e, c) => SaveAsync(0, c)); // expect CS0619
            _ = m.Tap<int, CancellationToken>(ct, static (x, c) => SaveAsync(x, c)); // expect CS0619
" + Footer);

            Assert.That(Expected(compilation), Has.Count.EqualTo(4));
            Assert.That(Errors(compilation), Is.EqualTo(Expected(compilation)));
            var methods = BoundMethods(compilation, Reserved);
            Assert.That(methods, Has.Count.EqualTo(20));
            var synchronous = methods.Take(16).ToList();
            Assert.That(synchronous.Count(IsReserved), Is.Zero, "named arguments and explicit type arguments bind the synchronous overloads");
            Assert.That(synchronous.Select(method => Definition(method).Parameters[1].Type.Name), Is.All.EqualTo("TState"), "each is a state overload");
            Assert.That(synchronous[0].ReturnType.ToDisplayString(),
                Is.EqualTo("NOPE.Runtime.Core.Result.Result<Cysharp.Threading.Tasks.UniTask<int>, string>"), "the task is Map's value");
            Assert.That(methods.Skip(16).Count(IsReserved), Is.EqualTo(4), "Finally's named form and the type arguments of Tap and TapError");
        }

        // A user's own helper that passes a token to a callback that returns a task, as a project wrote it before NOPE
        // took a state. Where a synchronous helper of the same shape loses the call to NOPE's synchronous overload
        // without a diagnostic (StateOverloadBindingTests), this one meets the reserved overload: the call is CS0619,
        // whose message names the remedies, which keep the helper. A generic helper of the reserved shape imported at
        // the same level is CS0121, as a helper with NOPE's parameters is. behavior-contract.md, section 10.
        private const string AsyncHelperCalls = @"
    public static class Calls
    {
        static UniTask SaveAsync(int x, CancellationToken ct) => UniTask.CompletedTask;
        static UniTask<int> LoadAsync(int x, CancellationToken ct) => UniTask.FromResult(x);

        public static void Use(Result<int, string> r, Maybe<int> m, CancellationToken ct, Ctx ctx, DerivedCtx derived)
        {
            _ = r.Tap(ct, static (x, c) => SaveAsync(x, c)); // expect CS0619
            _ = r.Map(ct, static (x, c) => LoadAsync(x, c)); // expect CS0619
            _ = r.Tap(token: ct, action: static (x, c) => SaveAsync(x, c));
            _ = TokenHelpers.Map(r, ct, static (x, c) => LoadAsync(x, c));
            _ = r.Tap(ctx, static (x, c) => SaveAsync(x, default)); // expect CS0619
            _ = r.Tap(derived, static (x, c) => SaveAsync(x, default)); // expect CS0619
        }
    }
";

        private const string AsyncHelpers = @"
    public class Ctx { }

    public class DerivedCtx : Ctx { }

    public static class TokenHelpers
    {
        public static NOPE.Runtime.Core.Result.Result<T, E> Tap<T, E>(this NOPE.Runtime.Core.Result.Result<T, E> result, CancellationToken token, Func<T, CancellationToken, UniTask> action) => result;
        public static NOPE.Runtime.Core.Result.Result<TNew, E> Map<T, TNew, E>(this NOPE.Runtime.Core.Result.Result<T, E> result, CancellationToken token, Func<T, CancellationToken, UniTask<TNew>> selector) => default;
        public static NOPE.Runtime.Core.Result.Result<T, E> Tap<T, E>(this NOPE.Runtime.Core.Result.Result<T, E> result, Ctx ctx, Func<T, Ctx, UniTask> action) => result;
    }
";

        [Test]
        public void AUserHelperWhoseCallbackReturnsATask_WhereASynchronousOneLosesToNope_IsCS0619_AndTheRemediesKeepIt()
        {
            // The first of #91's layouts: NOPE's namespaces imported inside the caller's namespace block (SA1200), the
            // helper in an enclosing namespace.
            var insideTheBlock = Compile(@"
using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game
{" + AsyncHelpers + @"}

namespace Game.Battle
{
    using NOPE.Runtime.Core.Maybe;
    using NOPE.Runtime.Core.Result;
" + AsyncHelperCalls + @"}
");
            // The fourth layout: both imported at the top of the file, the helper with a concrete state type called
            // with an argument that needs a conversion.
            var sameLevel = Compile(@"
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Helpers;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace Helpers
{" + AsyncHelpers.Replace(
                "public static NOPE.Runtime.Core.Result.Result<T, E> Tap<T, E>(this NOPE.Runtime.Core.Result.Result<T, E> result, CancellationToken token",
                "public static NOPE.Runtime.Core.Result.Result<T, E> TapWithToken<T, E>(this NOPE.Runtime.Core.Result.Result<T, E> result, CancellationToken token").Replace(
                "public static NOPE.Runtime.Core.Result.Result<TNew, E> Map<T, TNew, E>",
                "public static NOPE.Runtime.Core.Result.Result<TNew, E> MapWithToken<T, TNew, E>") + @"
    public static class ReservedShape
    {
        public static Maybe<T> Tap<T, TState>(this Maybe<T> maybe, TState state, Func<T, TState, UniTask> action) => maybe;
    }
}

namespace Game
{
    public static class Calls
    {
        static UniTask SaveAsync(int x, CancellationToken ct) => UniTask.CompletedTask;

        public static void Use(Result<int, string> r, Maybe<int> m, CancellationToken ct, Ctx ctx, DerivedCtx derived)
        {
            _ = r.Tap(ctx, static (x, c) => SaveAsync(x, default));
            _ = r.Tap(derived, static (x, c) => SaveAsync(x, default)); // expect CS0619
            _ = r.Tap(ctx: derived, action: static (x, c) => SaveAsync(x, default));
            _ = TokenHelpers.Tap(r, derived, static (x, c) => SaveAsync(x, default));
            _ = m.Tap(ct, static (x, c) => SaveAsync(x, c)); // expect CS0121
        }
    }
}
");

            Assert.That(Expected(insideTheBlock), Has.Count.EqualTo(4));
            Assert.That(Errors(insideTheBlock), Is.EqualTo(Expected(insideTheBlock)), "NOPE imported inside the caller's block");
            var message = insideTheBlock.GetDiagnostics().First(diagnostic => diagnostic.Id == "CS0619").GetMessage(System.Globalization.CultureInfo.InvariantCulture);
            Assert.That(message, Does.Contain("If the call is meant for an extension method of your own, call it with its own parameter names, rename it, or call it as a static method."),
                "the message names the remedies that keep the helper");
            var inside = BoundMethods(insideTheBlock, "Tap", "Map");
            Assert.That(inside.Select(method => method == null ? "(nothing)" : IsReserved(method) ? "reserved" : method.ContainingType.Name),
                Is.EqualTo(new[] { "reserved", "reserved", "TokenHelpers", "TokenHelpers", "reserved", "reserved" }),
                "the reserved overload, found first, takes every positional call; its own parameter names and a static call keep the helper");

            // The third layout: a helper that takes the receiver as this in, at the same level. With a concrete state
            // type and an argument of exactly that type it keeps the call (its state parameter is more specific than
            // TState), as in the fourth layout; an argument that needs a conversion, or a generic state, is CS0619.
            var inReceiver = Compile(@"
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Helpers;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace Helpers
{
    public class Ctx { }

    public class DerivedCtx : Ctx { }

    public static class InHelpers
    {
        public static Result<T, E> Tap<T, E>(this in Result<T, E> result, CancellationToken token, Func<T, CancellationToken, UniTask> action) => result;
        public static Result<T, E> TapError<T, E>(this in Result<T, E> result, Ctx ctx, Func<E, Ctx, UniTask> action) => result;
        public static Maybe<T> Tap<T, TState>(this in Maybe<T> maybe, TState state, Func<T, TState, UniTask> action) => maybe;
    }
}

namespace Game
{
    public static class Calls
    {
        static UniTask SaveAsync(int x, CancellationToken ct) => UniTask.CompletedTask;

        public static void Use(Result<int, string> r, Maybe<int> m, CancellationToken ct, Ctx ctx, DerivedCtx derived)
        {
            _ = r.Tap(ct, static (x, c) => SaveAsync(x, c));
            _ = r.TapError(ctx, static (e, c) => SaveAsync(0, default));
            _ = r.TapError(derived, static (e, c) => SaveAsync(0, default)); // expect CS0619
            _ = m.Tap(ct, static (x, c) => SaveAsync(x, c)); // expect CS0619
        }
    }
}
");

            Assert.That(Expected(inReceiver), Has.Count.EqualTo(2));
            Assert.That(Errors(inReceiver), Is.EqualTo(Expected(inReceiver)), "the helper takes the receiver as this in");
            Assert.That(BoundMethods(inReceiver, "Tap", "TapError").Select(method => method == null ? "(nothing)" : IsReserved(method) ? "reserved" : method.ContainingType.Name),
                Is.EqualTo(new[] { "InHelpers", "InHelpers", "reserved", "reserved" }),
                "an exact concrete state keeps the this-in helper; a conversion or a generic state meets the reserved overload");

            Assert.That(Expected(sameLevel), Has.Count.EqualTo(2));
            Assert.That(Errors(sameLevel), Is.EqualTo(Expected(sameLevel)), "both imported at the top of the file");
            var top = BoundMethods(sameLevel, "Tap");
            Assert.That(top.Take(4).Select(method => method == null ? "(nothing)" : IsReserved(method) ? "reserved" : method.ContainingType.Name),
                Is.EqualTo(new[] { "TokenHelpers", "reserved", "TokenHelpers", "TokenHelpers" }),
                "an exact argument keeps the helper, a converted one meets the reserved overload, the remedies keep it");
        }
    }
}
