// Issue #91 proposed `Ensure(predicate, errorFactory)` next to the existing `Ensure(predicate, error)`.
// This probe compiles the same calls three times (see run.sh) and reports what each one does:
//   none             : NOPE 1.4.1 as it is
//   nope-namespace   : plus the overload in NOPE's own namespace, where the package would declare it
//   caller-namespace : plus the overload in the namespace of the calling code (a shim in a user's project)
using System;
using NOPE.Runtime.Core.Result;

namespace NOPE.Runtime.Core.Result
{
    public static class ProposedOperators
    {
#if FACTORY_IN_NOPE_NAMESPACE
        public static Result<T, E> Ensure<T, E>(this Result<T, E> result, Func<T, bool> predicate, Func<T, E> errorFactory)
        {
            if (result.IsSuccess && !predicate(result.Value))
                return Result<T, E>.Failure(errorFactory(result.Value));
            return result;
        }
#endif

        // The same operator under its own name: no existing call can bind to it.
        public static Result<T, E> EnsureOrElse<T, E>(this Result<T, E> result, Func<T, bool> predicate, Func<T, E> errorFactory)
        {
            if (result.IsSuccess && !predicate(result.Value))
                return Result<T, E>.Failure(errorFactory(result.Value));
            return result;
        }
    }
}

namespace OverloadProbe
{
#if FACTORY_IN_CALLER_NAMESPACE
    public static class NearbyOperators
    {
        public static Result<T, E> Ensure<T, E>(this Result<T, E> result, Func<T, bool> predicate, Func<T, E> errorFactory)
        {
            if (result.IsSuccess && !predicate(result.Value))
                return Result<T, E>.Failure(errorFactory(result.Value));
            return result;
        }
    }
#endif

    public enum Code { None = 0, Negative = 1 }

    public struct Problem
    {
        public int Id;
    }

    public static class Program
    {
        // The value is -1 in every call, so the predicate fails. One call per line: run.sh maps compiler errors to lines.
        public static void Main()
        {
            Row("A", () => Describe(Result<int, string>.Success(-1).Ensure(x => x > 0, null)));
            Row("B", () => Describe(Result<int, string>.Success(-1).Ensure(x => x > 0, default)));
            Row("C", () => Describe(Result<int, Code>.Success(-1).Ensure(x => x > 0, default)));
            Row("D", () => Describe(Result<int, Problem>.Success(-1).Ensure(x => x > 0, default)));
            Row("E", () => Describe(Result<int, string>.Success(-1).Ensure(x => x > 0, "negative")));
            Row("F", () => Describe(Result<int, string>.Success(-1).EnsureOrElse(x => x > 0, x => x + " is negative")));
        }

        private static void Row(string id, Func<string> run)
        {
            string outcome;
            try { outcome = run(); }
            catch (Exception ex) { outcome = "**throws `" + ex.GetType().Name + "`**"; }
            Console.WriteLine(id + "=" + outcome);
        }

        private static string Describe<E>(Result<int, E> result)
        {
            if (result.IsSuccess) return "success";
            object error = result.Error;
            return "failure, error `" + (error == null ? "null" : error is Problem p ? "Problem { Id = " + p.Id + " }" : error.ToString()) + "`";
        }
    }
}
