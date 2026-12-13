// Generated from UniTaskInputsDriverTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.
#if NOPE_AWAITABLE
using System;
using System.Collections.Generic;
using System.Threading;
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// The drivers for task inputs without callbacks against implementations that are wrong on purpose.
    /// The toy writes its inputs as the digits of a number, so a swapped or missing input is visible.
    /// </summary>
    public sealed class AwaitableInputsDriverTests
    {
        /// <summary>What a known-bad implementation gets wrong. The code of each defect is in <see cref="Digits"/>.</summary>
        public enum Defect
        {
            None,
            IgnoresTheFirstInput,
            IgnoresTheLastInput,
            AwaitsInReverseOrder,
            NeverCompletes,
            SwallowsFault,
            CancelsWithAnotherToken,
            TurnsFaultIntoCancellation,
        }

        private const string Value = "CompletedValue";
        private const string Pending = "PendingValue";

        private static readonly CancellationToken AnotherToken = CancelTokens.Create("another token");

        private static int Number(params int[] digits)
        {
            var number = 0;
            foreach (var digit in digits)
            {
                number = number * 10 + digit;
            }

            return number;
        }

        private static async Awaitable<int> Digits(Defect defect, params Awaitable<int>[] inputs)
        {
            try
            {
                var start = defect == Defect.IgnoresTheFirstInput ? 1 : 0;
                var end = defect == Defect.IgnoresTheLastInput ? inputs.Length - 1 : inputs.Length;
                var number = 0;
                for (var i = start; i < end; i++)
                {
                    var index = defect == Defect.AwaitsInReverseOrder ? start + end - 1 - i : i;
                    number = number * 10 + await inputs[index];
                }

                if (defect == Defect.NeverCompletes) await new ManualAwaitable<int>().Task;
                return number;
            }
            catch (InvalidOperationException) when (defect == Defect.SwallowsFault)
            {
                return -7;
            }
            catch (InvalidOperationException) when (defect == Defect.TurnsFaultIntoCancellation)
            {
                throw new OperationCanceledException();
            }
            catch (OperationCanceledException) when (defect == Defect.CancelsWithAnotherToken)
            {
                throw new OperationCanceledException(AnotherToken);
            }
        }

        /// <summary>The driver for <paramref name="arity"/> inputs; 0 is the driver for an array (of three).</summary>
        private static void Run(int arity, Defect defect)
        {
            const string family = "Toy.Digits";
            switch (arity)
            {
                case 1:
                    AwaitableEquivalence.Inputs<int, int>(family, new[] { 1 }, a => Number(a), a => Digits(defect, a));
                    break;
                case 2:
                    AwaitableEquivalence.Inputs<int, int, int>(family, new[] { (1, 2) }, (a, b) => Number(a, b), (a, b) => Digits(defect, a, b));
                    break;
                case 3:
                    AwaitableEquivalence.Inputs<int, int, int, int>(family, new[] { (1, 2, 3) },
                        (a, b, c) => Number(a, b, c), (a, b, c) => Digits(defect, a, b, c));
                    break;
                case 4:
                    AwaitableEquivalence.Inputs<int, int, int, int, int>(family, new[] { (1, 2, 3, 4) },
                        (a, b, c, d) => Number(a, b, c, d), (a, b, c, d) => Digits(defect, a, b, c, d));
                    break;
                case 5:
                    AwaitableEquivalence.Inputs<int, int, int, int, int, int>(family, new[] { (1, 2, 3, 4, 5) },
                        (a, b, c, d, e) => Number(a, b, c, d, e), (a, b, c, d, e) => Digits(defect, a, b, c, d, e));
                    break;
                default:
                    AwaitableEquivalence.InputArray<int, int>(family, new[] { new[] { 1, 2, 3 } }, Number, tasks => Digits(defect, tasks));
                    break;
            }
        }

        /// <summary>The mode list of a case: input <paramref name="index"/> (from 1) has <paramref name="mode"/>, the others <paramref name="others"/>.</summary>
        private static string Modes(int count, int index, string mode, string others)
        {
            var modes = new string[count];
            for (var i = 0; i < count; i++)
            {
                modes[i] = i + 1 == index ? mode : others;
            }

            return string.Join(", ", modes);
        }

        /// <param name="arity">See <see cref="Run"/>.</param>
        /// <param name="cases">Number of cases: 2 + 10 n mode lists without duplicates, and again in reverse release order where two or more awaited inputs are pending.</param>
        /// <param name="faults">How many of the cases end with a fault.</param>
        private static void ReportsEveryDefect(int arity, int cases, int faults)
        {
            var count = arity == 0 ? 3 : arity;
            var values = arity == 0 ? "[1, 2, 3]" : arity == 1 ? "1" : "(" + string.Join(", ", new[] { "1", "2", "3", "4", "5" }, 0, arity) + ")";
            var number = "12345".Substring(0, count);
            const string header = "Toy.Digits: sync ≡ async (Awaitable)";

            var missing = new Failures();
            var reports = new Dictionary<Defect, AssertionException>();
            Action<Defect, string, string> expect = (defect, modes, message) =>
            {
                missing.Case();
                if (!reports.ContainsKey(defect))
                {
                    try
                    {
                        Run(arity, defect);
                        reports.Add(defect, null);
                    }
                    catch (AssertionException e)
                    {
                        reports.Add(defect, e);
                    }
                }

                var report = reports[defect];
                var line = "inputs: values=" + values + " modes=[" + modes + ": " + message;
                if (report == null)
                {
                    missing.Add(defect.ToString(), "the driver accepted the implementation");
                }
                else if (modes == null)
                {
                    var first = report.Message.Split(new[] { Environment.NewLine }, StringSplitOptions.None)[0];
                    if (first != message) missing.Add(defect.ToString(), "the report starts with: " + first);
                }
                else if (Array.IndexOf((string[])report.Data[Failures.DataKey], line) < 0)
                {
                    missing.Add(defect.ToString(), "no line: " + line);
                }
            };

            for (var k = 1; k <= count; k++)
            {
                var fault = "Faulted(InvalidOperationException: input " + k + " fault)";
                foreach (var modes in new[] { Modes(count, k, "CompletedFault", Value) + "]", Modes(count, k, "PendingFault", Pending) + "]" })
                {
                    expect(Defect.SwallowsFault, modes, "outcome Value(-7), sync overload gives " + fault);
                    expect(Defect.TurnsFaultIntoCancellation, modes, "outcome Canceled(no token), sync overload gives " + fault);
                }

                foreach (var modes in new[] { Modes(count, k, "CompletedCancel", Value) + "]", Modes(count, k, "PendingCancel", Pending) + "]" })
                {
                    expect(Defect.CancelsWithAnotherToken, modes, "outcome Canceled(another token), sync overload gives Canceled(input " + k + " token)");
                }
            }

            var allValues = Modes(count, 0, null, Value) + "]";
            var allPending = Modes(count, 0, null, Pending) + "]";
            var withoutLast = count == 1 ? "0" : number.Substring(0, count - 1);
            expect(Defect.NeverCompletes, allValues, "never completed");
            expect(Defect.IgnoresTheLastInput, allValues, "outcome Value(" + withoutLast + "), sync overload gives Value(" + number + ")");
            expect(Defect.IgnoresTheLastInput, allPending, "completed before its source completed: input " + count + ", Value(" + withoutLast + ")");
            if (ManualAwaitable.CountsAwaits) expect(Defect.IgnoresTheLastInput, allValues, "never awaited input " + count);

            if (count > 1)
            {
                // Only the reverse release order shows that the first input was not needed to complete.
                expect(Defect.IgnoresTheFirstInput, allPending + " released in reverse order",
                    "completed before its source completed: input 1, Value(" + number.Substring(1) + ")");

                // Input 1 has faulted, so the call is over; an implementation that starts at the end still waits.
                var firstFaulted = Modes(count, 1, "CompletedFault", Pending) + "]";
                expect(Defect.AwaitsInReverseOrder, firstFaulted, "did not complete when the inputs it needs had completed");
                if (ManualAwaitable.CountsAwaits) expect(Defect.AwaitsInReverseOrder, firstFaulted, "awaited input 2 after input 1 had ended the call");
            }

            expect(Defect.SwallowsFault, null, header + ": " + faults + " failure(s) in " + cases + " cases");
            missing.AssertNone(header + ", known-bad implementations, " + count + " input(s)");
        }

        [Test]
        public void Inputs_Awaitable_AcceptACorrectImplementation([Values(0, 1, 2, 3, 4, 5)] int arity)
        {
            Run(arity, Defect.None);
        }

        [Test]
        public void Inputs1_Awaitable_ReportsEveryDefect()
        {
            ReportsEveryDefect(1, 6, 2);
        }

        /// <summary>
        /// 20 mode lists, and 3 of them again in reverse release order ([Pending, Pending] with a value,
        /// a fault and a cancellation as the second). 8 of the lists and 1 of the 3 end with a fault.
        /// </summary>
        [Test]
        public void Inputs2_Awaitable_ReportsEveryDefect()
        {
            ReportsEveryDefect(2, 23, 9);
        }

        [Test]
        public void Inputs3_Awaitable_ReportsEveryDefect()
        {
            ReportsEveryDefect(3, 42, 15);
        }

        [Test]
        public void Inputs4_Awaitable_ReportsEveryDefect()
        {
            ReportsEveryDefect(4, 57, 21);
        }

        [Test]
        public void Inputs5_Awaitable_ReportsEveryDefect()
        {
            ReportsEveryDefect(5, 72, 27);
        }

        [Test]
        public void InputArray_Awaitable_ReportsEveryDefect()
        {
            ReportsEveryDefect(0, 42, 15);
        }

        // ---- inputs that are not awaited (contract X3) -----------------------------------------------

        private const string Lazy = "the second input is not awaited when the first is positive";
        private const string Declared = "declared deviation #60 (" + Lazy + ")";

        private static readonly (int, int)[] Pairs = { (3, 4), (-1, 4) };

        private static InputsNotAwaited<(int, int)> SecondNotAwaited()
        {
            return Deviation.InputsNotAwaited<(int, int)>(60, Lazy, pair => pair.Item1 > 0 ? 1 : 2);
        }

        /// <summary>What the synchronous overload means: both inputs exist before the call.</summary>
        private static async Awaitable<int> OrAwaitingBoth(Awaitable<int> first, Awaitable<int> second)
        {
            var a = await first;
            var b = await second;
            return a > 0 ? a : b;
        }

        private static async Awaitable<int> OrAwaitingWhatItNeeds(Awaitable<int> first, Awaitable<int> second)
        {
            var a = await first;
            return a > 0 ? a : await second;
        }

        private static void Or((int, int)[] pairs, Func<Awaitable<int>, Awaitable<int>, Awaitable<int>> tasks, params DriverOption[] options)
        {
            AwaitableEquivalence.Inputs<int, int, int>("Toy.Or", pairs, (a, b) => a > 0 ? a : b, tasks, options);
        }

        private static string[] Report(Action driver)
        {
            var e = Assert.Throws<AssertionException>(() => driver());
            return (string[])e.Data[Failures.DataKey];
        }

        [Test]
        public void Inputs_Awaitable_AnInputThatIsNotAwaited_IsAccepted_WhenDeclared()
        {
            var deviation = SecondNotAwaited();

            Or(Pairs, OrAwaitingWhatItNeeds, deviation);

            Assert.AreEqual(1, deviation.Applied, "the deviation applies to one of the two pairs");
        }

        [Test]
        public void Inputs_Awaitable_AnInputThatIsNotAwaited_IsReported_WhenNotDeclared()
        {
            var report = Report(() => Or(Pairs, OrAwaitingWhatItNeeds));

            CollectionAssert.Contains(report,
                "inputs: values=(3, 4) modes=[PendingValue, PendingValue]: completed before its source completed: input 2, Value(3)");
            if (ManualAwaitable.CountsAwaits)
            {
                CollectionAssert.Contains(report, "inputs: values=(3, 4) modes=[CompletedValue, CompletedValue]: never awaited input 2");
            }
        }

        [Test]
        public void Inputs_Awaitable_ADeclaredDeviationThatDoesNotOccur_IsReported()
        {
            var report = Report(() => Or(Pairs, OrAwaitingBoth, SecondNotAwaited()));

            CollectionAssert.Contains(report,
                "inputs: values=(3, 4) modes=[CompletedValue, PendingValue]: did not complete when the inputs it needs had completed: " + Declared + " does not occur");
            if (ManualAwaitable.CountsAwaits)
            {
                CollectionAssert.Contains(report,
                    "inputs: values=(3, 4) modes=[CompletedValue, CompletedValue]: awaited input 2: " + Declared + " does not occur");
            }

            foreach (var line in report)
            {
                StringAssert.StartsWith("inputs: values=(3, 4) ", line, "the pair (-1, 4) needs both inputs");
            }
        }

        [Test]
        public void Inputs_Awaitable_ADeclaredDeviationThatAppliesToNoValue_IsReported()
        {
            var report = Report(() => Or(new[] { (-1, 4) }, OrAwaitingWhatItNeeds, SecondNotAwaited()));

            CollectionAssert.AreEqual(new[] { "deviations: " + Declared + " did not apply to any case" }, report);
        }

        /// <summary>An input that is not awaited may be in any state: its fault must not come out.</summary>
        [Test]
        public void Inputs_Awaitable_AnInputThatIsNotAwaited_MustNotDecideTheOutcome()
        {
            Func<Awaitable<int>, Awaitable<int>, Awaitable<int>> awaitsTheSecondFirst = async (first, second) =>
            {
                var b = await second;
                var a = await first;
                return a > 0 ? a : b;
            };

            var report = Report(() => Or(Pairs, awaitsTheSecondFirst, SecondNotAwaited()));

            CollectionAssert.Contains(report,
                "inputs: values=(3, 4) modes=[CompletedValue, CompletedFault]: outcome Faulted(InvalidOperationException: input 2 fault), sync overload gives Value(3)");

            // (-1, 4) needs both inputs; the first has ended the call, and the implementation still waits
            // for the second. That is a defect of its own, not the declared deviation.
            CollectionAssert.Contains(report,
                "inputs: values=(-1, 4) modes=[CompletedFault, PendingValue]: did not complete when the inputs it needs had completed");
        }

        /// <summary>A deviation of an Inputs driver sees each case as the shape "inputs": a task receiver, no callbacks.</summary>
        [Test]
        public void OutcomeDeviation_Awaitable_SeesTheInputCases()
        {
            var seen = new List<EquivalenceCase>();
            var collector = Deviation.Outcome<int>(99, "collects the cases", info =>
            {
                seen.Add(info);
                return false;
            }, contract => contract);

            Report(() => Or(new[] { (3, 4) }, OrAwaitingBoth, collector));

            Assert.That(seen, Is.Not.Empty);
            foreach (var info in seen)
            {
                Assert.AreEqual("inputs", info.Shape);
                Assert.IsTrue(info.ReceiverIsTask);
                Assert.AreEqual(AsyncMode.CompletedValue, info.ReceiverMode);
                Assert.AreEqual(0, info.Callbacks.Count);
            }
        }

        /// <summary>Each case of an Inputs driver faults with a fresh exception instance (#157).</summary>
        [Test]
        public void Inputs_Awaitable_EachCaseUsesFreshExceptionInstances()
        {
            var observed = new List<Exception>();

            async Awaitable<int> Observe(Awaitable<int> first, Awaitable<int> second)
            {
                try
                {
                    return Number(await first, await second);
                }
                catch (Exception e)
                {
                    observed.Add(e);
                    throw;
                }
            }

            AwaitableEquivalence.Inputs<int, int, int>("Toy.ObserveInputs", new[] { (1, 2) }, (a, b) => Number(a, b), Observe);

            Assert.That(observed.Count, Is.GreaterThan(1), "faulted and canceled cases must have run");
            var distinct = new HashSet<Exception>();
            foreach (var e in observed)
            {
                Assert.That(distinct.Add(e), Is.True, "two cases reused the same exception instance: " + Describe.Exception(e));
            }
        }
    }
}
#endif
