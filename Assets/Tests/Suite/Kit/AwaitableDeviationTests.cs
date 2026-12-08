// Generated from UniTaskDeviationTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.
#if NOPE_AWAITABLE
using System;
using System.Collections.Generic;
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// Declared deviations and the other driver options. A deviation is expected exactly where it is
    /// declared: the driver accepts it when it occurs, and fails when it does not occur, when
    /// something else happens, when it applies to no case, and when it occurs without a declaration.
    /// </summary>
    public sealed class AwaitableDeviationTests
    {
        private const string Header = "Toy.Apply: sync ≡ async (Awaitable)";
        private const string CallbackFault = "InvalidOperationException: callback fault";

        private static readonly int[] Receivers = { 3, -2 };

        private static Awaitable<int> Done(int value) => ManualAwaitable<int>.Completed(value);

        // The toy: x.Apply(f) gives f(x) for a positive x and x otherwise.

        private static async Awaitable<int> Apply(int x, Func<int, Awaitable<int>> f) => x > 0 ? await f(x) : x;

        private static async Awaitable<int> Apply(Awaitable<int> x, Func<int, int> f)
        {
            var value = await x;
            return value > 0 ? f(value) : value;
        }

        private static async Awaitable<int> Apply(Awaitable<int> x, Func<int, Awaitable<int>> f)
        {
            var value = await x;
            return value > 0 ? await f(value) : value;
        }

        private static void Unary(
            int[] receivers,
            Func<int, Func<int, Awaitable<int>>, Awaitable<int>> valueAsync,
            Func<Awaitable<int>, Func<int, int>, Awaitable<int>> taskSync,
            Func<Awaitable<int>, Func<int, Awaitable<int>>, Awaitable<int>> taskAsync,
            params DriverOption[] options)
        {
            AwaitableEquivalence.Unary<int, int, int, int>("Toy.Apply", receivers, v => v * 10,
                (x, f) => x > 0 ? f(x) : x, valueAsync, taskSync, taskAsync, options);
        }

        private static string[] Report(Action driver, string header = null)
        {
            var e = Assert.Throws<AssertionException>(() => driver());
            if (header != null) Assert.AreEqual(header, e.Message.Split(new[] { Environment.NewLine }, StringSplitOptions.None)[0]);
            return (string[])e.Data[Failures.DataKey];
        }

        // ---- Deviation.SynchronousThrow (contract X1) -------------------------------------------------

        private const string Throws = "a callback that throws before it returns its task throws out of the call";
        private const string DeclaredThrow = "declared deviation #58 (" + Throws + ")";

        /// <summary>Not an async method, so a callback that throws before it returns its task throws out of the call.</summary>
        private static Awaitable<int> ApplyWithoutStateMachine(int x, Func<int, Awaitable<int>> f) => x > 0 ? f(x) : Done(x);

        [Test]
        public void SynchronousThrow_Awaitable_IsAccepted_WhenDeclared()
        {
            var deviation = Deviation.SynchronousThrow(58, Throws);

            Unary(Receivers, ApplyWithoutStateMachine, Apply, Apply, deviation);

            Assert.AreEqual(2, deviation.Applied, "SyncThrow and SyncCancel of the value receiver that runs the callback");
            Assert.AreEqual(58, deviation.Issue);
            Assert.AreEqual(Throws, deviation.Description);
            Assert.AreEqual("#58 (" + Throws + ")", deviation.ToString());
        }

        [Test]
        public void SynchronousThrow_Awaitable_IsReported_WhenNotDeclared()
        {
            var report = Report(() => Unary(Receivers, ApplyWithoutStateMachine, Apply, Apply), Header + ": 2 failure(s) in 148 cases");

            Assert.AreEqual(
                "value receiver, async callback: receiver=3 callback=SyncThrow: outcome Threw(" + CallbackFault + "), sync overload gives Faulted(" + CallbackFault + ")",
                report[0]);
            StringAssert.StartsWith("value receiver, async callback: receiver=3 callback=SyncCancel: outcome Threw(OperationCanceledException: ", report[1]);
            StringAssert.EndsWith("), sync overload gives Canceled(callback token)", report[1]);
        }

        [Test]
        public void SynchronousThrow_Awaitable_IsReported_WhenDeclaredButItDoesNotOccur()
        {
            var report = Report(() => Unary(Receivers, Apply, Apply, Apply, Deviation.SynchronousThrow(58, Throws)), Header + ": 2 failure(s) in 148 cases");

            CollectionAssert.AreEqual(
                new[]
                {
                    "value receiver, async callback: receiver=3 callback=SyncThrow: " + DeclaredThrow
                    + " does not occur: outcome Faulted(" + CallbackFault + ") is what the sync overload gives",
                    "value receiver, async callback: receiver=3 callback=SyncCancel: " + DeclaredThrow
                    + " does not occur: outcome Canceled(callback token) is what the sync overload gives",
                },
                report);
        }

        [Test]
        public void SynchronousThrow_Awaitable_IsReported_WhenSomethingElseHappens()
        {
            Func<int, Func<int, Awaitable<int>>, Awaitable<int>> swallows = (x, f) =>
            {
                try
                {
                    return ApplyWithoutStateMachine(x, f);
                }
                catch (InvalidOperationException)
                {
                    return Done(-7);
                }
            };

            var report = Report(() => Unary(Receivers, swallows, Apply, Apply, Deviation.SynchronousThrow(58, Throws)), Header + ": 1 failure(s) in 148 cases");

            Assert.AreEqual(
                "value receiver, async callback: receiver=3 callback=SyncThrow: outcome Value(-7), " + DeclaredThrow + " gives Threw(" + CallbackFault + ")",
                report[0]);
        }

        [Test]
        public void SynchronousThrow_Awaitable_IsReported_WhenItAppliesToNoCase()
        {
            // The callback never runs on this receiver.
            var report = Report(() => Unary(new[] { -2 }, ApplyWithoutStateMachine, Apply, Apply, Deviation.SynchronousThrow(58, Throws)),
                Header + ": 1 failure(s) in 74 cases");

            CollectionAssert.AreEqual(new[] { "deviations: " + DeclaredThrow + " did not apply to any case" }, report);
        }

        /// <summary>The deviation is about a value receiver. A task receiver that throws out of the call is a failure.</summary>
        [Test]
        public void SynchronousThrow_Awaitable_DoesNotCoverATaskReceiver()
        {
            Func<Awaitable<int>, Func<int, Awaitable<int>>, Awaitable<int>> fastPath = (x, f) =>
            {
                var awaiter = x.GetAwaiter();
                return awaiter.IsCompleted ? ApplyWithoutStateMachine(awaiter.GetResult(), f) : Apply(x, f);
            };

            var report = Report(() => Unary(Receivers, ApplyWithoutStateMachine, Apply, fastPath, Deviation.SynchronousThrow(58, Throws)));

            CollectionAssert.Contains(report,
                "task receiver, async callback: receiver=3/CompletedValue callback=SyncThrow: outcome Threw(" + CallbackFault
                + "), sync overload gives Faulted(" + CallbackFault + ")");
        }

        // ---- Deviation.Outcome ------------------------------------------------------------------------

        private const string Zero = "a receiver without a value in a task gives 0";
        private const string DeclaredZero = "declared deviation #99 (" + Zero + ")";

        private static Deviation ZeroFromTasks()
        {
            return Deviation.Outcome<int>(99, Zero,
                info => info.ReceiverIsTask,
                contract => contract.Kind == OutcomeKind.Value && contract.Value < 0 ? Outcome<int>.OfValue(0) : contract);
        }

        /// <summary>The task overloads of a toy that gives <paramref name="none"/> for a receiver without a value.</summary>
        private static void UnaryGiving(int none, int[] receivers, params DriverOption[] options)
        {
            Func<Awaitable<int>, Func<int, int>, Awaitable<int>> taskSync = async (x, f) =>
            {
                var value = await x;
                return value > 0 ? f(value) : none;
            };
            Func<Awaitable<int>, Func<int, Awaitable<int>>, Awaitable<int>> taskAsync = async (x, f) =>
            {
                var value = await x;
                return value > 0 ? await f(value) : none;
            };

            Unary(receivers, Apply, taskSync, taskAsync, options);
        }

        [Test]
        public void OutcomeDeviation_Awaitable_IsAccepted_WhenDeclared()
        {
            var deviation = ZeroFromTasks();

            UnaryGiving(0, Receivers, deviation);

            Assert.AreEqual(22, deviation.Applied, "the receiver -2 as a value in a task (2 states), with 3 + 8 callback scripts");
        }

        [Test]
        public void OutcomeDeviation_Awaitable_IsReported_WhenNotDeclared()
        {
            var report = Report(() => UnaryGiving(0, Receivers), Header + ": 22 failure(s) in 148 cases");

            Assert.AreEqual(
                "task receiver, sync callback: receiver=-2/CompletedValue callback=CompletedValue: outcome Value(0), sync overload gives Value(-2)",
                report[0]);
        }

        [Test]
        public void OutcomeDeviation_Awaitable_IsReported_WhenDeclaredButItDoesNotOccur()
        {
            var report = Report(() => Unary(Receivers, Apply, Apply, Apply, ZeroFromTasks()), Header + ": 22 failure(s) in 148 cases");

            Assert.AreEqual(
                "task receiver, sync callback: receiver=-2/CompletedValue callback=CompletedValue: " + DeclaredZero
                + " does not occur: outcome Value(-2) is what the sync overload gives",
                report[0]);
        }

        [Test]
        public void OutcomeDeviation_Awaitable_IsReported_WhenSomethingElseHappens()
        {
            var report = Report(() => UnaryGiving(-5, Receivers, ZeroFromTasks()), Header + ": 22 failure(s) in 148 cases");

            Assert.AreEqual(
                "task receiver, sync callback: receiver=-2/CompletedValue callback=CompletedValue: outcome Value(-5), " + DeclaredZero + " gives Value(0)",
                report[0]);
        }

        [Test]
        public void OutcomeDeviation_Awaitable_IsReported_WhenItAppliesToNoCase()
        {
            var report = Report(() => UnaryGiving(0, new[] { 3 }, ZeroFromTasks()));

            CollectionAssert.AreEqual(new[] { "deviations: " + DeclaredZero + " did not apply to any case" }, report);
        }

        [Test]
        public void OutcomeDeviation_Awaitable_OfAnotherResultType_AppliesToNoCase()
        {
            var deviation = Deviation.Outcome<string>(99, Zero, info => true, contract => Outcome<string>.OfValue("0"));

            var report = Report(() => Unary(Receivers, Apply, Apply, Apply, deviation));

            CollectionAssert.AreEqual(new[] { "deviations: " + DeclaredZero + " did not apply to any case" }, report);
        }

        [Test]
        public void Deviations_Awaitable_CanBeDeclaredTogether()
        {
            var thrown = Deviation.SynchronousThrow(58, Throws);
            var zero = ZeroFromTasks();
            Func<Awaitable<int>, Func<int, int>, Awaitable<int>> taskSync = async (x, f) =>
            {
                var value = await x;
                return value > 0 ? f(value) : 0;
            };
            Func<Awaitable<int>, Func<int, Awaitable<int>>, Awaitable<int>> taskAsync = async (x, f) =>
            {
                var value = await x;
                return value > 0 ? await f(value) : 0;
            };

            Unary(Receivers, ApplyWithoutStateMachine, taskSync, taskAsync, zero, thrown);

            Assert.AreEqual(2, thrown.Applied);
            Assert.AreEqual(22, zero.Applied);
        }

        /// <summary>A deviation decides from the case as the synchronous overload ran it.</summary>
        [Test]
        public void OutcomeDeviation_Awaitable_SeesEveryCase()
        {
            var seen = new List<EquivalenceCase>();
            var collector = Deviation.Outcome<int>(99, "collects the cases", info =>
            {
                seen.Add(info);
                return false;
            }, contract => contract);

            Report(() => Unary(Receivers, Apply, Apply, Apply, collector));

            Assert.AreEqual(148, seen.Count);

            // The order of the cases: per receiver the value receiver first, then the task receiver in each state.
            var first = seen[0];
            Assert.AreEqual("value receiver, async callback", first.Shape);
            Assert.IsFalse(first.ReceiverIsTask);
            Assert.AreEqual(AsyncMode.CompletedValue, first.ReceiverMode);
            Assert.AreEqual(1, first.Callbacks.Count);
            Assert.AreEqual("callback", first.Callbacks[0].Name);
            Assert.IsTrue(first.Callbacks[0].IsAsync);
            Assert.AreEqual(AsyncMode.CompletedValue, first.Callbacks[0].Mode);
            Assert.AreEqual(1, first.Callbacks[0].Invocations, "the synchronous overload ran the callback on the receiver 3");

            var syncCallback = seen[8];
            Assert.AreEqual("task receiver, sync callback", syncCallback.Shape);
            Assert.IsTrue(syncCallback.ReceiverIsTask);
            Assert.IsFalse(syncCallback.Callbacks[0].IsAsync);

            // After the value receiver (8 cases) and the task receiver with a value (2 * 11 cases):
            // the receiver is a faulted task, so no overload runs the callback.
            var faulted = seen[8 + 22 + 3 + 3];
            Assert.AreEqual("task receiver, async callback", faulted.Shape);
            Assert.AreEqual(AsyncMode.CompletedFault, faulted.ReceiverMode);
            Assert.AreEqual(AsyncMode.PendingFault, faulted.Callbacks[0].Mode);
            Assert.AreEqual(0, faulted.Callbacks[0].Invocations);

            Assert.AreEqual(0, seen[74].Callbacks[0].Invocations, "the receiver -2 has no value");
        }

        // ---- other options ----------------------------------------------------------------------------

        private sealed class Box
        {
            public Box(int value)
            {
                Value = value;
            }

            public readonly int Value;

            public override string ToString() => "Box(" + Value + ")";
        }

        /// <summary>A toy whose result has no equality of its own; <paramref name="offset"/> makes the task overloads wrong.</summary>
        private static void Boxed(int offset, params DriverOption[] options)
        {
            AwaitableEquivalence.Unary<int, int, int, Box>("Toy.Box", new[] { 3 }, v => v * 10,
                (x, f) => new Box(f(x)),
                async (x, f) => new Box(await f(x)),
                async (x, f) => new Box(f(await x) + offset),
                async (x, f) => new Box(await f(await x) + offset),
                options);
        }

        [Test]
        public void CompareBy_Awaitable_ComparesResultsByAKey()
        {
            Boxed(0, Compare.By<Box, int>(box => box.Value));
        }

        [Test]
        public void CompareBy_Awaitable_StillReportsADifferentKey()
        {
            var report = Report(() => Boxed(1, Compare.By<Box, int>(box => box.Value)));

            Assert.AreEqual(
                "task receiver, sync callback: receiver=3/CompletedValue callback=CompletedValue: outcome Value(Box(31)), sync overload gives Value(Box(30))",
                report[0]);
        }

        [Test]
        public void WithoutCompareBy_Awaitable_ResultsWithoutEqualityDiffer()
        {
            var report = Report(() => Boxed(0));

            Assert.AreEqual(
                "value receiver, async callback: receiver=3 callback=CompletedValue: outcome Value(Box(30)), sync overload gives Value(Box(30))",
                report[0]);
        }

        [Test]
        public void AnOptionTheDriverCannotUse_Awaitable_IsAnError()
        {
            var e = Assert.Throws<ArgumentException>(() => Unary(Receivers, Apply, Apply, Apply, Compare.By<string, int>(text => text.Length)));

            StringAssert.StartsWith("Toy.Apply: this driver cannot use the option ", e.Message);
        }
    }
}
#endif
