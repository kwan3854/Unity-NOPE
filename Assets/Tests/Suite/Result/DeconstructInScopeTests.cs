using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

// A compile test (#90): Deconstruct of Result and Maybe is an extension method in NOPE.Runtime.Core.Result and
// NOPE.Runtime.Core.Maybe, not a member. User code that has its own Deconstruct of the same arity in its own
// namespace, and imports those namespaces at the top of the file, keeps calling its own: the compiler looks in the
// caller's namespace before the using directives of the file. A member of Result or Maybe would have taken these
// calls over, silently with var. The user's methods give a string first, so the file only compiles if the calls bind
// to them. DeconstructBindingTests of NOPE.Analyzers.Tests checks the other layouts with the compilers of Unity: the
// user's method imported at the same level as NOPE's namespace is CS0121, and NOPE's namespace imported inside the
// caller's namespace block finds NOPE's method first.
namespace NOPE.Tests.Suite.Results.UserCode
{
    internal static class UserDeconstructExtensions
    {
        public const string Success = "the user's success";
        public const string Failure = "the user's failure";
        public const string Some = "the user's some";
        public const string None = "the user's none";

        public static void Deconstruct<T, E>(this Result<T, E> result, out string state, out T value, out E error)
        {
            state = result.IsSuccess ? Success : Failure;
            result.TryGetValue(out value);
            result.TryGetError(out error);
        }

        public static void Deconstruct<T>(this Maybe<T> maybe, out string state, out T value)
        {
            state = maybe.HasValue ? Some : None;
            maybe.TryGetValue(out value);
        }
    }

    public sealed class DeconstructInScopeTests
    {
        [Test]
        public void Result_Deconstruct_AUserExtensionInTheCallersNamespace_WinsOverNopeRuntimeCoreResult()
        {
            var (state, value, error) = Result<int, string>.Success(42);
            string bound = state;

            Assert.That(bound, Is.EqualTo(UserDeconstructExtensions.Success));
            Assert.That(value, Is.EqualTo(42));
            Assert.That(error, Is.Null);
            Assert.That(Result<int, string>.Failure("e") is (UserDeconstructExtensions.Failure, _, "e"), Is.True, "a positional pattern");
        }

        [Test]
        public void Maybe_Deconstruct_AUserExtensionInTheCallersNamespace_WinsOverNopeRuntimeCoreMaybe()
        {
            var (state, value) = Maybe<int>.From(7);
            string bound = state;

            Assert.That(bound, Is.EqualTo(UserDeconstructExtensions.Some));
            Assert.That(value, Is.EqualTo(7));
            Assert.That(Maybe<int>.None is (UserDeconstructExtensions.None, 0), Is.True, "a positional pattern");
        }
    }
}
