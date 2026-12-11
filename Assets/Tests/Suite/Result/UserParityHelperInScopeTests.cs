using System;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

// A compile test (#91): the parity operators TapError, Check, EnsureWith and GetValueOrDefault are new extension methods
// in the 1.x namespace NOPE.Runtime.Core.Result. User code that wrote its own helpers with those names in its own
// namespace, and imports NOPE.Runtime.Core.Result at the top of the file, keeps calling its own helpers after the
// upgrade: the compiler looks in the caller's namespace before the using directives of the file. Each helper returns a
// string, so the file only compiles if the call binds to it. The other layouts (CS0121 for a helper imported next to
// NOPE.Runtime.Core.Result; NOPE's method, without a diagnostic, for NOPE's using inside the caller's namespace block, a
// helper that needs an optional parameter's default or a params array, or a helper that takes the receiver as in) are
// pinned by dotnet/tests/NOPE.Analyzers.Tests/ParityOperatorBindingTests on Roslyn 3.8, 4.3 and 5.6, and listed in
// behavior-contract.md, section 10.
namespace NOPE.Tests.Suite.Results.UserCode
{
    internal static class UserResultHelpers
    {
        public const string Marker = "the user's helper";

        public static string TapError<T, E>(this Result<T, E> result, Action<E> action) => Marker + " TapError";

        public static string Check<T, K, E>(this Result<T, E> result, Func<T, Result<K, E>> binder) => Marker + " Check";

        public static string EnsureWith<T, E>(this Result<T, E> result, Func<T, bool> predicate, Func<T, E> errorFactory) => Marker + " EnsureWith";

        public static string GetValueOrDefault<T, E>(this Result<T, E> result, T defaultValue = default) => Marker + " GetValueOrDefault";
    }

    public sealed class UserParityHelperInScopeTests
    {
        [Test]
        public void ParityOperators_AUserHelperInTheCallersNamespace_WinsOverNopeRuntimeCoreResult()
        {
            var ok = Result<int, string>.Success(1);

            string tapError = ok.TapError(e => { });
            string check = ok.Check(x => Result<int, string>.Success(x));
            string ensureWith = ok.EnsureWith(x => true, x => "e");
            string getValueOrDefault = ok.GetValueOrDefault();

            Assert.That(tapError, Is.EqualTo(UserResultHelpers.Marker + " TapError"));
            Assert.That(check, Is.EqualTo(UserResultHelpers.Marker + " Check"));
            Assert.That(ensureWith, Is.EqualTo(UserResultHelpers.Marker + " EnsureWith"));
            Assert.That(getValueOrDefault, Is.EqualTo(UserResultHelpers.Marker + " GetValueOrDefault"));
        }

        [Test]
        public void ParityOperators_AUserHelperInTheCallersNamespace_LeavesTheRestOfTheNamespaceUsable()
        {
            // The import is in use: the file is the upgrade case, not a file that only names the namespace.
            Assert.That(Result<int, string>.Success(1).Map(x => x + 1).Value, Is.EqualTo(2));
        }
    }
}
