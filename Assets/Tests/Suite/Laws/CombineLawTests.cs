using System;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// Combine and CombineValues (behavior-contract.md, section 5) over generated lists of 0 to 8 results: the params
    /// overloads on the whole list, and every fixed arity from 2 to 5 on the first 2 to 5 results of every list that is
    /// that long. Checking only the lists of exactly that length left five arguments with 14 cases, none of whose first
    /// failure was the fourth argument (review of PR #143); on the prefixes, every arity sees a first failure at every
    /// position and lists where every result succeeds.
    /// </summary>
    public sealed class CombineLawTests
    {
        private static readonly Result<Unit, string> Done = Result<Unit, string>.Success(Unit.Value);

        /// <summary>Combine(r1 … rn) == Success(Unit).Bind(_ => r1).Bind(_ => r2) … with every value replaced by Unit.</summary>
        [Test]
        public void Combine_IsTheLeftFoldWithBind()
        {
            Property.Check(LawInputs.ResultArrays, results =>
            {
                var units = new Result<Unit, string>[results.Length];
                var folds = new Result<Unit, string>[results.Length + 1]; // folds[k]: the fold of the first k results
                folds[0] = Done;
                for (var i = 0; i < results.Length; i++)
                {
                    var unit = results[i].Map(_ => Unit.Value);
                    units[i] = unit;
                    folds[i + 1] = folds[i].Bind(_ => unit);
                }

                var r = results;
                Expect.Equal(Result.Combine(units), folds[r.Length], "params");
                if (r.Length >= 2) Expect.Equal(Result.Combine(r[0], r[1]), folds[2], "two arguments");
                if (r.Length >= 3) Expect.Equal(Result.Combine(r[0], r[1], r[2]), folds[3], "three arguments");
                if (r.Length >= 4) Expect.Equal(Result.Combine(r[0], r[1], r[2], r[3]), folds[4], "four arguments");
                if (r.Length >= 5) Expect.Equal(Result.Combine(r[0], r[1], r[2], r[3], r[4]), folds[5], "five arguments");
            }).AssertInputs(0x00831F8DADF3DF5AUL);
        }

        /// <summary>
        /// CombineValues is a success exactly when every result is one, and then holds the values in argument order;
        /// otherwise it is the first failure in argument order, as the fold of Combine.
        /// </summary>
        [Test]
        public void CombineValues_IsTheValuesInOrder_ExactlyWhenAllSucceed()
        {
            Property.Check(LawInputs.ResultArrays, results =>
            {
                var r = results;
                var v = Array.ConvertAll(r, result => result.IsSuccess ? result.Value : 0);

                ExpectCombined(Result.CombineValues(r), r, FirstFailure(r, r.Length), v, "params");
                if (r.Length >= 2) ExpectCombined(Result.CombineValues(r[0], r[1]), r, FirstFailure(r, 2), (v[0], v[1]), "two arguments");
                if (r.Length >= 3) ExpectCombined(Result.CombineValues(r[0], r[1], r[2]), r, FirstFailure(r, 3), (v[0], v[1], v[2]), "three arguments");
                if (r.Length >= 4)
                {
                    ExpectCombined(
                        Result.CombineValues(r[0], r[1], r[2], r[3]), r, FirstFailure(r, 4), (v[0], v[1], v[2], v[3]), "four arguments");
                }

                if (r.Length >= 5)
                {
                    ExpectCombined(
                        Result.CombineValues(r[0], r[1], r[2], r[3], r[4]), r, FirstFailure(r, 5), (v[0], v[1], v[2], v[3], v[4]), "five arguments");
                }
            }).AssertInputs(0x00831F8DADF3DF5AUL);
        }

        /// <summary>The index of the first failure among the first <paramref name="count"/> results, or -1.</summary>
        private static int FirstFailure(Result<int, string>[] results, int count)
        {
            return Array.FindIndex(results, 0, count, result => result.IsFailure);
        }

        private static void ExpectCombined<TValues>(
            Result<TValues, string> combined, Result<int, string>[] results, int firstFailure, TValues values, string what)
        {
            if (firstFailure < 0)
            {
                Assert.That(combined.IsSuccess, Is.True, what + ": every result succeeds, so the combination is a success");
                Expect.Equal(combined.Value, values, what + ": the values in argument order");
            }
            else
            {
                Assert.That(combined.IsFailure, Is.True, what + ": result #" + firstFailure + " fails, so the combination is a failure");
                Expect.Equal(combined.Error, results[firstFailure].Error, what + ": the error of the first failure");
            }
        }
    }
}
