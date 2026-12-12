// Conversions between CSharpFunctionalExtensions' four result types and NOPE's Result<T, E>, for a project in the middle
// of a migration (the guide: Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md).
//
//   CSharpFunctionalExtensions   ToNope()                       NOPE                 back to CSharpFunctionalExtensions
//   Result<T, E>                 ->                             Result<T, E>         ToCfe()
//   Result<T>                    ->                             Result<T, string>    ToCfeResult()
//   UnitResult<E>                ->                             Result<Unit, E>      ToCfeUnitResult()
//   Result                       ->                             Result<Unit, string> ToCfeResult()
//
// Both directions copy the state and the value or the error; nothing else is converted, and nothing is allocated.
// One case has no CSharpFunctionalExtensions equivalent: a NOPE failure whose error is null, or an empty string for a
// string error. CSharpFunctionalExtensions refuses it (its Failure factories throw ArgumentNullException), so ToCfe(),
// ToCfeResult() and ToCfeUnitResult() throw for it too. default(Result<T, E>) is such a failure when E is a reference
// type or a Nullable<>. For a value-type E (an enum, a struct) it is a failure holding default(E), which converts to a
// CSharpFunctionalExtensions failure holding default(E), without an exception.
using NOPE.Runtime.Core;
using Cfe = CSharpFunctionalExtensions;
using Nope = NOPE.Runtime.Core.Result;

namespace NOPE.Samples.CSharpFunctionalExtensionsInterop
{
    /// <summary>
    /// <c>ToNope()</c> and <c>ToCfe()</c> for <c>Result</c>: convert at the boundary between code that still uses
    /// CSharpFunctionalExtensions and code that uses NOPE.
    /// </summary>
    public static class CfeResultInterop
    {
        /// <summary>CSharpFunctionalExtensions' <c>Result&lt;T, E&gt;</c> as NOPE's <c>Result&lt;T, E&gt;</c>.</summary>
        public static Nope.Result<T, E> ToNope<T, E>(this Cfe.Result<T, E> result)
        {
            return result.IsSuccess
                ? Nope.Result<T, E>.Success(result.Value)
                : Nope.Result<T, E>.Failure(result.Error);
        }

        /// <summary>CSharpFunctionalExtensions' <c>Result&lt;T&gt;</c> as NOPE's <c>Result&lt;T, string&gt;</c>.</summary>
        public static Nope.Result<T, string> ToNope<T>(this Cfe.Result<T> result)
        {
            return result.IsSuccess
                ? Nope.Result<T, string>.Success(result.Value)
                : Nope.Result<T, string>.Failure(result.Error);
        }

        /// <summary>CSharpFunctionalExtensions' <c>UnitResult&lt;E&gt;</c> as NOPE's <c>Result&lt;Unit, E&gt;</c>.</summary>
        public static Nope.Result<Unit, E> ToNope<E>(this Cfe.UnitResult<E> result)
        {
            return result.IsSuccess
                ? Nope.Result<Unit, E>.Success(Unit.Value)
                : Nope.Result<Unit, E>.Failure(result.Error);
        }

        /// <summary>CSharpFunctionalExtensions' <c>Result</c> (no value) as NOPE's <c>Result&lt;Unit, string&gt;</c>.</summary>
        public static Nope.Result<Unit, string> ToNope(this Cfe.Result result)
        {
            return result.IsSuccess
                ? Nope.Result<Unit, string>.Success(Unit.Value)
                : Nope.Result<Unit, string>.Failure(result.Error);
        }

        /// <summary>
        /// NOPE's <c>Result&lt;T, E&gt;</c> as CSharpFunctionalExtensions' <c>Result&lt;T, E&gt;</c>. Throws
        /// <see cref="System.ArgumentNullException"/> for a failure whose error is null or an empty string, which
        /// CSharpFunctionalExtensions cannot represent: <c>default(Result&lt;T, E&gt;)</c> is one when <c>E</c> is a
        /// reference type or a <c>Nullable&lt;&gt;</c>. For a value-type <c>E</c>, <c>default</c> converts to a
        /// failure holding <c>default(E)</c>.
        /// </summary>
        public static Cfe.Result<T, E> ToCfe<T, E>(this Nope.Result<T, E> result)
        {
            return result.IsSuccess
                ? Cfe.Result.Success<T, E>(result.Value)
                : Cfe.Result.Failure<T, E>(result.Error);
        }

        /// <summary>
        /// NOPE's <c>Result&lt;T, string&gt;</c> as CSharpFunctionalExtensions' <c>Result&lt;T&gt;</c>. Throws
        /// <see cref="System.ArgumentNullException"/> for a failure whose error is null or empty.
        /// </summary>
        public static Cfe.Result<T> ToCfeResult<T>(this Nope.Result<T, string> result)
        {
            return result.IsSuccess
                ? Cfe.Result.Success(result.Value)
                : Cfe.Result.Failure<T>(result.Error);
        }

        /// <summary>
        /// NOPE's <c>Result&lt;Unit, string&gt;</c> as CSharpFunctionalExtensions' <c>Result</c> (no value). C# prefers
        /// this overload to <see cref="ToCfeResult{T}"/> for a <c>Result&lt;Unit, string&gt;</c>; write
        /// <c>ToCfeResult&lt;Unit&gt;()</c> for a <c>Result&lt;Unit&gt;</c>. Throws
        /// <see cref="System.ArgumentNullException"/> for a failure whose error is null or empty.
        /// </summary>
        public static Cfe.Result ToCfeResult(this Nope.Result<Unit, string> result)
        {
            return result.IsSuccess
                ? Cfe.Result.Success()
                : Cfe.Result.Failure(result.Error);
        }

        /// <summary>
        /// NOPE's <c>Result&lt;Unit, E&gt;</c> as CSharpFunctionalExtensions' <c>UnitResult&lt;E&gt;</c>. Throws
        /// <see cref="System.ArgumentNullException"/> for a failure whose error is null or an empty string:
        /// <c>default(Result&lt;Unit, E&gt;)</c> is one when <c>E</c> is a reference type or a <c>Nullable&lt;&gt;</c>.
        /// For a value-type <c>E</c>, <c>default</c> converts to a failure holding <c>default(E)</c>.
        /// </summary>
        public static Cfe.UnitResult<E> ToCfeUnitResult<E>(this Nope.Result<Unit, E> result)
        {
            return result.IsSuccess
                ? Cfe.UnitResult.Success<E>()
                : Cfe.UnitResult.Failure(result.Error);
        }
    }
}
