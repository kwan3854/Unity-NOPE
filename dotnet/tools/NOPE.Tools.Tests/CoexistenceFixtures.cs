using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;

// CoexistenceTests reads these classes as IL with the checks of tools/ApiCoverage/Coexistence.cs. Nothing here is
// ever executed. System.Linq stands in for the libraries of the smoke test, which this assembly does not reference.

namespace NOPE.Tools.Tests.CoexistenceFixtures
{
    /// <summary>Uses of the runtime, one way each: a call, a call in a lambda, a call in an async method, a static method.</summary>
    internal static class Surface
    {
        public static Result<int, string> Call(Result<int, string> result) => result.Map(value => value + 1);

        public static Func<UniTask<Result<int, string>>, UniTask<Result<int, string>>> InLambda() => task => task.Map(value => value + 1);

        public static async UniTask<int> InStateMachine(UniTask<Maybe<int>> maybe) => (await maybe.Where(value => value > 0)).GetValueOrDefault();

        public static Result<int, string> Static() => Result.SuccessIf(true, 1, "no");

        public static NopeErrorKind EnumInASignature(NopeError error) => error.Kind;
    }

    /// <summary>Names runtime types without using a member of them.</summary>
    internal static class NamesOnly
    {
        public static object BoxUnit(Unit unit) => unit;

        public static object BoxKind(NopeErrorKind kind) => kind;
    }

    /// <summary>Foreign calls: one direct, one in a lambda, one in an async method.</summary>
    internal static class Calls
    {
        public static IEnumerable<int> Direct(IEnumerable<int> source) => source.Select(value => value + 1);

        public static Func<IEnumerable<int>, int> InLambda() => source => source.Count();

        public static async Task<int> InStateMachine(Task<int[]> source) => (await source.ConfigureAwait(false)).Sum();
    }

    /// <summary>The same bodies as <see cref="Calls"/>.</summary>
    internal static class Twin
    {
        public static IEnumerable<int> Direct(IEnumerable<int> source) => source.Select(value => value + 1);

        public static Func<IEnumerable<int>, int> InLambda() => source => source.Count();

        public static async Task<int> InStateMachine(Task<int[]> source) => (await source.ConfigureAwait(false)).Sum();
    }

    /// <summary><see cref="Calls"/> with the calls of the lambda and the async method bound to other methods.</summary>
    internal static class Rebound
    {
        public static IEnumerable<int> Direct(IEnumerable<int> source) => source.Select(value => value + 1);

        public static Func<IEnumerable<int>, int> InLambda() => source => source.Max();

        public static async Task<int> InStateMachine(Task<int[]> source) => (await source.ConfigureAwait(false)).Max();
    }

    /// <summary><see cref="Calls"/> without one method, and with one more.</summary>
    internal static class Mismatched
    {
        public static IEnumerable<int> Direct(IEnumerable<int> source) => source.Select(value => value + 1);

        public static Func<IEnumerable<int>, int> InLambda() => source => source.Count();

        public static int Extra(IEnumerable<int> source) => source.Count();
    }
}
