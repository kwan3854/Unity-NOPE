#if NOPE_UNITASK && NOPE_AWAITABLE
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using UnityEngine;

namespace NOPE.BothDefines
{
    /// <summary>
    /// 835 user-like call sites of every callback-taking async operator family with NOPE_UNITASK and NOPE_AWAITABLE both
    /// defined (#159; TapError, Check and EnsureWith since #91; the state-passing overloads of #81 in StatePassing, those
    /// of the async shapes (#105, #212, #238) in AsyncStatePassing, the overloads still reserved for #105 in Reserved and
    /// ReservedProbe): 759 Binds&lt;T&gt; pins (80 in ExplicitForms, 102 in StatePassing, 92 in AsyncStatePassing, 6 in
    /// Reserved), the 39 calls of Ambiguous and the 37 of ReservedProbe. Compile-only:
    /// built by tests/NOPE.BothDefines in .NET CI and, as the Editor assembly NOPE.BothDefines, by Unity with both
    /// defines.
    /// </summary>
    /// <remarks>
    /// Receivers: Result&lt;T, E&gt;, Maybe&lt;T&gt; and sequences, plain and as UniTask / Awaitable; the static factories.
    /// Arguments: an async lambda, a method group returning UniTask (Awaitable), a lambda returning UniTask (Awaitable)
    /// without async, and a synchronous lambda. Every call that compiles is wrapped in Binds&lt;T&gt;, so it also pins the
    /// overload it binds to by its return type.
    ///
    /// An async lambda has no return type of its own. On a plain receiver (and as a static factory's argument) the
    /// UniTask and the Awaitable overload both accept it and neither is better, so C# reports CS0121. Those calls are
    /// in <c>Ambiguous</c>, compiled only with NOPE_AMBIGUITY_PROBE; each carries "// expect CS0121", and CI
    /// checks that this build fails with exactly those errors (.github/scripts/check_expected_errors.py).
    /// <c>ReservedProbe</c>, in the same build, holds the calls with a state that do not compile: "// expect CS0619" where
    /// a call binds an overload still reserved for #105, CS0121 where both flavours' overloads fit or, for the forms of
    /// behavior-contract.md section 10 (B3), the synchronous and the asynchronous one.
    /// <see cref="ExplicitForms"/> compiles each of them with the delegate type written out, once per flavour.
    /// A callback of the other flavour than its task receiver is not here; it does not depend on the defines
    /// (Documentation~/async.md, footnote 1). 140 were measured once (56 bind to a synchronous overload, 84 do not
    /// compile); CI does not check them.
    /// </remarks>
    internal static class CallSites
    {
        private static readonly Result<int, string> _result = Result<int, string>.Success(1);
        private static readonly Maybe<int> _maybe = Maybe<int>.From(1);
        private static readonly IEnumerable<int> _numbers = new[] { 1, 2 };
        private static readonly IEnumerable<Maybe<int>> _maybes = new[] { Maybe<int>.From(1), Maybe<int>.None };

        private static UniTask<Result<int, string>> LoadResultU() => UniTask.FromResult(_result);
        private static Awaitable<Result<int, string>> LoadResultA() => Done(_result);
        private static UniTask<Maybe<int>> LoadMaybeU() => UniTask.FromResult(_maybe);
        private static Awaitable<Maybe<int>> LoadMaybeA() => Done(_maybe);
        private static UniTask<IEnumerable<int>> LoadListU() => UniTask.FromResult(_numbers);
        private static Awaitable<IEnumerable<int>> LoadListA() => Done(_numbers);
        private static UniTask<IEnumerable<Maybe<int>>> LoadMaybesU() => UniTask.FromResult(_maybes);
        private static Awaitable<IEnumerable<Maybe<int>>> LoadMaybesA() => Done(_maybes);

        private static UniTask<int> NextU(int x) => UniTask.FromResult(x + 1);
        private static Awaitable<int> NextA(int x) => Done(x + 1);
        private static UniTask<bool> PositiveU(int x) => UniTask.FromResult(x > 0);
        private static Awaitable<bool> PositiveA(int x) => Done(x > 0);
        private static UniTask<Result<int, string>> HalfU(int x) => UniTask.FromResult(Half(x));
        private static Awaitable<Result<int, string>> HalfA(int x) => Done(Half(x));
        private static UniTask<Maybe<int>> SomeU(int x) => UniTask.FromResult(Maybe<int>.From(x));
        private static Awaitable<Maybe<int>> SomeA(int x) => Done(Maybe<int>.From(x));
        private static UniTask LogU(int x) => UniTask.CompletedTask;
        private static Awaitable LogA(int x) => Done();
        private static UniTask ReportU(string e) => UniTask.CompletedTask;
        private static Awaitable ReportA(string e) => Done();
        private static UniTask<int> CodeU(string e) => UniTask.FromResult(e.Length);
        private static Awaitable<int> CodeA(string e) => Done(e.Length);
        private static UniTask<Result<int, string>> FallbackU() => UniTask.FromResult(Result<int, string>.Success(0));
        private static Awaitable<Result<int, string>> FallbackA() => Done(Result<int, string>.Success(0));
        private static UniTask<Maybe<int>> NoneU() => UniTask.FromResult(Maybe<int>.None);
        private static Awaitable<Maybe<int>> NoneA() => Done(Maybe<int>.None);
        private static UniTask<int> ZeroU() => UniTask.FromResult(0);
        private static Awaitable<int> ZeroA() => Done(0);
        private static UniTask<bool> TrueU() => UniTask.FromResult(true);
        private static Awaitable<bool> TrueA() => Done(true);
        private static UniTask TickU() => UniTask.CompletedTask;
        private static Awaitable TickA() => Done();
        private static UniTask<int> DescribeU(Result<int, string> res) => UniTask.FromResult(res.IsSuccess ? 1 : 0);
        private static Awaitable<int> DescribeA(Result<int, string> res) => Done(res.IsSuccess ? 1 : 0);
        private static UniTask ObserveU(Maybe<int> mb) => UniTask.CompletedTask;
        private static Awaitable ObserveA(Maybe<int> mb) => Done();
        private static UniTask<int> SumU(int x, int y) => UniTask.FromResult(x + y);
        private static Awaitable<int> SumA(int x, int y) => Done(x + y);

        private static Result<int, string> Half(int x) => x % 2 == 0 ? Result<int, string>.Success(x / 2) : Result<int, string>.Failure("odd");

        /// <summary>The state of the #81 call sites.</summary>
        private sealed class Context
        {
            public int Bonus = 1;
            public int Seen;
        }

        private static readonly Context _context = new Context();

        private static int AddBonus(int x, Context c) => x + c.Bonus;
        private static Result<int, string> HalfWith(int x, Context c) => Half(x + c.Bonus);
        private static void LogWith(int x, Context c) => c.Seen = x;
        private static bool AboveBonus(int x, Context c) => x > c.Bonus;
        private static int CodeWith(string e, Context c) => e.Length + c.Bonus;
        private static Result<int, string> FallbackWith(Context c) => Result<int, string>.Success(c.Bonus);
        private static int DescribeWith(Result<int, string> res, Context c) => res.IsSuccess ? c.Bonus : 0;
        private static void ReportWith(string e, Context c) => c.Seen = e.Length;
        private static string ErrorWith(int x, Context c) => "below " + c.Bonus;
        private static Maybe<int> SomeWith(int x, Context c) => Maybe<int>.From(x + c.Bonus);
        private static int ZeroWith(Context c) => -c.Bonus;
        private static string MissingWith(Context c) => "missing " + c.Bonus;
        private static UniTask<string> MissingU(int bonus) => UniTask.FromResult("missing " + bonus);
        private static Awaitable<string> MissingA(int bonus) => Done("missing " + bonus);

        private static Awaitable<T> Done<T>(T value)
        {
            var source = new AwaitableCompletionSource<T>();
            source.SetResult(value);
            return source.Awaitable;
        }

        private static Awaitable Done()
        {
            var source = new AwaitableCompletionSource();
            source.SetResult();
            return source.Awaitable;
        }
        /// <summary>Pins the type of a call: an argument of another type does not compile.</summary>
        private static void Binds<T>(T call)
        {
        }

        /// <summary>On a plain Result&lt;T, E&gt;: the async overloads of both flavours apply, so the argument picks one.</summary>
        public static void OnResult()
        {
            Binds<UniTask<Result<int, string>>>(_result.Map(NextU));
            Binds<Awaitable<Result<int, string>>>(_result.Map(NextA));
            Binds<UniTask<Result<int, string>>>(_result.Map(x => NextU(x)));
            Binds<Awaitable<Result<int, string>>>(_result.Map(x => NextA(x)));
            Binds<Result<int, string>>(_result.Map(x => x + 1));

            Binds<UniTask<Result<int, string>>>(_result.Bind(HalfU));
            Binds<Awaitable<Result<int, string>>>(_result.Bind(HalfA));
            Binds<UniTask<Result<int, string>>>(_result.Bind(x => HalfU(x)));
            Binds<Awaitable<Result<int, string>>>(_result.Bind(x => HalfA(x)));
            Binds<Result<int, string>>(_result.Bind(x => Result<int, string>.Success(x)));

            Binds<UniTask<Result<int, string>>>(_result.Tap(LogU));
            Binds<Awaitable<Result<int, string>>>(_result.Tap(LogA));
            Binds<UniTask<Result<int, string>>>(_result.Tap(x => LogU(x)));
            Binds<Awaitable<Result<int, string>>>(_result.Tap(x => LogA(x)));
            Binds<Result<int, string>>(_result.Tap(x => { }));

            Binds<UniTask<Result<int, string>>>(_result.Tap(TickU));
            Binds<Awaitable<Result<int, string>>>(_result.Tap(TickA));
            Binds<UniTask<Result<int, string>>>(_result.Tap(() => TickU()));
            Binds<Awaitable<Result<int, string>>>(_result.Tap(() => TickA()));
            Binds<Result<int, string>>(_result.Tap(() => { }));

            Binds<UniTask<Result<int, string>>>(_result.Ensure(PositiveU, "negative"));
            Binds<Awaitable<Result<int, string>>>(_result.Ensure(PositiveA, "negative"));
            Binds<UniTask<Result<int, string>>>(_result.Ensure(x => PositiveU(x), "negative"));
            Binds<Awaitable<Result<int, string>>>(_result.Ensure(x => PositiveA(x), "negative"));
            Binds<Result<int, string>>(_result.Ensure(x => x > 0, "negative"));

            Binds<UniTask<Result<int, string>>>(_result.TapError(ReportU));
            Binds<Awaitable<Result<int, string>>>(_result.TapError(ReportA));
            Binds<UniTask<Result<int, string>>>(_result.TapError(e => ReportU(e)));
            Binds<Awaitable<Result<int, string>>>(_result.TapError(e => ReportA(e)));
            Binds<Result<int, string>>(_result.TapError(e => { }));

            Binds<UniTask<Result<int, string>>>(_result.Check(HalfU));
            Binds<Awaitable<Result<int, string>>>(_result.Check(HalfA));
            Binds<UniTask<Result<int, string>>>(_result.Check(x => HalfU(x)));
            Binds<Awaitable<Result<int, string>>>(_result.Check(x => HalfA(x)));
            Binds<Result<int, string>>(_result.Check(x => Half(x)));

            Binds<Result<int, string>>(_result.EnsureWith(x => x > 0, x => "negative: " + x));

            Binds<UniTask<int>>(_result.Match(NextU, CodeU));
            Binds<Awaitable<int>>(_result.Match(NextA, CodeA));
            Binds<UniTask<int>>(_result.Match(x => NextU(x), e => CodeU(e)));
            Binds<Awaitable<int>>(_result.Match(x => NextA(x), e => CodeA(e)));
            Binds<int>(_result.Match(x => x + 1, e => e.Length));
            Binds<UniTask<int>>(_result.Match(NextU, e => e.Length));
            Binds<UniTask<int>>(_result.Match(x => x + 1, CodeU));
            Binds<Awaitable<int>>(_result.Match(NextA, e => e.Length));
            Binds<Awaitable<int>>(_result.Match(x => x + 1, CodeA));
            Binds<UniTask<int>>(_result.Match(x => NextU(x), e => e.Length));
            Binds<UniTask<int>>(_result.Match(x => x + 1, e => CodeU(e)));
            Binds<Awaitable<int>>(_result.Match(x => NextA(x), e => e.Length));
            Binds<Awaitable<int>>(_result.Match(x => x + 1, e => CodeA(e)));

            Binds<UniTask<Result<int, int>>>(_result.MapError(CodeU));
            Binds<Awaitable<Result<int, int>>>(_result.MapError(CodeA));
            Binds<UniTask<Result<int, int>>>(_result.MapError(e => CodeU(e)));
            Binds<Awaitable<Result<int, int>>>(_result.MapError(e => CodeA(e)));
            Binds<Result<int, int>>(_result.MapError(e => e.Length));

            Binds<UniTask<Result<int, string>>>(_result.OrElse(FallbackU));
            Binds<Awaitable<Result<int, string>>>(_result.OrElse(FallbackA));
            Binds<UniTask<Result<int, string>>>(_result.OrElse(() => FallbackU()));
            Binds<Awaitable<Result<int, string>>>(_result.OrElse(() => FallbackA()));
            Binds<Result<int, string>>(_result.OrElse(() => Result<int, string>.Success(0)));

            Binds<UniTask<int>>(_result.Finally(DescribeU));
            Binds<Awaitable<int>>(_result.Finally(DescribeA));
            Binds<UniTask<int>>(_result.Finally(res => DescribeU(res)));
            Binds<Awaitable<int>>(_result.Finally(res => DescribeA(res)));
            Binds<int>(_result.Finally(res => res.IsSuccess ? 1 : 0));

            Binds<UniTask<Result<int, string>>>(_result.MapSafe(NextU, ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.MapSafe(NextA, ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(_result.MapSafe(x => NextU(x), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.MapSafe(x => NextA(x), ex => ex.Message));
            Binds<Result<int, string>>(_result.MapSafe(x => x + 1, ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(_result.BindSafe(HalfU, ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.BindSafe(HalfA, ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(_result.BindSafe(x => HalfU(x), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.BindSafe(x => HalfA(x), ex => ex.Message));
            Binds<Result<int, string>>(_result.BindSafe(x => Result<int, string>.Success(x), ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(_result.TapSafe(LogU, ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.TapSafe(LogA, ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(_result.TapSafe(x => LogU(x), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.TapSafe(x => LogA(x), ex => ex.Message));
            Binds<Result<int, string>>(_result.TapSafe(x => { }, ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(_result.TapSafe(TickU, ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.TapSafe(TickA, ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(_result.TapSafe(() => TickU(), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.TapSafe(() => TickA(), ex => ex.Message));
            Binds<Result<int, string>>(_result.TapSafe(() => { }, ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(_result.Or(HalfU(1)));
            Binds<Awaitable<Result<int, string>>>(_result.Or(HalfA(1)));
            Binds<Result<int, string>>(_result.Or(Result<int, string>.Success(2)));
        }

        /// <summary>On a UniTask&lt;Result&lt;T, E&gt;&gt;: the receiver picks the UniTask overloads.</summary>
        public static void OnUniTaskResult()
        {
            Binds<UniTask<Result<int, string>>>(LoadResultU().Map(async x => await NextU(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Map(NextU));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Map(x => NextU(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Map(x => x + 1));

            Binds<UniTask<Result<int, string>>>(LoadResultU().Bind(async x => await HalfU(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Bind(HalfU));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Bind(x => HalfU(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Bind(x => Result<int, string>.Success(x)));

            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(async x => await LogU(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(LogU));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(x => LogU(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(x => { }));

            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(async () => await TickU()));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(TickU));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(() => TickU()));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(() => { }));

            Binds<UniTask<Result<int, string>>>(LoadResultU().Ensure(async x => await PositiveU(x), "negative"));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Ensure(PositiveU, "negative"));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Ensure(x => PositiveU(x), "negative"));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Ensure(x => x > 0, "negative"));

            Binds<UniTask<Result<int, string>>>(LoadResultU().TapError(async e => await ReportU(e)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapError(ReportU));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapError(e => ReportU(e)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapError(e => { }));

            Binds<UniTask<Result<int, string>>>(LoadResultU().Check(async x => await HalfU(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Check(HalfU));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Check(x => HalfU(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Check(x => Half(x)));

            Binds<UniTask<Result<int, string>>>(LoadResultU().EnsureWith(x => x > 0, x => "negative: " + x));

            Binds<UniTask<int>>(LoadResultU().Match(async x => await NextU(x), async e => await CodeU(e)));
            Binds<UniTask<int>>(LoadResultU().Match(NextU, CodeU));
            Binds<UniTask<int>>(LoadResultU().Match(x => NextU(x), e => CodeU(e)));
            Binds<UniTask<int>>(LoadResultU().Match(x => x + 1, e => e.Length));
            Binds<UniTask<int>>(LoadResultU().Match(async x => await NextU(x), e => e.Length));
            Binds<UniTask<int>>(LoadResultU().Match(x => x + 1, async e => await CodeU(e)));
            Binds<UniTask<int>>(LoadResultU().Match(NextU, e => e.Length));
            Binds<UniTask<int>>(LoadResultU().Match(x => x + 1, CodeU));
            Binds<UniTask<int>>(LoadResultU().Match(x => NextU(x), e => e.Length));
            Binds<UniTask<int>>(LoadResultU().Match(x => x + 1, e => CodeU(e)));

            Binds<UniTask<Result<int, int>>>(LoadResultU().MapError(async e => await CodeU(e)));
            Binds<UniTask<Result<int, int>>>(LoadResultU().MapError(CodeU));
            Binds<UniTask<Result<int, int>>>(LoadResultU().MapError(e => CodeU(e)));
            Binds<UniTask<Result<int, int>>>(LoadResultU().MapError(e => e.Length));

            Binds<UniTask<Result<int, string>>>(LoadResultU().OrElse(async () => await FallbackU()));
            Binds<UniTask<Result<int, string>>>(LoadResultU().OrElse(FallbackU));
            Binds<UniTask<Result<int, string>>>(LoadResultU().OrElse(() => FallbackU()));
            Binds<UniTask<Result<int, string>>>(LoadResultU().OrElse(() => Result<int, string>.Success(0)));

            Binds<UniTask<int>>(LoadResultU().Finally(async res => await DescribeU(res)));
            Binds<UniTask<int>>(LoadResultU().Finally(DescribeU));
            Binds<UniTask<int>>(LoadResultU().Finally(res => DescribeU(res)));
            Binds<UniTask<int>>(LoadResultU().Finally(res => res.IsSuccess ? 1 : 0));

            Binds<UniTask<Result<int, string>>>(LoadResultU().MapSafe(async x => await NextU(x), ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().MapSafe(NextU, ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().MapSafe(x => NextU(x), ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().MapSafe(x => x + 1, ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(LoadResultU().BindSafe(async x => await HalfU(x), ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().BindSafe(HalfU, ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().BindSafe(x => HalfU(x), ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().BindSafe(x => Result<int, string>.Success(x), ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(LoadResultU().TapSafe(async x => await LogU(x), ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapSafe(LogU, ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapSafe(x => LogU(x), ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapSafe(x => { }, ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(LoadResultU().TapSafe(async () => await TickU(), ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapSafe(TickU, ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapSafe(() => TickU(), ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapSafe(() => { }, ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(LoadResultU().Or(HalfU(1)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Or(Result<int, string>.Success(2)));
        }

        /// <summary>On an Awaitable&lt;Result&lt;T, E&gt;&gt;: the receiver picks the Awaitable overloads.</summary>
        public static void OnAwaitableResult()
        {
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Map(async x => await NextA(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Map(NextA));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Map(x => NextA(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Map(x => x + 1));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().Bind(async x => await HalfA(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Bind(HalfA));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Bind(x => HalfA(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Bind(x => Result<int, string>.Success(x)));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(async x => await LogA(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(LogA));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(x => LogA(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(x => { }));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(async () => await TickA()));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(TickA));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(() => TickA()));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(() => { }));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().Ensure(async x => await PositiveA(x), "negative"));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Ensure(PositiveA, "negative"));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Ensure(x => PositiveA(x), "negative"));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Ensure(x => x > 0, "negative"));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapError(async e => await ReportA(e)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapError(ReportA));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapError(e => ReportA(e)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapError(e => { }));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().Check(async x => await HalfA(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Check(HalfA));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Check(x => HalfA(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Check(x => Half(x)));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().EnsureWith(x => x > 0, x => "negative: " + x));

            Binds<Awaitable<int>>(LoadResultA().Match(async x => await NextA(x), async e => await CodeA(e)));
            Binds<Awaitable<int>>(LoadResultA().Match(NextA, CodeA));
            Binds<Awaitable<int>>(LoadResultA().Match(x => NextA(x), e => CodeA(e)));
            Binds<Awaitable<int>>(LoadResultA().Match(x => x + 1, e => e.Length));
            Binds<Awaitable<int>>(LoadResultA().Match(async x => await NextA(x), e => e.Length));
            Binds<Awaitable<int>>(LoadResultA().Match(x => x + 1, async e => await CodeA(e)));
            Binds<Awaitable<int>>(LoadResultA().Match(NextA, e => e.Length));
            Binds<Awaitable<int>>(LoadResultA().Match(x => x + 1, CodeA));
            Binds<Awaitable<int>>(LoadResultA().Match(x => NextA(x), e => e.Length));
            Binds<Awaitable<int>>(LoadResultA().Match(x => x + 1, e => CodeA(e)));

            Binds<Awaitable<Result<int, int>>>(LoadResultA().MapError(async e => await CodeA(e)));
            Binds<Awaitable<Result<int, int>>>(LoadResultA().MapError(CodeA));
            Binds<Awaitable<Result<int, int>>>(LoadResultA().MapError(e => CodeA(e)));
            Binds<Awaitable<Result<int, int>>>(LoadResultA().MapError(e => e.Length));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().OrElse(async () => await FallbackA()));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().OrElse(FallbackA));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().OrElse(() => FallbackA()));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().OrElse(() => Result<int, string>.Success(0)));

            Binds<Awaitable<int>>(LoadResultA().Finally(async res => await DescribeA(res)));
            Binds<Awaitable<int>>(LoadResultA().Finally(DescribeA));
            Binds<Awaitable<int>>(LoadResultA().Finally(res => DescribeA(res)));
            Binds<Awaitable<int>>(LoadResultA().Finally(res => res.IsSuccess ? 1 : 0));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().MapSafe(async x => await NextA(x), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().MapSafe(NextA, ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().MapSafe(x => NextA(x), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().MapSafe(x => x + 1, ex => ex.Message));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().BindSafe(async x => await HalfA(x), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().BindSafe(HalfA, ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().BindSafe(x => HalfA(x), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().BindSafe(x => Result<int, string>.Success(x), ex => ex.Message));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapSafe(async x => await LogA(x), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapSafe(LogA, ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapSafe(x => LogA(x), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapSafe(x => { }, ex => ex.Message));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapSafe(async () => await TickA(), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapSafe(TickA, ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapSafe(() => TickA(), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapSafe(() => { }, ex => ex.Message));

            Binds<Awaitable<Result<int, string>>>(LoadResultA().Or(HalfA(1)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Or(Result<int, string>.Success(2)));
        }

        /// <summary>On a plain Maybe&lt;T&gt;.</summary>
        public static void OnMaybe()
        {
            Binds<UniTask<Maybe<int>>>(_maybe.Map(NextU));
            Binds<Awaitable<Maybe<int>>>(_maybe.Map(NextA));
            Binds<UniTask<Maybe<int>>>(_maybe.Map(x => NextU(x)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Map(x => NextA(x)));
            Binds<Maybe<int>>(_maybe.Map(x => x + 1));

            Binds<UniTask<Maybe<int>>>(_maybe.Bind(SomeU));
            Binds<Awaitable<Maybe<int>>>(_maybe.Bind(SomeA));
            Binds<UniTask<Maybe<int>>>(_maybe.Bind(x => SomeU(x)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Bind(x => SomeA(x)));
            Binds<Maybe<int>>(_maybe.Bind(x => Maybe<int>.From(x)));

            Binds<UniTask<Maybe<int>>>(_maybe.Tap(LogU));
            Binds<Awaitable<Maybe<int>>>(_maybe.Tap(LogA));
            Binds<UniTask<Maybe<int>>>(_maybe.Tap(x => LogU(x)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Tap(x => LogA(x)));
            Binds<Maybe<int>>(_maybe.Tap(x => { }));

            Binds<UniTask<int>>(_maybe.Match(NextU, ZeroU));
            Binds<Awaitable<int>>(_maybe.Match(NextA, ZeroA));
            Binds<UniTask<int>>(_maybe.Match(x => NextU(x), () => ZeroU()));
            Binds<Awaitable<int>>(_maybe.Match(x => NextA(x), () => ZeroA()));
            Binds<int>(_maybe.Match(x => x + 1, () => 0));
            Binds<UniTask<int>>(_maybe.Match(NextU, () => 0));
            Binds<UniTask<int>>(_maybe.Match(x => x + 1, ZeroU));
            Binds<Awaitable<int>>(_maybe.Match(NextA, () => 0));
            Binds<Awaitable<int>>(_maybe.Match(x => x + 1, ZeroA));
            Binds<UniTask<int>>(_maybe.Match(x => NextU(x), () => 0));
            Binds<UniTask<int>>(_maybe.Match(x => x + 1, () => ZeroU()));
            Binds<Awaitable<int>>(_maybe.Match(x => NextA(x), () => 0));
            Binds<Awaitable<int>>(_maybe.Match(x => x + 1, () => ZeroA()));

            Binds<UniTask<Maybe<int>>>(_maybe.OrElse(NoneU));
            Binds<Awaitable<Maybe<int>>>(_maybe.OrElse(NoneA));
            Binds<UniTask<Maybe<int>>>(_maybe.OrElse(() => NoneU()));
            Binds<Awaitable<Maybe<int>>>(_maybe.OrElse(() => NoneA()));
            Binds<Maybe<int>>(_maybe.OrElse(() => Maybe<int>.None));

            Binds<UniTask<Result<int, string>>>(_maybe.OrElse(FallbackU));
            Binds<Awaitable<Result<int, string>>>(_maybe.OrElse(FallbackA));
            Binds<UniTask<Result<int, string>>>(_maybe.OrElse(() => FallbackU()));
            Binds<Awaitable<Result<int, string>>>(_maybe.OrElse(() => FallbackA()));
            Binds<Result<int, string>>(_maybe.OrElse(() => Result<int, string>.Success(0)));

            Binds<UniTask<Maybe<int>>>(_maybe.Finally(ObserveU));
            Binds<Awaitable<Maybe<int>>>(_maybe.Finally(ObserveA));
            Binds<UniTask<Maybe<int>>>(_maybe.Finally(mb => ObserveU(mb)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Finally(mb => ObserveA(mb)));
            Binds<Maybe<int>>(_maybe.Finally(mb => { }));

            Binds<UniTask<Maybe<int>>>(_maybe.Where(PositiveU));
            Binds<Awaitable<Maybe<int>>>(_maybe.Where(PositiveA));
            Binds<UniTask<Maybe<int>>>(_maybe.Where(x => PositiveU(x)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Where(x => PositiveA(x)));
            Binds<Maybe<int>>(_maybe.Where(x => x > 0));

            Binds<UniTask<Maybe<int>>>(_maybe.Select(NextU));
            Binds<Awaitable<Maybe<int>>>(_maybe.Select(NextA));
            Binds<UniTask<Maybe<int>>>(_maybe.Select(x => NextU(x)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Select(x => NextA(x)));
            Binds<Maybe<int>>(_maybe.Select(x => x + 1));

            Binds<UniTask<Maybe<int>>>(_maybe.SelectMany(SomeU, SumU));
            Binds<Awaitable<Maybe<int>>>(_maybe.SelectMany(SomeA, SumA));
            Binds<UniTask<Maybe<int>>>(_maybe.SelectMany(x => SomeU(x), (x, y) => SumU(x, y)));
            Binds<Awaitable<Maybe<int>>>(_maybe.SelectMany(x => SomeA(x), (x, y) => SumA(x, y)));
            Binds<Maybe<int>>(_maybe.SelectMany(x => Maybe<int>.From(x), (x, y) => x + y));
            Binds<UniTask<Maybe<int>>>(_maybe.SelectMany(SomeU, (x, y) => x + y));
            Binds<UniTask<Maybe<int>>>(_maybe.SelectMany(x => Maybe<int>.From(x), SumU));
            Binds<Awaitable<Maybe<int>>>(_maybe.SelectMany(SomeA, (x, y) => x + y));
            Binds<Awaitable<Maybe<int>>>(_maybe.SelectMany(x => Maybe<int>.From(x), SumA));
            Binds<UniTask<Maybe<int>>>(_maybe.SelectMany(x => SomeU(x), (x, y) => x + y));
            Binds<UniTask<Maybe<int>>>(_maybe.SelectMany(x => Maybe<int>.From(x), (x, y) => SumU(x, y)));
            Binds<Awaitable<Maybe<int>>>(_maybe.SelectMany(x => SomeA(x), (x, y) => x + y));
            Binds<Awaitable<Maybe<int>>>(_maybe.SelectMany(x => Maybe<int>.From(x), (x, y) => SumA(x, y)));

            Binds<UniTask<Maybe<int>>>(_maybe.Execute(LogU));
            Binds<Awaitable<Maybe<int>>>(_maybe.Execute(LogA));
            Binds<UniTask<Maybe<int>>>(_maybe.Execute(x => LogU(x)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Execute(x => LogA(x)));
            Binds<Maybe<int>>(_maybe.Execute(x => { }));

            Binds<UniTask<Maybe<int>>>(_maybe.ExecuteNoValue(TickU));
            Binds<Awaitable<Maybe<int>>>(_maybe.ExecuteNoValue(TickA));
            Binds<UniTask<Maybe<int>>>(_maybe.ExecuteNoValue(() => TickU()));
            Binds<Awaitable<Maybe<int>>>(_maybe.ExecuteNoValue(() => TickA()));
            Binds<Maybe<int>>(_maybe.ExecuteNoValue(() => { }));
        }

        /// <summary>On a UniTask&lt;Maybe&lt;T&gt;&gt;.</summary>
        public static void OnUniTaskMaybe()
        {
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Map(async x => await NextU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Map(NextU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Map(x => NextU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Map(x => x + 1));

            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Bind(async x => await SomeU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Bind(SomeU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Bind(x => SomeU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Bind(x => Maybe<int>.From(x)));

            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Tap(async x => await LogU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Tap(LogU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Tap(x => LogU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Tap(x => { }));

            Binds<UniTask<int>>(LoadMaybeU().Match(async x => await NextU(x), async () => await ZeroU()));
            Binds<UniTask<int>>(LoadMaybeU().Match(NextU, ZeroU));
            Binds<UniTask<int>>(LoadMaybeU().Match(x => NextU(x), () => ZeroU()));
            Binds<UniTask<int>>(LoadMaybeU().Match(x => x + 1, () => 0));
            Binds<UniTask<int>>(LoadMaybeU().Match(async x => await NextU(x), () => 0));
            Binds<UniTask<int>>(LoadMaybeU().Match(x => x + 1, async () => await ZeroU()));
            Binds<UniTask<int>>(LoadMaybeU().Match(NextU, () => 0));
            Binds<UniTask<int>>(LoadMaybeU().Match(x => x + 1, ZeroU));
            Binds<UniTask<int>>(LoadMaybeU().Match(x => NextU(x), () => 0));
            Binds<UniTask<int>>(LoadMaybeU().Match(x => x + 1, () => ZeroU()));

            Binds<UniTask<Maybe<int>>>(LoadMaybeU().OrElse(async () => await NoneU()));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().OrElse(NoneU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().OrElse(() => NoneU()));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().OrElse(() => Maybe<int>.None));

            Binds<UniTask<Result<int, string>>>(LoadMaybeU().OrElse(async () => await FallbackU()));
            Binds<UniTask<Result<int, string>>>(LoadMaybeU().OrElse(FallbackU));
            Binds<UniTask<Result<int, string>>>(LoadMaybeU().OrElse(() => FallbackU()));
            Binds<UniTask<Result<int, string>>>(LoadMaybeU().OrElse(() => Result<int, string>.Success(0)));

            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Finally(async mb => await ObserveU(mb)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Finally(ObserveU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Finally(mb => ObserveU(mb)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Finally(mb => { }));

            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Where(async x => await PositiveU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Where(PositiveU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Where(x => PositiveU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Where(x => x > 0));

            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Select(async x => await NextU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Select(NextU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Select(x => NextU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Select(x => x + 1));

            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(async x => await SomeU(x), async (x, y) => await SumU(x, y)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(SomeU, SumU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(x => SomeU(x), (x, y) => SumU(x, y)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(x => Maybe<int>.From(x), (x, y) => x + y));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(async x => await SomeU(x), (x, y) => x + y));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(x => Maybe<int>.From(x), async (x, y) => await SumU(x, y)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(SomeU, (x, y) => x + y));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(x => Maybe<int>.From(x), SumU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(x => SomeU(x), (x, y) => x + y));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().SelectMany(x => Maybe<int>.From(x), (x, y) => SumU(x, y)));

            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Execute(async x => await LogU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Execute(LogU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Execute(x => LogU(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Execute(x => { }));

            Binds<UniTask<Maybe<int>>>(LoadMaybeU().ExecuteNoValue(async () => await TickU()));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().ExecuteNoValue(TickU));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().ExecuteNoValue(() => TickU()));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().ExecuteNoValue(() => { }));
        }

        /// <summary>On an Awaitable&lt;Maybe&lt;T&gt;&gt;.</summary>
        public static void OnAwaitableMaybe()
        {
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Map(async x => await NextA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Map(NextA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Map(x => NextA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Map(x => x + 1));

            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Bind(async x => await SomeA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Bind(SomeA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Bind(x => SomeA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Bind(x => Maybe<int>.From(x)));

            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Tap(async x => await LogA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Tap(LogA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Tap(x => LogA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Tap(x => { }));

            Binds<Awaitable<int>>(LoadMaybeA().Match(async x => await NextA(x), async () => await ZeroA()));
            Binds<Awaitable<int>>(LoadMaybeA().Match(NextA, ZeroA));
            Binds<Awaitable<int>>(LoadMaybeA().Match(x => NextA(x), () => ZeroA()));
            Binds<Awaitable<int>>(LoadMaybeA().Match(x => x + 1, () => 0));
            Binds<Awaitable<int>>(LoadMaybeA().Match(async x => await NextA(x), () => 0));
            Binds<Awaitable<int>>(LoadMaybeA().Match(x => x + 1, async () => await ZeroA()));
            Binds<Awaitable<int>>(LoadMaybeA().Match(NextA, () => 0));
            Binds<Awaitable<int>>(LoadMaybeA().Match(x => x + 1, ZeroA));
            Binds<Awaitable<int>>(LoadMaybeA().Match(x => NextA(x), () => 0));
            Binds<Awaitable<int>>(LoadMaybeA().Match(x => x + 1, () => ZeroA()));

            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().OrElse(async () => await NoneA()));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().OrElse(NoneA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().OrElse(() => NoneA()));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().OrElse(() => Maybe<int>.None));

            Binds<Awaitable<Result<int, string>>>(LoadMaybeA().OrElse(async () => await FallbackA()));
            Binds<Awaitable<Result<int, string>>>(LoadMaybeA().OrElse(FallbackA));
            Binds<Awaitable<Result<int, string>>>(LoadMaybeA().OrElse(() => FallbackA()));
            Binds<Awaitable<Result<int, string>>>(LoadMaybeA().OrElse(() => Result<int, string>.Success(0)));

            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Finally(async mb => await ObserveA(mb)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Finally(ObserveA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Finally(mb => ObserveA(mb)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Finally(mb => { }));

            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Where(async x => await PositiveA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Where(PositiveA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Where(x => PositiveA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Where(x => x > 0));

            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Select(async x => await NextA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Select(NextA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Select(x => NextA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Select(x => x + 1));

            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(async x => await SomeA(x), async (x, y) => await SumA(x, y)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(SomeA, SumA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(x => SomeA(x), (x, y) => SumA(x, y)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(x => Maybe<int>.From(x), (x, y) => x + y));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(async x => await SomeA(x), (x, y) => x + y));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(x => Maybe<int>.From(x), async (x, y) => await SumA(x, y)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(SomeA, (x, y) => x + y));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(x => Maybe<int>.From(x), SumA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(x => SomeA(x), (x, y) => x + y));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().SelectMany(x => Maybe<int>.From(x), (x, y) => SumA(x, y)));

            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Execute(async x => await LogA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Execute(LogA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Execute(x => LogA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Execute(x => { }));

            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().ExecuteNoValue(async () => await TickA()));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().ExecuteNoValue(TickA));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().ExecuteNoValue(() => TickA()));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().ExecuteNoValue(() => { }));
        }

        /// <summary>On sequences: TryFirst and TryLast on IEnumerable&lt;T&gt;, Choose on IEnumerable&lt;Maybe&lt;T&gt;&gt;; plain and as UniTask / Awaitable.</summary>
        public static void OnSequences()
        {
            Binds<UniTask<Maybe<int>>>(_numbers.TryFirst(PositiveU));
            Binds<Awaitable<Maybe<int>>>(_numbers.TryFirst(PositiveA));
            Binds<UniTask<Maybe<int>>>(_numbers.TryFirst(x => PositiveU(x)));
            Binds<Awaitable<Maybe<int>>>(_numbers.TryFirst(x => PositiveA(x)));
            Binds<Maybe<int>>(_numbers.TryFirst(x => x > 0));
            Binds<UniTask<Maybe<int>>>(LoadListU().TryFirst(async x => await PositiveU(x)));
            Binds<UniTask<Maybe<int>>>(LoadListU().TryFirst(PositiveU));
            Binds<UniTask<Maybe<int>>>(LoadListU().TryFirst(x => PositiveU(x)));
            Binds<UniTask<Maybe<int>>>(LoadListU().TryFirst(x => x > 0));
            Binds<Awaitable<Maybe<int>>>(LoadListA().TryFirst(async x => await PositiveA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadListA().TryFirst(PositiveA));
            Binds<Awaitable<Maybe<int>>>(LoadListA().TryFirst(x => PositiveA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadListA().TryFirst(x => x > 0));

            Binds<UniTask<Maybe<int>>>(_numbers.TryLast(PositiveU));
            Binds<Awaitable<Maybe<int>>>(_numbers.TryLast(PositiveA));
            Binds<UniTask<Maybe<int>>>(_numbers.TryLast(x => PositiveU(x)));
            Binds<Awaitable<Maybe<int>>>(_numbers.TryLast(x => PositiveA(x)));
            Binds<Maybe<int>>(_numbers.TryLast(x => x > 0));
            Binds<UniTask<Maybe<int>>>(LoadListU().TryLast(async x => await PositiveU(x)));
            Binds<UniTask<Maybe<int>>>(LoadListU().TryLast(PositiveU));
            Binds<UniTask<Maybe<int>>>(LoadListU().TryLast(x => PositiveU(x)));
            Binds<UniTask<Maybe<int>>>(LoadListU().TryLast(x => x > 0));
            Binds<Awaitable<Maybe<int>>>(LoadListA().TryLast(async x => await PositiveA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadListA().TryLast(PositiveA));
            Binds<Awaitable<Maybe<int>>>(LoadListA().TryLast(x => PositiveA(x)));
            Binds<Awaitable<Maybe<int>>>(LoadListA().TryLast(x => x > 0));

            Binds<UniTask<IEnumerable<int>>>(_maybes.Choose(NextU));
            Binds<Awaitable<IEnumerable<int>>>(_maybes.Choose(NextA));
            Binds<UniTask<IEnumerable<int>>>(_maybes.Choose(x => NextU(x)));
            Binds<Awaitable<IEnumerable<int>>>(_maybes.Choose(x => NextA(x)));
            Binds<IEnumerable<int>>(_maybes.Choose(x => x + 1));
            Binds<UniTask<IEnumerable<int>>>(LoadMaybesU().Choose(async x => await NextU(x)));
            Binds<UniTask<IEnumerable<int>>>(LoadMaybesU().Choose(NextU));
            Binds<UniTask<IEnumerable<int>>>(LoadMaybesU().Choose(x => NextU(x)));
            Binds<UniTask<IEnumerable<int>>>(LoadMaybesU().Choose(x => x + 1));
            Binds<Awaitable<IEnumerable<int>>>(LoadMaybesA().Choose(async x => await NextA(x)));
            Binds<Awaitable<IEnumerable<int>>>(LoadMaybesA().Choose(NextA));
            Binds<Awaitable<IEnumerable<int>>>(LoadMaybesA().Choose(x => NextA(x)));
            Binds<Awaitable<IEnumerable<int>>>(LoadMaybesA().Choose(x => x + 1));
        }

        /// <summary>The static factories: Result.Of, SuccessIf, FailureIf, Combine, CombineValues.</summary>
        public static void Factories()
        {
            Binds<UniTask<Result<int, string>>>(Result.Of(ZeroU, ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(Result.Of(ZeroA, ex => ex.Message));
            Binds<UniTask<Result<int, string>>>(Result.Of(() => ZeroU(), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(Result.Of(() => ZeroA(), ex => ex.Message));
            Binds<Result<int, string>>(Result.Of(() => 0, ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(Result.SuccessIf(TrueU, 1, "no"));
            Binds<Awaitable<Result<int, string>>>(Result.SuccessIf(TrueA, 1, "no"));
            Binds<UniTask<Result<int, string>>>(Result.SuccessIf(() => TrueU(), 1, "no"));
            Binds<Awaitable<Result<int, string>>>(Result.SuccessIf(() => TrueA(), 1, "no"));
            Binds<Result<int, string>>(Result.SuccessIf(() => true, 1, "no"));

            Binds<UniTask<Result<int, string>>>(Result.FailureIf(TrueU, 1, "no"));
            Binds<Awaitable<Result<int, string>>>(Result.FailureIf(TrueA, 1, "no"));
            Binds<UniTask<Result<int, string>>>(Result.FailureIf(() => TrueU(), 1, "no"));
            Binds<Awaitable<Result<int, string>>>(Result.FailureIf(() => TrueA(), 1, "no"));
            Binds<Result<int, string>>(Result.FailureIf(() => true, 1, "no"));

            Binds<UniTask<Result<Unit, string>>>(Result.Combine(HalfU(1), HalfU(2)));

            Binds<UniTask<Result<(int, int), string>>>(Result.CombineValues(HalfU(1), HalfU(2)));

            Binds<Awaitable<Result<Unit, string>>>(Result.Combine(HalfA(1), HalfA(2)));

            Binds<Awaitable<Result<(int, int), string>>>(Result.CombineValues(HalfA(1), HalfA(2)));
        }

        /// <summary>
        /// The state-passing overloads (#81) with both defines: synchronous, on plain receivers, so neither backend is
        /// involved. Each of the 17 with a lambda, a static lambda, a method group, a ValueTuple state, a
        /// CancellationToken state and a typed null state (102 pins). A callback that returns a task binds an asynchronous
        /// state overload instead (#105, <see cref="AsyncStatePassing"/>), or one still reserved for it
        /// (<see cref="Reserved"/>, <c>ReservedProbe</c>).
        /// </summary>
        public static void StatePassing()
        {
            var tuple = (bonus: 1, name: "c");

            Binds<Result<int, string>>(_result.Map(_context, (x, c) => x + c.Bonus));
            Binds<Result<int, string>>(_result.Map(_context, static (x, c) => x + c.Bonus));
            Binds<Result<int, string>>(_result.Map(_context, AddBonus));
            Binds<Result<int, string>>(_result.Map(tuple, (x, s) => x + s.bonus));
            Binds<Result<int, string>>(_result.Map(System.Threading.CancellationToken.None, (x, ct) => ct.IsCancellationRequested ? 0 : x));
            Binds<Result<int, string>>(_result.Map((Context)null, (x, c) => x));

            Binds<Result<int, string>>(_result.Bind(_context, (x, c) => Half(x + c.Bonus)));
            Binds<Result<int, string>>(_result.Bind(_context, static (x, c) => Half(x + c.Bonus)));
            Binds<Result<int, string>>(_result.Bind(_context, HalfWith));
            Binds<Result<int, string>>(_result.Bind(tuple, (x, s) => Half(x + s.bonus)));
            Binds<Result<int, string>>(_result.Bind(System.Threading.CancellationToken.None, (x, ct) => Half(x)));
            Binds<Result<int, string>>(_result.Bind((Context)null, (x, c) => Half(x)));

            Binds<Result<int, string>>(_result.Tap(_context, (x, c) => c.Seen = x));
            Binds<Result<int, string>>(_result.Tap(_context, static (x, c) => c.Seen = x));
            Binds<Result<int, string>>(_result.Tap(_context, LogWith));
            Binds<Result<int, string>>(_result.Tap(tuple, (x, s) => { }));
            Binds<Result<int, string>>(_result.Tap(System.Threading.CancellationToken.None, (x, ct) => { }));
            Binds<Result<int, string>>(_result.Tap((Context)null, (x, c) => { }));

            Binds<Result<int, string>>(_result.Ensure(_context, (x, c) => x > c.Bonus, "too small"));
            Binds<Result<int, string>>(_result.Ensure(_context, static (x, c) => x > c.Bonus, "too small"));
            Binds<Result<int, string>>(_result.Ensure(_context, AboveBonus, "too small"));
            Binds<Result<int, string>>(_result.Ensure(tuple, (x, s) => x > s.bonus, tuple.name));
            Binds<Result<int, string>>(_result.Ensure(System.Threading.CancellationToken.None, (x, ct) => !ct.IsCancellationRequested, "canceled"));
            Binds<Result<int, string>>(_result.Ensure((Context)null, (x, c) => c == null, "no context"));

            Binds<int>(_result.Match(_context, (x, c) => x + c.Bonus, (e, c) => -c.Bonus));
            Binds<int>(_result.Match(_context, static (x, c) => x + c.Bonus, static (e, c) => -c.Bonus));
            Binds<int>(_result.Match(_context, AddBonus, CodeWith));
            Binds<int>(_result.Match(tuple, (x, s) => x + s.bonus, (e, s) => -s.bonus));
            Binds<int>(_result.Match(System.Threading.CancellationToken.None, (x, ct) => x, (e, ct) => -1));
            Binds<int>(_result.Match((Context)null, (x, c) => x, (e, c) => -1));

            Binds<Result<int, int>>(_result.MapError(_context, (e, c) => e.Length + c.Bonus));
            Binds<Result<int, int>>(_result.MapError(_context, static (e, c) => e.Length + c.Bonus));
            Binds<Result<int, int>>(_result.MapError(_context, CodeWith));
            Binds<Result<int, int>>(_result.MapError(tuple, (e, s) => e.Length + s.bonus));
            Binds<Result<int, int>>(_result.MapError(System.Threading.CancellationToken.None, (e, ct) => e.Length));
            Binds<Result<int, int>>(_result.MapError((Context)null, (e, c) => e.Length));

            Binds<Result<int, string>>(_result.OrElse(_context, c => Result<int, string>.Success(c.Bonus)));
            Binds<Result<int, string>>(_result.OrElse(_context, static c => Result<int, string>.Success(c.Bonus)));
            Binds<Result<int, string>>(_result.OrElse(_context, FallbackWith));
            Binds<Result<int, string>>(_result.OrElse(tuple, s => Result<int, string>.Success(s.bonus)));
            Binds<Result<int, string>>(_result.OrElse(System.Threading.CancellationToken.None, ct => Result<int, string>.Failure("canceled")));
            Binds<Result<int, string>>(_result.OrElse((Context)null, c => Result<int, string>.Success(0)));

            Binds<int>(_result.Finally(_context, (r, c) => r.IsSuccess ? c.Bonus : 0));
            Binds<int>(_result.Finally(_context, static (r, c) => r.IsSuccess ? c.Bonus : 0));
            Binds<int>(_result.Finally(_context, DescribeWith));
            Binds<int>(_result.Finally(tuple, (r, s) => r.IsSuccess ? s.bonus : 0));
            Binds<int>(_result.Finally(System.Threading.CancellationToken.None, (r, ct) => r.IsSuccess ? 1 : 0));
            Binds<int>(_result.Finally((Context)null, (r, c) => r.IsSuccess ? 1 : 0));

            Binds<Result<int, string>>(_result.TapError(_context, (e, c) => c.Seen = e.Length));
            Binds<Result<int, string>>(_result.TapError(_context, static (e, c) => c.Seen = e.Length));
            Binds<Result<int, string>>(_result.TapError(_context, ReportWith));
            Binds<Result<int, string>>(_result.TapError(tuple, (e, s) => { }));
            Binds<Result<int, string>>(_result.TapError(System.Threading.CancellationToken.None, (e, ct) => { }));
            Binds<Result<int, string>>(_result.TapError((Context)null, (e, c) => { }));

            Binds<Result<int, string>>(_result.Check(_context, (x, c) => Half(x + c.Bonus)));
            Binds<Result<int, string>>(_result.Check(_context, static (x, c) => Half(x + c.Bonus)));
            Binds<Result<int, string>>(_result.Check(_context, HalfWith));
            Binds<Result<int, string>>(_result.Check(tuple, (x, s) => Half(x + s.bonus)));
            Binds<Result<int, string>>(_result.Check(System.Threading.CancellationToken.None, (x, ct) => Half(x)));
            Binds<Result<int, string>>(_result.Check((Context)null, (x, c) => Half(x)));

            Binds<Result<int, string>>(_result.EnsureWith(_context, (x, c) => x > c.Bonus, (x, c) => "below " + c.Bonus));
            Binds<Result<int, string>>(_result.EnsureWith(_context, static (x, c) => x > c.Bonus, static (x, c) => "below " + c.Bonus));
            Binds<Result<int, string>>(_result.EnsureWith(_context, AboveBonus, ErrorWith));
            Binds<Result<int, string>>(_result.EnsureWith(tuple, (x, s) => x > s.bonus, (x, s) => s.name));
            Binds<Result<int, string>>(_result.EnsureWith(System.Threading.CancellationToken.None, (x, ct) => !ct.IsCancellationRequested, (x, ct) => "canceled"));
            Binds<Result<int, string>>(_result.EnsureWith((Context)null, (x, c) => c == null, (x, c) => "context"));

            Binds<Maybe<int>>(_maybe.Map(_context, (x, c) => x + c.Bonus));
            Binds<Maybe<int>>(_maybe.Map(_context, static (x, c) => x + c.Bonus));
            Binds<Maybe<int>>(_maybe.Map(_context, AddBonus));
            Binds<Maybe<int>>(_maybe.Map(tuple, (x, s) => x + s.bonus));
            Binds<Maybe<int>>(_maybe.Map(System.Threading.CancellationToken.None, (x, ct) => ct.IsCancellationRequested ? 0 : x));
            Binds<Maybe<int>>(_maybe.Map((Context)null, (x, c) => x));

            Binds<Maybe<int>>(_maybe.Bind(_context, (x, c) => Maybe<int>.From(x + c.Bonus)));
            Binds<Maybe<int>>(_maybe.Bind(_context, static (x, c) => Maybe<int>.From(x + c.Bonus)));
            Binds<Maybe<int>>(_maybe.Bind(_context, SomeWith));
            Binds<Maybe<int>>(_maybe.Bind(tuple, (x, s) => Maybe<int>.From(x + s.bonus)));
            Binds<Maybe<int>>(_maybe.Bind(System.Threading.CancellationToken.None, (x, ct) => Maybe<int>.None));
            Binds<Maybe<int>>(_maybe.Bind((Context)null, (x, c) => Maybe<int>.From(x)));

            Binds<Maybe<int>>(_maybe.Tap(_context, (x, c) => c.Seen = x));
            Binds<Maybe<int>>(_maybe.Tap(_context, static (x, c) => c.Seen = x));
            Binds<Maybe<int>>(_maybe.Tap(_context, LogWith));
            Binds<Maybe<int>>(_maybe.Tap(tuple, (x, s) => { }));
            Binds<Maybe<int>>(_maybe.Tap(System.Threading.CancellationToken.None, (x, ct) => { }));
            Binds<Maybe<int>>(_maybe.Tap((Context)null, (x, c) => { }));

            Binds<Maybe<int>>(_maybe.Where(_context, (x, c) => x > c.Bonus));
            Binds<Maybe<int>>(_maybe.Where(_context, static (x, c) => x > c.Bonus));
            Binds<Maybe<int>>(_maybe.Where(_context, AboveBonus));
            Binds<Maybe<int>>(_maybe.Where(tuple, (x, s) => x > s.bonus));
            Binds<Maybe<int>>(_maybe.Where(System.Threading.CancellationToken.None, (x, ct) => !ct.IsCancellationRequested));
            Binds<Maybe<int>>(_maybe.Where((Context)null, (x, c) => c == null));

            Binds<int>(_maybe.Match(_context, (x, c) => x + c.Bonus, c => -c.Bonus));
            Binds<int>(_maybe.Match(_context, static (x, c) => x + c.Bonus, static c => -c.Bonus));
            Binds<int>(_maybe.Match(_context, AddBonus, ZeroWith));
            Binds<int>(_maybe.Match(tuple, (x, s) => x + s.bonus, s => -s.bonus));
            Binds<int>(_maybe.Match(System.Threading.CancellationToken.None, (x, ct) => x, ct => -1));
            Binds<int>(_maybe.Match((Context)null, (x, c) => x, c => -1));

            Binds<Result<int, string>>(_maybe.ToResultWith(_context, c => "missing " + c.Bonus));
            Binds<Result<int, string>>(_maybe.ToResultWith(_context, static c => "missing " + c.Bonus));
            Binds<Result<int, string>>(_maybe.ToResultWith(_context, MissingWith));
            Binds<Result<int, string>>(_maybe.ToResultWith(tuple, s => s.name));
            Binds<Result<int, string>>(_maybe.ToResultWith(System.Threading.CancellationToken.None, ct => "canceled"));
            Binds<Result<int, string>>(_maybe.ToResultWith((Context)null, c => "missing"));
        }

        /// <summary>
        /// The overloads still reserved for #105, one per backend for each of the 3 state overloads whose callback
        /// returns a type parameter or void and whose asynchronous form is not shipped yet: obsolete as errors, so a
        /// callback that returns a task, given with a state, does not compile (CS0619, <c>ReservedProbe</c>) instead of
        /// binding the synchronous overload with the task as its value or dropping it. This method is obsolete itself,
        /// so C# compiles its calls, and each pin shows the reserved overload a call binds (6 pins). The reserved
        /// overloads of Result's Map, Tap and Match became the asynchronous state overloads with the same signatures in
        /// 1.8.0 (#105), those of TapError and of Maybe's Map, Tap and Match after it (#238); their pins are in
        /// <see cref="AsyncStatePassing"/>. The synchronous lambdas, method groups and typed null states of
        /// <see cref="StatePassing"/> still bind the synchronous overloads.
        /// </summary>
        [Obsolete("Pins the overloads reserved for #105, which a call outside an obsolete member cannot reach.")]
        public static void Reserved()
        {
            Binds<UniTask<Result<int, int>>>(_result.MapError(_context, static (e, c) => CodeU(e)));
            Binds<Awaitable<Result<int, int>>>(_result.MapError(_context, static (e, c) => CodeA(e)));
            Binds<UniTask<int>>(_result.Finally(_context, static (r, c) => DescribeU(r)));
            Binds<Awaitable<int>>(_result.Finally(_context, static (r, c) => DescribeA(r)));
            Binds<UniTask<Result<int, string>>>(_maybe.ToResultWith(_context, static c => MissingU(c.Bonus)));
            Binds<Awaitable<Result<int, string>>>(_maybe.ToResultWith(_context, static c => MissingA(c.Bonus)));
        }

        /// <summary>
        /// The state-passing overloads of the async shapes with both defines (#105, #212): Result's Map, Bind, Tap, Ensure
        /// and Match, once per backend. On a plain receiver a callback that returns a task picks the backend (the
        /// reserved Map, Tap and Match of 1.7.0 bind the same signatures); on a task receiver the receiver does, so a
        /// synchronous callback (#212), a callback that returns a task and an async lambda (#105) all bind that
        /// backend's overload. With named arguments, a CancellationToken state and in a chain too (46 pins). Then the
        /// asynchronous state overloads of #238, the same way (46 pins): OrElse, TapError and Check of Result and Map,
        /// Bind, Tap and Match of Maybe, on a plain receiver (the reserved TapError and the reserved Map, Tap and Match
        /// of Maybe bind the same signatures) and on a task receiver, which takes no synchronous callback with a state
        /// yet. An async lambda on a plain receiver, and the forms of behavior-contract.md section 10 (B3), are in
        /// <c>ReservedProbe</c>.
        /// </summary>
        public static void AsyncStatePassing()
        {
            var token = System.Threading.CancellationToken.None;

            Binds<UniTask<Result<int, string>>>(_result.Map(_context, static (x, c) => NextU(x + c.Bonus)));
            Binds<Awaitable<Result<int, string>>>(_result.Map(_context, static (x, c) => NextA(x + c.Bonus)));
            Binds<UniTask<Result<int, string>>>(_result.Bind(_context, static (x, c) => HalfU(x + c.Bonus)));
            Binds<Awaitable<Result<int, string>>>(_result.Bind(_context, static (x, c) => HalfA(x + c.Bonus)));
            Binds<UniTask<Result<int, string>>>(_result.Tap(_context, static (x, c) => LogU(x)));
            Binds<Awaitable<Result<int, string>>>(_result.Tap(_context, static (x, c) => LogA(x)));
            Binds<UniTask<Result<int, string>>>(_result.Ensure(_context, static (x, c) => PositiveU(x - c.Bonus), "negative"));
            Binds<Awaitable<Result<int, string>>>(_result.Ensure(_context, static (x, c) => PositiveA(x - c.Bonus), "negative"));
            Binds<UniTask<int>>(_result.Match(_context, static (x, c) => NextU(x), static (e, c) => CodeU(e)));
            Binds<Awaitable<int>>(_result.Match(_context, static (x, c) => NextA(x), static (e, c) => CodeA(e)));

            Binds<UniTask<Result<int, string>>>(_result.Map(state: _context, asyncSelector: static (x, c) => NextU(x)));
            Binds<Awaitable<Result<int, string>>>(_result.Map(state: _context, asyncSelector: static (x, c) => NextA(x)));
            Binds<UniTask<Result<int, string>>>(_result.Bind(token, static (x, ct) => HalfU(x)));
            Binds<Awaitable<Result<int, string>>>(_result.Bind(token, static (x, ct) => HalfA(x)));

            Binds<UniTask<Result<int, string>>>(LoadResultU().Map(_context, static (x, c) => x + c.Bonus));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Map(_context, static (x, c) => x + c.Bonus));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Bind(_context, HalfWith));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Bind(_context, HalfWith));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(_context, static (x, c) => c.Seen = x));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(_context, static (x, c) => c.Seen = x));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Ensure(_context, AboveBonus, "below"));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Ensure(_context, AboveBonus, "below"));
            Binds<UniTask<int>>(LoadResultU().Match(_context, static (x, c) => x + c.Bonus, CodeWith));
            Binds<Awaitable<int>>(LoadResultA().Match(_context, static (x, c) => x + c.Bonus, CodeWith));

            Binds<UniTask<Result<int, string>>>(LoadResultU().Map(_context, static (x, c) => NextU(x + c.Bonus)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Map(_context, static (x, c) => NextA(x + c.Bonus)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Bind(_context, static (x, c) => HalfU(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Bind(_context, static (x, c) => HalfA(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(_context, static (x, c) => LogU(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(_context, static (x, c) => LogA(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Ensure(_context, static (x, c) => PositiveU(x), "negative"));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Ensure(_context, static (x, c) => PositiveA(x), "negative"));
            Binds<UniTask<int>>(LoadResultU().Match(_context, static (x, c) => NextU(x), static (e, c) => CodeU(e)));
            Binds<Awaitable<int>>(LoadResultA().Match(_context, static (x, c) => NextA(x), static (e, c) => CodeA(e)));

            Binds<UniTask<Result<int, string>>>(LoadResultU().Map(token, static async (x, ct) => await NextU(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Map(token, static async (x, ct) => await NextA(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Bind(token, static async (x, ct) => await HalfU(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Bind(token, static async (x, ct) => await HalfA(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Tap(token, static async (x, ct) => await LogU(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Tap(token, static async (x, ct) => await LogA(x)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Ensure(token, static async (x, ct) => await PositiveU(x), "negative"));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Ensure(token, static async (x, ct) => await PositiveA(x), "negative"));
            Binds<UniTask<int>>(LoadResultU().Match(token, static async (x, ct) => await NextU(x), static async (e, ct) => await CodeU(e)));
            Binds<Awaitable<int>>(LoadResultA().Match(token, static async (x, ct) => await NextA(x), static async (e, ct) => await CodeA(e)));

            Binds<UniTask<Result<int, string>>>(_result.Tap(_context, static (x, c) => LogU(x)).Map(x => x + 1));
            Binds<Awaitable<Result<int, string>>>(_result.Tap(_context, static (x, c) => LogA(x)).Map(x => x + 1));

            // #238, a plain receiver: the callback's task picks the backend.
            Binds<UniTask<Result<int, string>>>(_result.OrElse(_context, static c => FallbackU()));
            Binds<Awaitable<Result<int, string>>>(_result.OrElse(_context, static c => FallbackA()));
            Binds<UniTask<Result<int, string>>>(_result.TapError(_context, static (e, c) => ReportU(e)));
            Binds<Awaitable<Result<int, string>>>(_result.TapError(_context, static (e, c) => ReportA(e)));
            Binds<UniTask<Result<int, string>>>(_result.Check(_context, static (x, c) => HalfU(x + c.Bonus)));
            Binds<Awaitable<Result<int, string>>>(_result.Check(_context, static (x, c) => HalfA(x + c.Bonus)));
            Binds<UniTask<Maybe<int>>>(_maybe.Map(_context, static (x, c) => NextU(x)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Map(_context, static (x, c) => NextA(x)));
            Binds<UniTask<Maybe<int>>>(_maybe.Bind(_context, static (x, c) => SomeU(x + c.Bonus)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Bind(_context, static (x, c) => SomeA(x + c.Bonus)));
            Binds<UniTask<Maybe<int>>>(_maybe.Tap(_context, static (x, c) => LogU(x)));
            Binds<Awaitable<Maybe<int>>>(_maybe.Tap(_context, static (x, c) => LogA(x)));
            Binds<UniTask<int>>(_maybe.Match(_context, static (x, c) => NextU(x), static c => ZeroU()));
            Binds<Awaitable<int>>(_maybe.Match(_context, static (x, c) => NextA(x), static c => ZeroA()));

            Binds<UniTask<Result<int, string>>>(_result.OrElse(state: _context, asyncFallbackFunc: static c => FallbackU()));
            Binds<Awaitable<Result<int, string>>>(_result.OrElse(state: _context, asyncFallbackFunc: static c => FallbackA()));
            Binds<UniTask<int>>(_maybe.Match(state: token, onValueAsync: static (x, ct) => NextU(x), onNoneAsync: static ct => ZeroU()));
            Binds<Awaitable<int>>(_maybe.Match(state: token, onValueAsync: static (x, ct) => NextA(x), onNoneAsync: static ct => ZeroA()));

            // #238, a task receiver: the receiver picks the backend, for a callback that returns a task and for an async lambda.
            Binds<UniTask<Result<int, string>>>(LoadResultU().OrElse(_context, static c => FallbackU()));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().OrElse(_context, static c => FallbackA()));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapError(_context, static (e, c) => ReportU(e)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapError(_context, static (e, c) => ReportA(e)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Check(_context, static (x, c) => HalfU(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Check(_context, static (x, c) => HalfA(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Map(_context, static (x, c) => NextU(x + c.Bonus)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Map(_context, static (x, c) => NextA(x + c.Bonus)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Bind(_context, static (x, c) => SomeU(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Bind(_context, static (x, c) => SomeA(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Tap(_context, static (x, c) => LogU(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Tap(_context, static (x, c) => LogA(x)));
            Binds<UniTask<int>>(LoadMaybeU().Match(_context, static (x, c) => NextU(x), static c => ZeroU()));
            Binds<Awaitable<int>>(LoadMaybeA().Match(_context, static (x, c) => NextA(x), static c => ZeroA()));

            Binds<UniTask<Result<int, string>>>(LoadResultU().OrElse(token, static async ct => await FallbackU()));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().OrElse(token, static async ct => await FallbackA()));
            Binds<UniTask<Result<int, string>>>(LoadResultU().TapError(token, static async (e, ct) => await ReportU(e)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().TapError(token, static async (e, ct) => await ReportA(e)));
            Binds<UniTask<Result<int, string>>>(LoadResultU().Check(token, static async (x, ct) => await HalfU(x)));
            Binds<Awaitable<Result<int, string>>>(LoadResultA().Check(token, static async (x, ct) => await HalfA(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Map(token, static async (x, ct) => await NextU(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Map(token, static async (x, ct) => await NextA(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Bind(token, static async (x, ct) => await SomeU(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Bind(token, static async (x, ct) => await SomeA(x)));
            Binds<UniTask<Maybe<int>>>(LoadMaybeU().Tap(token, static async (x, ct) => await LogU(x)));
            Binds<Awaitable<Maybe<int>>>(LoadMaybeA().Tap(token, static async (x, ct) => await LogA(x)));
            Binds<UniTask<int>>(LoadMaybeU().Match(token, static async (x, ct) => await NextU(x), static async ct => await ZeroU()));
            Binds<Awaitable<int>>(LoadMaybeA().Match(token, static async (x, ct) => await NextA(x), static async ct => await ZeroA()));
        }

        /// <summary>
        /// Each call of <c>Ambiguous</c>, with the async lambda's delegate type written out: once for UniTask,
        /// once for Awaitable. A typed local, a local function or a method group work the same way
        /// (Documentation~/async.md).
        /// </summary>
        public static void ExplicitForms()
        {
            Func<int, UniTask<int>> nextU = async x => await NextU(x);
            Binds<UniTask<Result<int, string>>>(_result.Map(nextU));
            Binds<Awaitable<Result<int, string>>>(_result.Map(NextAwaitable));

            static async Awaitable<int> NextAwaitable(int x) => await NextA(x);

            Binds<UniTask<Result<int, string>>>(_result.Map((Func<int, UniTask<int>>)(async x => await NextU(x))));
            Binds<Awaitable<Result<int, string>>>(_result.Map((Func<int, Awaitable<int>>)(async x => await NextA(x))));

            Binds<UniTask<Result<int, string>>>(_result.Bind((Func<int, UniTask<Result<int, string>>>)(async x => await HalfU(x))));
            Binds<Awaitable<Result<int, string>>>(_result.Bind((Func<int, Awaitable<Result<int, string>>>)(async x => await HalfA(x))));

            Binds<UniTask<Result<int, string>>>(_result.Tap((Func<int, UniTask>)(async x => await LogU(x))));
            Binds<Awaitable<Result<int, string>>>(_result.Tap((Func<int, Awaitable>)(async x => await LogA(x))));

            Binds<UniTask<Result<int, string>>>(_result.Tap((Func<UniTask>)(async () => await TickU())));
            Binds<Awaitable<Result<int, string>>>(_result.Tap((Func<Awaitable>)(async () => await TickA())));

            Binds<UniTask<Result<int, string>>>(_result.Ensure((Func<int, UniTask<bool>>)(async x => await PositiveU(x)), "negative"));
            Binds<Awaitable<Result<int, string>>>(_result.Ensure((Func<int, Awaitable<bool>>)(async x => await PositiveA(x)), "negative"));

            Binds<UniTask<Result<int, string>>>(_result.TapError((Func<string, UniTask>)(async e => await ReportU(e))));
            Binds<Awaitable<Result<int, string>>>(_result.TapError((Func<string, Awaitable>)(async e => await ReportA(e))));

            Binds<UniTask<Result<int, string>>>(_result.Check((Func<int, UniTask<Result<int, string>>>)(async x => await HalfU(x))));
            Binds<Awaitable<Result<int, string>>>(_result.Check((Func<int, Awaitable<Result<int, string>>>)(async x => await HalfA(x))));

            Binds<UniTask<int>>(_result.Match((Func<int, UniTask<int>>)(async x => await NextU(x)), (Func<string, UniTask<int>>)(async e => await CodeU(e))));
            Binds<Awaitable<int>>(_result.Match((Func<int, Awaitable<int>>)(async x => await NextA(x)), (Func<string, Awaitable<int>>)(async e => await CodeA(e))));

            Binds<UniTask<int>>(_result.Match((Func<int, UniTask<int>>)(async x => await NextU(x)), e => e.Length));
            Binds<Awaitable<int>>(_result.Match((Func<int, Awaitable<int>>)(async x => await NextA(x)), e => e.Length));

            Binds<UniTask<int>>(_result.Match(x => x + 1, (Func<string, UniTask<int>>)(async e => await CodeU(e))));
            Binds<Awaitable<int>>(_result.Match(x => x + 1, (Func<string, Awaitable<int>>)(async e => await CodeA(e))));

            Binds<UniTask<Result<int, int>>>(_result.MapError((Func<string, UniTask<int>>)(async e => await CodeU(e))));
            Binds<Awaitable<Result<int, int>>>(_result.MapError((Func<string, Awaitable<int>>)(async e => await CodeA(e))));

            Binds<UniTask<Result<int, string>>>(_result.OrElse((Func<UniTask<Result<int, string>>>)(async () => await FallbackU())));
            Binds<Awaitable<Result<int, string>>>(_result.OrElse((Func<Awaitable<Result<int, string>>>)(async () => await FallbackA())));

            Binds<UniTask<int>>(_result.Finally((Func<Result<int, string>, UniTask<int>>)(async res => await DescribeU(res))));
            Binds<Awaitable<int>>(_result.Finally((Func<Result<int, string>, Awaitable<int>>)(async res => await DescribeA(res))));

            Binds<UniTask<Result<int, string>>>(_result.MapSafe((Func<int, UniTask<int>>)(async x => await NextU(x)), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.MapSafe((Func<int, Awaitable<int>>)(async x => await NextA(x)), ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(_result.BindSafe((Func<int, UniTask<Result<int, string>>>)(async x => await HalfU(x)), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.BindSafe((Func<int, Awaitable<Result<int, string>>>)(async x => await HalfA(x)), ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(_result.TapSafe((Func<int, UniTask>)(async x => await LogU(x)), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.TapSafe((Func<int, Awaitable>)(async x => await LogA(x)), ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(_result.TapSafe((Func<UniTask>)(async () => await TickU()), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(_result.TapSafe((Func<Awaitable>)(async () => await TickA()), ex => ex.Message));

            Binds<UniTask<Maybe<int>>>(_maybe.Map((Func<int, UniTask<int>>)(async x => await NextU(x))));
            Binds<Awaitable<Maybe<int>>>(_maybe.Map((Func<int, Awaitable<int>>)(async x => await NextA(x))));

            Binds<UniTask<Maybe<int>>>(_maybe.Bind((Func<int, UniTask<Maybe<int>>>)(async x => await SomeU(x))));
            Binds<Awaitable<Maybe<int>>>(_maybe.Bind((Func<int, Awaitable<Maybe<int>>>)(async x => await SomeA(x))));

            Binds<UniTask<Maybe<int>>>(_maybe.Tap((Func<int, UniTask>)(async x => await LogU(x))));
            Binds<Awaitable<Maybe<int>>>(_maybe.Tap((Func<int, Awaitable>)(async x => await LogA(x))));

            Binds<UniTask<int>>(_maybe.Match((Func<int, UniTask<int>>)(async x => await NextU(x)), (Func<UniTask<int>>)(async () => await ZeroU())));
            Binds<Awaitable<int>>(_maybe.Match((Func<int, Awaitable<int>>)(async x => await NextA(x)), (Func<Awaitable<int>>)(async () => await ZeroA())));

            Binds<UniTask<int>>(_maybe.Match((Func<int, UniTask<int>>)(async x => await NextU(x)), () => 0));
            Binds<Awaitable<int>>(_maybe.Match((Func<int, Awaitable<int>>)(async x => await NextA(x)), () => 0));

            Binds<UniTask<int>>(_maybe.Match(x => x + 1, (Func<UniTask<int>>)(async () => await ZeroU())));
            Binds<Awaitable<int>>(_maybe.Match(x => x + 1, (Func<Awaitable<int>>)(async () => await ZeroA())));

            Binds<UniTask<Maybe<int>>>(_maybe.OrElse((Func<UniTask<Maybe<int>>>)(async () => await NoneU())));
            Binds<Awaitable<Maybe<int>>>(_maybe.OrElse((Func<Awaitable<Maybe<int>>>)(async () => await NoneA())));

            Binds<UniTask<Result<int, string>>>(_maybe.OrElse((Func<UniTask<Result<int, string>>>)(async () => await FallbackU())));
            Binds<Awaitable<Result<int, string>>>(_maybe.OrElse((Func<Awaitable<Result<int, string>>>)(async () => await FallbackA())));

            Binds<UniTask<Maybe<int>>>(_maybe.Finally((Func<Maybe<int>, UniTask>)(async mb => await ObserveU(mb))));
            Binds<Awaitable<Maybe<int>>>(_maybe.Finally((Func<Maybe<int>, Awaitable>)(async mb => await ObserveA(mb))));

            Binds<UniTask<Maybe<int>>>(_maybe.Where((Func<int, UniTask<bool>>)(async x => await PositiveU(x))));
            Binds<Awaitable<Maybe<int>>>(_maybe.Where((Func<int, Awaitable<bool>>)(async x => await PositiveA(x))));

            Binds<UniTask<Maybe<int>>>(_maybe.Select((Func<int, UniTask<int>>)(async x => await NextU(x))));
            Binds<Awaitable<Maybe<int>>>(_maybe.Select((Func<int, Awaitable<int>>)(async x => await NextA(x))));

            Binds<UniTask<Maybe<int>>>(_maybe.SelectMany((Func<int, UniTask<Maybe<int>>>)(async x => await SomeU(x)), (Func<int, int, UniTask<int>>)(async (x, y) => await SumU(x, y))));
            Binds<Awaitable<Maybe<int>>>(_maybe.SelectMany((Func<int, Awaitable<Maybe<int>>>)(async x => await SomeA(x)), (Func<int, int, Awaitable<int>>)(async (x, y) => await SumA(x, y))));

            Binds<UniTask<Maybe<int>>>(_maybe.SelectMany((Func<int, UniTask<Maybe<int>>>)(async x => await SomeU(x)), (x, y) => x + y));
            Binds<Awaitable<Maybe<int>>>(_maybe.SelectMany((Func<int, Awaitable<Maybe<int>>>)(async x => await SomeA(x)), (x, y) => x + y));

            Binds<UniTask<Maybe<int>>>(_maybe.SelectMany(x => Maybe<int>.From(x), (Func<int, int, UniTask<int>>)(async (x, y) => await SumU(x, y))));
            Binds<Awaitable<Maybe<int>>>(_maybe.SelectMany(x => Maybe<int>.From(x), (Func<int, int, Awaitable<int>>)(async (x, y) => await SumA(x, y))));

            Binds<UniTask<Maybe<int>>>(_maybe.Execute((Func<int, UniTask>)(async x => await LogU(x))));
            Binds<Awaitable<Maybe<int>>>(_maybe.Execute((Func<int, Awaitable>)(async x => await LogA(x))));

            Binds<UniTask<Maybe<int>>>(_maybe.ExecuteNoValue((Func<UniTask>)(async () => await TickU())));
            Binds<Awaitable<Maybe<int>>>(_maybe.ExecuteNoValue((Func<Awaitable>)(async () => await TickA())));

            Binds<UniTask<Maybe<int>>>(_numbers.TryFirst((Func<int, UniTask<bool>>)(async x => await PositiveU(x))));
            Binds<Awaitable<Maybe<int>>>(_numbers.TryFirst((Func<int, Awaitable<bool>>)(async x => await PositiveA(x))));

            Binds<UniTask<Maybe<int>>>(_numbers.TryLast((Func<int, UniTask<bool>>)(async x => await PositiveU(x))));
            Binds<Awaitable<Maybe<int>>>(_numbers.TryLast((Func<int, Awaitable<bool>>)(async x => await PositiveA(x))));

            Binds<UniTask<IEnumerable<int>>>(_maybes.Choose((Func<int, UniTask<int>>)(async x => await NextU(x))));
            Binds<Awaitable<IEnumerable<int>>>(_maybes.Choose((Func<int, Awaitable<int>>)(async x => await NextA(x))));

            Binds<UniTask<Result<int, string>>>(Result.Of((Func<UniTask<int>>)(async () => await ZeroU()), ex => ex.Message));
            Binds<Awaitable<Result<int, string>>>(Result.Of((Func<Awaitable<int>>)(async () => await ZeroA()), ex => ex.Message));

            Binds<UniTask<Result<int, string>>>(Result.SuccessIf((Func<UniTask<bool>>)(async () => await TrueU()), 1, "no"));
            Binds<Awaitable<Result<int, string>>>(Result.SuccessIf((Func<Awaitable<bool>>)(async () => await TrueA()), 1, "no"));

            Binds<UniTask<Result<int, string>>>(Result.FailureIf((Func<UniTask<bool>>)(async () => await TrueU()), 1, "no"));
            Binds<Awaitable<Result<int, string>>>(Result.FailureIf((Func<Awaitable<bool>>)(async () => await TrueA()), 1, "no"));
        }

#if NOPE_AMBIGUITY_PROBE
        /// <summary>The calls C# cannot resolve with both defines: an async lambda where both flavours apply.</summary>
        public static void Ambiguous()
        {
            _ = _result.Map(async x => await NextU(x)); // expect CS0121
            _ = _result.Bind(async x => await HalfU(x)); // expect CS0121
            _ = _result.Tap(async x => await LogU(x)); // expect CS0121
            _ = _result.Tap(async () => await TickU()); // expect CS0121
            _ = _result.Ensure(async x => await PositiveU(x), "negative"); // expect CS0121
            _ = _result.TapError(async e => await ReportU(e)); // expect CS0121
            _ = _result.Check(async x => await HalfU(x)); // expect CS0121
            _ = _result.Match(async x => await NextU(x), async e => await CodeU(e)); // expect CS0121
            _ = _result.Match(async x => await NextU(x), e => e.Length); // expect CS0121
            _ = _result.Match(x => x + 1, async e => await CodeU(e)); // expect CS0121
            _ = _result.MapError(async e => await CodeU(e)); // expect CS0121
            _ = _result.OrElse(async () => await FallbackU()); // expect CS0121
            _ = _result.Finally(async res => await DescribeU(res)); // expect CS0121
            _ = _result.MapSafe(async x => await NextU(x), ex => ex.Message); // expect CS0121
            _ = _result.BindSafe(async x => await HalfU(x), ex => ex.Message); // expect CS0121
            _ = _result.TapSafe(async x => await LogU(x), ex => ex.Message); // expect CS0121
            _ = _result.TapSafe(async () => await TickU(), ex => ex.Message); // expect CS0121
            _ = _maybe.Map(async x => await NextU(x)); // expect CS0121
            _ = _maybe.Bind(async x => await SomeU(x)); // expect CS0121
            _ = _maybe.Tap(async x => await LogU(x)); // expect CS0121
            _ = _maybe.Match(async x => await NextU(x), async () => await ZeroU()); // expect CS0121
            _ = _maybe.Match(async x => await NextU(x), () => 0); // expect CS0121
            _ = _maybe.Match(x => x + 1, async () => await ZeroU()); // expect CS0121
            _ = _maybe.OrElse(async () => await NoneU()); // expect CS0121
            _ = _maybe.OrElse(async () => await FallbackU()); // expect CS0121
            _ = _maybe.Finally(async mb => await ObserveU(mb)); // expect CS0121
            _ = _maybe.Where(async x => await PositiveU(x)); // expect CS0121
            _ = _maybe.Select(async x => await NextU(x)); // expect CS0121
            _ = _maybe.SelectMany(async x => await SomeU(x), async (x, y) => await SumU(x, y)); // expect CS0121
            _ = _maybe.SelectMany(async x => await SomeU(x), (x, y) => x + y); // expect CS0121
            _ = _maybe.SelectMany(x => Maybe<int>.From(x), async (x, y) => await SumU(x, y)); // expect CS0121
            _ = _maybe.Execute(async x => await LogU(x)); // expect CS0121
            _ = _maybe.ExecuteNoValue(async () => await TickU()); // expect CS0121
            _ = _numbers.TryFirst(async x => await PositiveU(x)); // expect CS0121
            _ = _numbers.TryLast(async x => await PositiveU(x)); // expect CS0121
            _ = _maybes.Choose(async x => await NextU(x)); // expect CS0121
            _ = Result.Of(async () => await ZeroU(), ex => ex.Message); // expect CS0121
            _ = Result.SuccessIf(async () => await TrueU(), 1, "no"); // expect CS0121
            _ = Result.FailureIf(async () => await TrueU(), 1, "no"); // expect CS0121
        }

        /// <summary>
        /// The calls with a state that do not compile. A callback that returns a task, given with a state to one of
        /// the 3 shapes still reserved for #105, binds a reserved overload, which is obsolete as an error: CS0619. An
        /// async lambda, or a lambda that only throws, fits the reserved or the asynchronous state overloads (#105,
        /// #238) of both backends and neither is better: CS0121, as in <c>Ambiguous</c>; with one backend, the reserved
        /// ones are CS0619 (dotnet/tests/NOPE.Analyzers.Tests/ReservedStateOverloadTests.cs) and the others bind that
        /// backend's overload. The last twelve are the forms of behavior-contract.md section 10 (B3) that fail with
        /// CS0121 with any defines: an untyped null, default or throw-only callback given with a state to Ensure, or to
        /// Bind with explicit type arguments (since #105), and to OrElse, or to Check and Maybe's Bind with explicit type
        /// arguments (since #238), fits the synchronous and the asynchronous overload alike.
        /// </summary>
        public static void ReservedProbe()
        {
            _ = _result.MapError(_context, static (e, c) => CodeU(e)); // expect CS0619
            _ = _result.MapError(_context, static (e, c) => CodeA(e)); // expect CS0619
            _ = _result.Finally(_context, static (r, c) => DescribeU(r)); // expect CS0619
            _ = _result.Finally(_context, static (r, c) => DescribeA(r)); // expect CS0619
            _ = _maybe.ToResultWith(_context, static c => MissingU(c.Bonus)); // expect CS0619
            _ = _maybe.ToResultWith(_context, static c => MissingA(c.Bonus)); // expect CS0619
            _ = _result.Map(_context, async (x, c) => await NextU(x)); // expect CS0121
            _ = _result.Tap(_context, async (x, c) => await LogU(x)); // expect CS0121
            _ = _result.Match(_context, async (x, c) => await NextU(x), async (e, c) => await CodeU(e)); // expect CS0121
            _ = _result.MapError(_context, async (e, c) => await CodeA(e)); // expect CS0121
            _ = _result.Finally(_context, async (r, c) => await DescribeU(r)); // expect CS0121
            _ = _result.TapError(_context, async (e, c) => await ReportA(e)); // expect CS0121
            _ = _maybe.Map(_context, async (x, c) => await NextU(x)); // expect CS0121
            _ = _maybe.Tap(_context, async (x, c) => await LogA(x)); // expect CS0121
            _ = _maybe.Match(_context, async (x, c) => await NextA(x), async c => await ZeroA()); // expect CS0121
            _ = _maybe.ToResultWith(_context, async c => await MissingU(c.Bonus)); // expect CS0121
            _ = _result.Tap(_context, static (x, c) => throw new InvalidOperationException()); // expect CS0121
            _ = _result.Tap(_context, static (x, c) => { throw new InvalidOperationException(); }); // expect CS0121
            _ = _result.TapError(_context, static (e, c) => throw new InvalidOperationException()); // expect CS0121
            _ = _maybe.Tap(_context, static (x, c) => throw new InvalidOperationException()); // expect CS0121
            _ = _result.Bind(_context, async (x, c) => await HalfU(x)); // expect CS0121
            _ = _result.Ensure(_context, async (x, c) => await PositiveU(x), "negative"); // expect CS0121
            _ = _result.OrElse(_context, async c => await FallbackA()); // expect CS0121
            _ = _result.Check(_context, async (x, c) => await HalfU(x)); // expect CS0121
            _ = _maybe.Bind(_context, async (x, c) => await SomeA(x)); // expect CS0121
            _ = _result.Ensure(_context, static (x, c) => throw new InvalidOperationException(), "negative"); // expect CS0121
            _ = _result.Ensure(_context, null, "negative"); // expect CS0121
            _ = _result.Ensure(_context, default, "negative"); // expect CS0121
            _ = _result.Bind<int, int, string, Context>(_context, static (x, c) => throw new InvalidOperationException()); // expect CS0121
            _ = _result.Bind<int, int, string, Context>(_context, null); // expect CS0121
            _ = _result.OrElse(_context, static c => throw new InvalidOperationException()); // expect CS0121
            _ = _result.OrElse(_context, null); // expect CS0121
            _ = _result.OrElse(_context, default); // expect CS0121
            _ = _result.Check<int, int, string, Context>(_context, static (x, c) => throw new InvalidOperationException()); // expect CS0121
            _ = _result.Check<int, int, string, Context>(_context, null); // expect CS0121
            _ = _maybe.Bind<int, int, Context>(_context, static (x, c) => throw new InvalidOperationException()); // expect CS0121
            _ = _maybe.Bind<int, int, Context>(_context, null); // expect CS0121
        }
#endif
    }
}
#endif
