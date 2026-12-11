// Conversions between CSharpFunctionalExtensions' Maybe<T> and NOPE's Maybe<T>, for a project in the middle of a
// migration (the guide: Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md).
// Both directions copy the value, or its absence; nothing is allocated.
using Cfe = CSharpFunctionalExtensions;
using Nope = NOPE.Runtime.Core.Maybe;

namespace NOPE.Samples.CSharpFunctionalExtensionsInterop
{
    /// <summary><c>ToNope()</c> and <c>ToCfe()</c> for <c>Maybe&lt;T&gt;</c>.</summary>
    public static class CfeMaybeInterop
    {
        /// <summary>CSharpFunctionalExtensions' <c>Maybe&lt;T&gt;</c> as NOPE's <c>Maybe&lt;T&gt;</c>.</summary>
        public static Nope.Maybe<T> ToNope<T>(this Cfe.Maybe<T> maybe)
        {
            return maybe.HasValue ? Nope.Maybe<T>.From(maybe.Value) : Nope.Maybe<T>.None;
        }

        /// <summary>NOPE's <c>Maybe&lt;T&gt;</c> as CSharpFunctionalExtensions' <c>Maybe&lt;T&gt;</c>.</summary>
        public static Cfe.Maybe<T> ToCfe<T>(this Nope.Maybe<T> maybe)
        {
            return maybe.HasValue ? Cfe.Maybe<T>.From(maybe.Value) : Cfe.Maybe<T>.None;
        }
    }
}
