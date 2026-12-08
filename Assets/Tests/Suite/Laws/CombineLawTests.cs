using System;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// Combine and CombineValues (behavior-contract.md, section 5) over generated lists of 0 to 8 results: the params
    /// overloads for every length, the fixed arities for the lengths 2 to 5.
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
                var fold = Done;
                for (var i = 0; i < results.Length; i++)
                {
                    var unit = results[i].Map(_ => Unit.Value);
                    units[i] = unit;
                    fold = fold.Bind(_ => unit);
                }

                Expect.Equal(Result.Combine(units), fold, "params");
                switch (results.Length)
                {
                    case 2:
                        Expect.Equal(Result.Combine(results[0], results[1]), fold, "two arguments");
                        break;
                    case 3:
                        Expect.Equal(Result.Combine(results[0], results[1], results[2]), fold, "three arguments");
                        break;
                    case 4:
                        Expect.Equal(Result.Combine(results[0], results[1], results[2], results[3]), fold, "four arguments");
                        break;
                    case 5:
                        Expect.Equal(Result.Combine(results[0], results[1], results[2], results[3], results[4]), fold, "five arguments");
                        break;
                }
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
                var firstFailure = Array.FindIndex(results, r => r.IsFailure);
                var values = Array.ConvertAll(results, r => r.IsSuccess ? r.Value : 0);

                ExpectCombined(Result.CombineValues(results), results, firstFailure, values, "params");
                switch (results.Length)
                {
                    case 2:
                        ExpectCombined(Result.CombineValues(results[0], results[1]), results, firstFailure, (values[0], values[1]), "two arguments");
                        break;
                    case 3:
                        ExpectCombined(
                            Result.CombineValues(results[0], results[1], results[2]), results, firstFailure,
                            (values[0], values[1], values[2]), "three arguments");
                        break;
                    case 4:
                        ExpectCombined(
                            Result.CombineValues(results[0], results[1], results[2], results[3]), results, firstFailure,
                            (values[0], values[1], values[2], values[3]), "four arguments");
                        break;
                    case 5:
                        ExpectCombined(
                            Result.CombineValues(results[0], results[1], results[2], results[3], results[4]), results, firstFailure,
                            (values[0], values[1], values[2], values[3], values[4]), "five arguments");
                        break;
                }
            }).AssertInputs(0x00831F8DADF3DF5AUL);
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
