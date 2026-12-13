#if NOPE_UNITASK
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// The drivers with callbacks against implementations that are wrong on purpose. A driver that
    /// stops checking something would weaken every test that uses it without failing any, so every
    /// check has a known-bad implementation here, for every driver and every overload shape, and the
    /// exact report line is asserted.
    /// The subject is a toy on ints: a positive receiver "has a value".
    /// </summary>
    public sealed class UniTaskDriverTests
    {
        /// <summary>What a known-bad implementation gets wrong. The code of each defect is in <see cref="Toy{TSrc}"/>.</summary>
        public enum Defect
        {
            None,
            IgnoresSource,
            CallbackBeforeSource,
            CallbackNotAwaited,
            NeverCompletes,
            SwallowsFault,
            WrapsFault,
            CancelsWithAnotherToken,
            TurnsFaultIntoCancellation,
            CallbackTwice,
        }

        private static readonly CancellationToken AnotherToken = CancelTokens.Create("another token");

        /// <summary>
        /// Every asynchronous overload of every toy family ends here: await the source when it is a
        /// task, run the callbacks (<c>call</c>), return their result. <c>fire</c> runs the first
        /// callback and drops its task.
        /// </summary>
        private sealed class Toy<TSrc>
        {
            private readonly Defect _defect;
            private readonly TSrc _sample;

            public Toy(Defect defect, TSrc sample)
            {
                _defect = defect;
                _sample = sample;
            }

            public UniTask<int> OnValue(TSrc source, Func<TSrc, UniTask<int>> call, Action<TSrc> fire)
            {
                return Run(false, source, default, call, fire);
            }

            public UniTask<int> OnTask(UniTask<TSrc> source, Func<TSrc, UniTask<int>> call, Action<TSrc> fire)
            {
                return Run(true, default, source, call, fire);
            }

            private async UniTask<int> Run(bool isTask, TSrc value, UniTask<TSrc> task, Func<TSrc, UniTask<int>> call, Action<TSrc> fire)
            {
                if (isTask)
                {
                    if (_defect == Defect.IgnoresSource) return -7;
                    if (_defect == Defect.CallbackBeforeSource) fire(_sample);
                    value = await task;
                }

                try
                {
                    if (_defect == Defect.CallbackNotAwaited)
                    {
                        fire(value);
                        return -7;
                    }

                    if (_defect == Defect.CallbackTwice) await call(value);
                    var result = await call(value);
                    if (_defect == Defect.NeverCompletes) await new ManualUniTask<int>().Task;
                    return result;
                }
                catch (InvalidOperationException) when (_defect == Defect.SwallowsFault)
                {
                    return -7;
                }
                catch (InvalidOperationException e) when (_defect == Defect.WrapsFault)
                {
                    throw new InvalidOperationException("wrapped", e);
                }
                catch (InvalidOperationException) when (_defect == Defect.TurnsFaultIntoCancellation)
                {
                    throw new OperationCanceledException();
                }
                catch (OperationCanceledException) when (_defect == Defect.CancelsWithAnotherToken)
                {
                    throw new OperationCanceledException(AnotherToken);
                }
            }
        }

        private static UniTask<int> Done(int value) => ManualUniTask<int>.Completed(value);

        private static Func<UniTask<int>> Lift(Func<int> f) => () => Done(f());

        private static Func<int, UniTask<int>> Lift(Func<int, int> f) => v => Done(f(v));

        private static Func<int, int, UniTask<int>> Lift(Func<int, int, int> f) => (v, m) => Done(f(v, m));

        private static Func<int, UniTask> Lift(Action<int> f)
        {
            return v =>
            {
                f(v);
                return ManualUniTask.Completed();
            };
        }

        private static Func<UniTask> Lift(Action f)
        {
            return () =>
            {
                f();
                return ManualUniTask.Completed();
            };
        }

        private static async UniTask<int> Then(UniTask task, int result)
        {
            await task;
            return result;
        }

        // ---- the toy families ------------------------------------------------------------------------

        private static readonly int[] Receivers = { 3, -2 };

        /// <summary>Unary: <c>x.Apply(f)</c> gives <c>f(x)</c> for a positive x and x otherwise.</summary>
        private static void Unary(Defect defect, int[] receivers)
        {
            var toy = new Toy<int>(defect, 1);
            Func<int, Func<int, UniTask<int>>, UniTask<int>> onValue = (x, f) =>
                toy.OnValue(x, v => v > 0 ? f(v) : Done(v), v => _ = v > 0 ? f(v) : Done(v));
            Func<UniTask<int>, Func<int, UniTask<int>>, UniTask<int>> onTask = (x, f) =>
                toy.OnTask(x, v => v > 0 ? f(v) : Done(v), v => _ = v > 0 ? f(v) : Done(v));

            UniTaskEquivalence.Unary<int, int, int, int>("Toy.Apply", receivers, v => v * 10,
                (x, f) => x > 0 ? f(x) : x,
                onValue,
                (x, f) => onTask(x, Lift(f)),
                onTask);
        }

        /// <summary>UnaryAction: <c>x.Tap(f)</c> runs <c>f(x)</c> for a positive x and gives x.</summary>
        private static void UnaryAction(Defect defect, int[] receivers)
        {
            var toy = new Toy<int>(defect, 1);
            Func<int, Func<int, UniTask>, UniTask<int>> onValue = (x, f) =>
                toy.OnValue(x, v => v > 0 ? Then(f(v), v) : Done(v), v => _ = v > 0 ? f(v) : ManualUniTask.Completed());
            Func<UniTask<int>, Func<int, UniTask>, UniTask<int>> onTask = (x, f) =>
                toy.OnTask(x, v => v > 0 ? Then(f(v), v) : Done(v), v => _ = v > 0 ? f(v) : ManualUniTask.Completed());

            UniTaskEquivalence.UnaryAction<int, int, int>("Toy.Tap", receivers,
                (x, f) =>
                {
                    if (x > 0) f(x);
                    return x;
                },
                onValue,
                (x, f) => onTask(x, Lift(f)),
                onTask);
        }

        /// <summary>Nullary: <c>x.OrElse(f)</c> gives x for a positive x and <c>f()</c> otherwise.</summary>
        private static void Nullary(Defect defect, int[] receivers)
        {
            var toy = new Toy<int>(defect, -1);
            Func<int, Func<UniTask<int>>, UniTask<int>> onValue = (x, f) =>
                toy.OnValue(x, v => v > 0 ? Done(v) : f(), v => _ = v > 0 ? Done(v) : f());
            Func<UniTask<int>, Func<UniTask<int>>, UniTask<int>> onTask = (x, f) =>
                toy.OnTask(x, v => v > 0 ? Done(v) : f(), v => _ = v > 0 ? Done(v) : f());

            UniTaskEquivalence.Nullary<int, int, int>("Toy.OrElse", receivers, () => 5,
                (x, f) => x > 0 ? x : f(),
                onValue,
                (x, f) => onTask(x, Lift(f)),
                onTask);
        }

        /// <summary>NullaryAction: <c>x.Tap(f)</c> runs <c>f()</c> for a positive x and gives x.</summary>
        private static void NullaryAction(Defect defect, int[] receivers)
        {
            var toy = new Toy<int>(defect, 1);
            Func<int, Func<UniTask>, UniTask<int>> onValue = (x, f) =>
                toy.OnValue(x, v => v > 0 ? Then(f(), v) : Done(v), v => _ = v > 0 ? f() : ManualUniTask.Completed());
            Func<UniTask<int>, Func<UniTask>, UniTask<int>> onTask = (x, f) =>
                toy.OnTask(x, v => v > 0 ? Then(f(), v) : Done(v), v => _ = v > 0 ? f() : ManualUniTask.Completed());

            UniTaskEquivalence.NullaryAction<int, int>("Toy.Tap", receivers,
                (x, f) =>
                {
                    if (x > 0) f();
                    return x;
                },
                onValue,
                (x, f) => onTask(x, Lift(f)),
                onTask);
        }

        private static async UniTask<int> SumAsync(int[] items, Func<int, UniTask<int>> f)
        {
            var sum = 0;
            foreach (var item in items)
            {
                sum += await f(item);
            }

            return sum;
        }

        /// <summary>Sequence: <c>items.Sum(f)</c> adds up <c>f(item)</c>.</summary>
        private static void Sequence(Defect defect, int[][] receivers)
        {
            var toy = new Toy<int[]>(defect, new[] { 9 });
            Func<int[], Func<int, UniTask<int>>, UniTask<int>> onValue = (x, f) =>
                toy.OnValue(x, items => SumAsync(items, f), items => Array.ForEach(items, item => _ = f(item)));
            Func<UniTask<int[]>, Func<int, UniTask<int>>, UniTask<int>> onTask = (x, f) =>
                toy.OnTask(x, items => SumAsync(items, f), items => Array.ForEach(items, item => _ = f(item)));

            UniTaskEquivalence.Sequence<int[], int, int, int>("Toy.Sum", receivers, v => v * 10,
                (x, f) =>
                {
                    var sum = 0;
                    foreach (var item in x)
                    {
                        sum += f(item);
                    }

                    return sum;
                },
                onValue,
                (x, f) => onTask(x, Lift(f)),
                onTask);
        }

        /// <summary>Factory: <c>Toy.Of(f)</c> gives <c>f()</c>.</summary>
        private static void Factory(Defect defect, int[] results)
        {
            var toy = new Toy<int>(defect, 0);
            UniTaskEquivalence.Factory<int, int>("Toy.Of", results,
                f => f(),
                f => toy.OnValue(0, unused => f(), unused => _ = f()));
        }

        /// <summary>Binary: <c>x.Match(first, second)</c> gives <c>first(x)</c> for a positive x and <c>second(-x)</c> otherwise.</summary>
        private static void Binary(Defect defect, int[] receivers)
        {
            var toy = new Toy<int>(defect, 1);
            Func<int, Func<int, UniTask<int>>, Func<int, UniTask<int>>, UniTask<int>> onValue = (x, first, second) =>
                toy.OnValue(x, v => v > 0 ? first(v) : second(-v), v => _ = v > 0 ? first(v) : second(-v));
            Func<UniTask<int>, Func<int, UniTask<int>>, Func<int, UniTask<int>>, UniTask<int>> onTask = (x, first, second) =>
                toy.OnTask(x, v => v > 0 ? first(v) : second(-v), v => _ = v > 0 ? first(v) : second(-v));

            UniTaskEquivalence.Binary<int, int, int, int>("Toy.Match", receivers, v => v * 10, v => v + 100,
                (x, first, second) => x > 0 ? first(x) : second(-x),
                onValue,
                (x, first, second) => onValue(x, first, Lift(second)),
                (x, first, second) => onValue(x, Lift(first), second),
                (x, first, second) => onTask(x, Lift(first), Lift(second)),
                onTask,
                (x, first, second) => onTask(x, first, Lift(second)),
                (x, first, second) => onTask(x, Lift(first), second));
        }

        /// <summary>Binary with a second callback without an argument: <c>x.Match(first, second)</c> gives <c>first(x)</c> or <c>second()</c>.</summary>
        private static void BinaryNoArgument(Defect defect, int[] receivers)
        {
            var toy = new Toy<int>(defect, -1);
            Func<int, Func<int, UniTask<int>>, Func<UniTask<int>>, UniTask<int>> onValue = (x, first, second) =>
                toy.OnValue(x, v => v > 0 ? first(v) : second(), v => _ = v > 0 ? first(v) : second());
            Func<UniTask<int>, Func<int, UniTask<int>>, Func<UniTask<int>>, UniTask<int>> onTask = (x, first, second) =>
                toy.OnTask(x, v => v > 0 ? first(v) : second(), v => _ = v > 0 ? first(v) : second());

            UniTaskEquivalence.Binary<int, int, int>("Toy.Match", receivers, v => v * 10, () => 5,
                (x, first, second) => x > 0 ? first(x) : second(),
                onValue,
                (x, first, second) => onValue(x, first, Lift(second)),
                (x, first, second) => onValue(x, Lift(first), second),
                (x, first, second) => onTask(x, Lift(first), Lift(second)),
                onTask,
                (x, first, second) => onTask(x, first, Lift(second)),
                (x, first, second) => onTask(x, Lift(first), second));
        }

        private static async UniTask<int> ChainAsync(int value, Func<int, UniTask<int>> binder, Func<int, int, UniTask<int>> selector)
        {
            var bound = await binder(value);
            return bound > 0 ? await selector(value, bound) : bound;
        }

        /// <summary>
        /// Chain: <c>x.SelectMany(binder, selector)</c> gives x when x is not positive, <c>binder(x)</c> when
        /// that is not positive, and <c>selector(x, binder(x))</c> otherwise.
        /// </summary>
        private static void Chain(Defect defect, int[] receivers)
        {
            var toy = new Toy<int>(defect, 1);
            Func<int, Func<int, UniTask<int>>, Func<int, int, UniTask<int>>, UniTask<int>> onValue = (x, binder, selector) =>
                toy.OnValue(x, v => v > 0 ? ChainAsync(v, binder, selector) : Done(v), v => _ = v > 0 ? binder(v) : Done(v));
            Func<UniTask<int>, Func<int, UniTask<int>>, Func<int, int, UniTask<int>>, UniTask<int>> onTask = (x, binder, selector) =>
                toy.OnTask(x, v => v > 0 ? ChainAsync(v, binder, selector) : Done(v), v => _ = v > 0 ? binder(v) : Done(v));

            UniTaskEquivalence.Chain<int, int, int, int, int, int>("Toy.SelectMany", receivers, v => v - 2, (v, bound) => v * 10 + bound,
                (x, binder, selector) =>
                {
                    if (x <= 0) return x;
                    var bound = binder(x);
                    return bound > 0 ? selector(x, bound) : bound;
                },
                onValue,
                (x, binder, selector) => onValue(x, binder, Lift(selector)),
                (x, binder, selector) => onValue(x, Lift(binder), selector),
                (x, binder, selector) => onTask(x, Lift(binder), Lift(selector)),
                onTask,
                (x, binder, selector) => onTask(x, binder, Lift(selector)),
                (x, binder, selector) => onTask(x, Lift(binder), selector));
        }

        // ---- what the drivers must report ------------------------------------------------------------

        /// <summary>One overload shape of a family. <c>IsAsync</c>: the callback that runs is the asynchronous form.</summary>
        private sealed class Shape
        {
            public Shape(string text, bool isTask, bool isAsync)
            {
                Text = text;
                IsTask = isTask;
                IsAsync = isAsync;
            }

            public readonly string Text;
            public readonly bool IsTask;
            public readonly bool IsAsync;
        }

        private static readonly Shape[] OneCallback =
        {
            new Shape("value receiver, async callback", false, true),
            new Shape("task receiver, sync callback", true, false),
            new Shape("task receiver, async callback", true, true),
        };

        /// <summary>The shapes of a two-callback driver; <paramref name="runs"/> is 0 when the first callback is the one that runs.</summary>
        private static Shape[] TwoCallbacks(string first, string second, int runs)
        {
            var shapes = new List<Shape>();
            foreach (var isTask in new[] { false, true })
            {
                foreach (var forms in new[] { new[] { false, false }, new[] { true, true }, new[] { true, false }, new[] { false, true } })
                {
                    if (!isTask && !forms[0] && !forms[1]) continue;
                    var text = (isTask ? "task" : "value") + " receiver, "
                        + (forms[0] ? "async " : "sync ") + first + ", " + (forms[1] ? "async " : "sync ") + second;
                    shapes.Add(new Shape(text, isTask, forms[runs]));
                }
            }

            return shapes.ToArray();
        }

        /// <summary>A toy family, the receiver on which its callback runs, and how the driver names things for it.</summary>
        private sealed class Family
        {
            /// <summary>Runs the driver on a toy implementation with this defect.</summary>
            public Action<Defect> Run;

            public string Header;
            public Shape[] Shapes;

            /// <summary>Case name without the shape: {0} is "/" + the receiver's mode for a task receiver, {1} the callback's mode.</summary>
            public string Case;

            /// <summary>Name of the callback that runs.</summary>
            public string Callback;

            /// <summary>Callback trace of the synchronous overload, of an implementation that runs the callbacks twice, and of one that runs them early.</summary>
            public string Trace, Twice, Early;

            /// <summary>Number of cases, and how many of them have a callback that faults.</summary>
            public int Cases, Faults;

            public string Name(Shape shape, string receiverMode, string callbackMode)
            {
                return shape.Text + ": " + string.Format(Case, shape.IsTask ? "/" + receiverMode : "", callbackMode);
            }
        }

        private const string Value = "CompletedValue";

        private static void ReportsEveryDefect(Family family)
        {
            var missing = new Failures();
            var reports = new Dictionary<Defect, AssertionException>();
            Action<Defect, string, string> expect = (defect, caseName, message) =>
            {
                missing.Case();
                if (!reports.ContainsKey(defect))
                {
                    try
                    {
                        family.Run(defect);
                        reports.Add(defect, null);
                    }
                    catch (AssertionException e)
                    {
                        reports.Add(defect, e);
                    }
                }

                var report = reports[defect];
                if (report == null)
                {
                    missing.Add(defect.ToString(), "the driver accepted the implementation");
                }
                else if (caseName == null)
                {
                    var header = report.Message.Split(new[] { Environment.NewLine }, StringSplitOptions.None)[0];
                    if (header != message) missing.Add(defect.ToString(), "the report starts with: " + header);
                }
                else if (Array.IndexOf((string[])report.Data[Failures.DataKey], caseName + ": " + message) < 0)
                {
                    missing.Add(defect.ToString(), "no line: " + caseName + ": " + message);
                }
            };

            var fault = "Faulted(InvalidOperationException: " + family.Callback + " fault)";
            foreach (var shape in family.Shapes)
            {
                var faulted = shape.IsAsync ? new[] { "CompletedFault", "PendingFault", "SyncThrow" } : new[] { "SyncThrow" };
                var canceled = shape.IsAsync ? new[] { "CompletedCancel", "PendingCancel", "SyncCancel" } : new[] { "SyncCancel" };

                if (shape.IsTask)
                {
                    foreach (var pending in new[] { "PendingValue", "PendingFault", "PendingCancel" })
                    {
                        expect(Defect.IgnoresSource, family.Name(shape, pending, Value), "completed before its source completed: Value(-7)");
                    }

                    expect(Defect.CallbackBeforeSource, family.Name(shape, "PendingValue", Value),
                        "invoked the callback before its source completed: " + family.Early);
                    if (ManualUniTask.CountsAwaits) expect(Defect.IgnoresSource, family.Name(shape, Value, Value), "never awaited its source");
                }

                if (shape.IsAsync)
                {
                    foreach (var pending in new[] { "PendingValue", "PendingFault", "PendingCancel" })
                    {
                        expect(Defect.CallbackNotAwaited, family.Name(shape, Value, pending),
                            "completed before the callback's task completed (not awaited): Value(-7)");
                    }

                    if (ManualUniTask.CountsAwaits) expect(Defect.CallbackNotAwaited, family.Name(shape, Value, Value), "never awaited the callback's task");
                }

                expect(Defect.NeverCompletes, family.Name(shape, Value, Value), "never completed");
                expect(Defect.CallbackTwice, family.Name(shape, Value, Value), "callback trace " + family.Twice + ", sync overload gives " + family.Trace);
                foreach (var mode in faulted)
                {
                    expect(Defect.SwallowsFault, family.Name(shape, Value, mode), "outcome Value(-7), sync overload gives " + fault);
                    expect(Defect.WrapsFault, family.Name(shape, Value, mode),
                        "outcome Faulted(InvalidOperationException: wrapped), sync overload gives " + fault);
                    expect(Defect.TurnsFaultIntoCancellation, family.Name(shape, Value, mode), "outcome Canceled(no token), sync overload gives " + fault);
                }

                foreach (var mode in canceled)
                {
                    expect(Defect.CancelsWithAnotherToken, family.Name(shape, Value, mode),
                        "outcome Canceled(another token), sync overload gives Canceled(" + family.Callback + " token)");
                }
            }

            // Only the cases with a faulting callback fail, and every case is counted.
            expect(Defect.SwallowsFault, null, family.Header + ": " + family.Faults + " failure(s) in " + family.Cases + " cases");
            missing.AssertNone(family.Header + ", known-bad implementations");
        }

        // ---- Unary -------------------------------------------------------------------------------------

        [Test]
        public void Unary_UniTask_AcceptsACorrectImplementation()
        {
            Unary(Defect.None, Receivers);
        }

        [Test]
        public void Unary_UniTask_ReportsEveryDefect()
        {
            ReportsEveryDefect(new Family
            {
                Run = defect => Unary(defect, new[] { 3 }),
                Header = "Toy.Apply: sync ≡ async (UniTask)",
                Shapes = OneCallback,
                Case = "receiver=3{0} callback={1}",
                Callback = "callback",
                Trace = "[callback(3)]",
                Twice = "[callback(3), callback(3)]",
                Early = "[callback(1)]",
                Cases = 74,
                Faults = 11,
            });
        }

        // ---- UnaryAction -------------------------------------------------------------------------------

        [Test]
        public void UnaryAction_UniTask_AcceptsACorrectImplementation()
        {
            UnaryAction(Defect.None, Receivers);
        }

        [Test]
        public void UnaryAction_UniTask_ReportsEveryDefect()
        {
            ReportsEveryDefect(new Family
            {
                Run = defect => UnaryAction(defect, new[] { 3 }),
                Header = "Toy.Tap: sync ≡ async (UniTask)",
                Shapes = OneCallback,
                Case = "receiver=3{0} callback={1}",
                Callback = "callback",
                Trace = "[callback(3)]",
                Twice = "[callback(3), callback(3)]",
                Early = "[callback(1)]",
                Cases = 74,
                Faults = 11,
            });
        }

        /// <summary>
        /// An implementation that calls the asynchronous action outside an async method lets a throw
        /// of the action escape synchronously, where the contract wants a faulted task.
        /// </summary>
        [Test]
        public void UnaryAction_UniTask_ReportsAnActionThatThrowsBeforeItReturnsItsTask()
        {
            var e = Assert.Throws<AssertionException>(() => UniTaskEquivalence.UnaryAction<int, int, int>("Toy.Tap", new[] { 3 },
                (x, f) =>
                {
                    if (x > 0) f(x);
                    return x;
                },
                (x, f) => x > 0 ? Then(f(x), x) : Done(x),
                (x, f) => TapCorrectly(x, Lift(f)),
                TapCorrectly));

            var report = (string[])e.Data[Failures.DataKey];
            var family = new Family { Case = "receiver=3{0} callback={1}" };
            CollectionAssert.Contains(report, family.Name(OneCallback[0], null, "SyncThrow")
                + ": outcome Threw(InvalidOperationException: callback fault), sync overload gives Faulted(InvalidOperationException: callback fault)");
            foreach (var line in report)
            {
                StringAssert.StartsWith(OneCallback[0].Text + ": ", line, "only the value receiver calls the action outside an async method");
            }
        }

        private static async UniTask<int> TapCorrectly(UniTask<int> source, Func<int, UniTask> action)
        {
            var value = await source;
            if (value > 0) await action(value);
            return value;
        }

        // ---- Nullary -----------------------------------------------------------------------------------

        [Test]
        public void Nullary_UniTask_AcceptsACorrectImplementation()
        {
            Nullary(Defect.None, Receivers);
        }

        [Test]
        public void Nullary_UniTask_ReportsEveryDefect()
        {
            ReportsEveryDefect(new Family
            {
                Run = defect => Nullary(defect, new[] { -2 }),
                Header = "Toy.OrElse: sync ≡ async (UniTask)",
                Shapes = OneCallback,
                Case = "receiver=-2{0} callback={1}",
                Callback = "callback",
                Trace = "[callback()]",
                Twice = "[callback(), callback()]",
                Early = "[callback()]",
                Cases = 74,
                Faults = 11,
            });
        }

        // ---- NullaryAction -----------------------------------------------------------------------------

        [Test]
        public void NullaryAction_UniTask_AcceptsACorrectImplementation()
        {
            NullaryAction(Defect.None, Receivers);
        }

        [Test]
        public void NullaryAction_UniTask_ReportsEveryDefect()
        {
            ReportsEveryDefect(new Family
            {
                Run = defect => NullaryAction(defect, new[] { 3 }),
                Header = "Toy.Tap: sync ≡ async (UniTask)",
                Shapes = OneCallback,
                Case = "receiver=3{0} callback={1}",
                Callback = "callback",
                Trace = "[callback()]",
                Twice = "[callback(), callback()]",
                Early = "[callback()]",
                Cases = 74,
                Faults = 11,
            });
        }

        // ---- Sequence ----------------------------------------------------------------------------------

        [Test]
        public void Sequence_UniTask_AcceptsACorrectImplementation()
        {
            Sequence(Defect.None, new[] { new[] { 1, 2 }, new int[0], new[] { 7 } });
        }

        /// <summary>
        /// Two items: 22 asynchronous and 7 synchronous callback scripts (every mode for both invocations,
        /// and every mode but CompletedValue for each single one), so 22 + 6 * (7 + 22) cases.
        /// </summary>
        [Test]
        public void Sequence_UniTask_ReportsEveryDefect()
        {
            ReportsEveryDefect(new Family
            {
                Run = defect => Sequence(defect, new[] { new[] { 1, 2 } }),
                Header = "Toy.Sum: sync ≡ async (UniTask)",
                Shapes = OneCallback,
                Case = "receiver=[1, 2]{0} callback={1}",
                Callback = "callback",
                Trace = "[callback(1), callback(2)]",
                Twice = "[callback(1), callback(2), callback(1), callback(2)]",
                Early = "[callback(9)]",
                Cases = 196,
                Faults = 33,
            });
        }

        /// <summary>The callback also gets every mode for one item only; "@1" is the second invocation.</summary>
        [Test]
        public void Sequence_UniTask_ScriptsEachSingleInvocation()
        {
            var family = new Family
            {
                Run = defect => Sequence(defect, new[] { new[] { 1, 2 } }),
                Header = "Toy.Sum: sync ≡ async (UniTask)",
                Shapes = OneCallback,
                Case = "receiver=[1, 2]{0} callback={1}",
            };

            var e = Assert.Throws<AssertionException>(() => family.Run(Defect.SwallowsFault));
            var report = (string[])e.Data[Failures.DataKey];
            var message = ": outcome Value(-7), sync overload gives Faulted(InvalidOperationException: callback fault)";
            CollectionAssert.Contains(report, family.Name(OneCallback[0], null, "PendingFault@0") + message);
            CollectionAssert.Contains(report, family.Name(OneCallback[0], null, "PendingFault@1") + message);
            CollectionAssert.Contains(report, family.Name(OneCallback[1], Value, "SyncThrow@1") + message);
            CollectionAssert.Contains(report, family.Name(OneCallback[2], "PendingValue", "SyncThrow@0") + message);
            CollectionAssert.DoesNotContain(report, family.Name(OneCallback[0], null, "PendingFault@2") + message);
            CollectionAssert.DoesNotContain(report, family.Name(OneCallback[0], null, "CompletedValue@0") + message);
        }

        /// <summary>
        /// "@1" is the second invocation and only that one: an implementation that counts a faulted
        /// callback task as 0 keeps the value of the other item, so the outcome names the item.
        /// </summary>
        [Test]
        public void Sequence_UniTask_AScriptedInvocationIsTheOneItsNameGives()
        {
            Func<UniTask<int[]>, Func<int, UniTask<int>>, UniTask<int>> onTask = async (x, f) => await SumCountingFaultsAsZero(await x, f);
            var e = Assert.Throws<AssertionException>(() => UniTaskEquivalence.Sequence<int[], int, int, int>("Toy.Sum", new[] { new[] { 1, 2 } }, v => v * 10,
                (x, f) =>
                {
                    var sum = 0;
                    foreach (var item in x)
                    {
                        sum += f(item);
                    }

                    return sum;
                },
                SumCountingFaultsAsZero,
                (x, f) => onTask(x, Lift(f)),
                onTask));

            var report = (string[])e.Data[Failures.DataKey];
            var family = new Family { Case = "receiver=[1, 2]{0} callback={1}" };
            const string gives = ", sync overload gives Faulted(InvalidOperationException: callback fault)";
            CollectionAssert.Contains(report, family.Name(OneCallback[0], null, "PendingFault@0") + ": outcome Value(20)" + gives);
            CollectionAssert.Contains(report, family.Name(OneCallback[0], null, "PendingFault@1") + ": outcome Value(10)" + gives);
        }

        private static async UniTask<int> SumCountingFaultsAsZero(int[] items, Func<int, UniTask<int>> f)
        {
            var sum = 0;
            foreach (var item in items)
            {
                try
                {
                    sum += await f(item);
                }
                catch (InvalidOperationException)
                {
                    // the defect: a fault of the callback is dropped
                }
            }

            return sum;
        }

        // ---- Factory -----------------------------------------------------------------------------------

        [Test]
        public void Factory_UniTask_AcceptsACorrectImplementation()
        {
            Factory(Defect.None, new[] { 4, -4 });
        }

        [Test]
        public void Factory_UniTask_ReportsEveryDefect()
        {
            ReportsEveryDefect(new Family
            {
                Run = defect => Factory(defect, new[] { 4 }),
                Header = "Toy.Of: sync ≡ async (UniTask)",
                Shapes = new[] { new Shape("async callback", false, true) },
                Case = "result=4{0} callback={1}",
                Callback = "callback",
                Trace = "[callback()]",
                Twice = "[callback(), callback()]",
                Cases = 8,
                Faults = 3,
            });
        }

        // ---- Binary ------------------------------------------------------------------------------------

        [Test]
        public void Binary_UniTask_AcceptsACorrectImplementation()
        {
            Binary(Defect.None, Receivers);
        }

        /// <summary>
        /// 838 cases for one receiver: the value receiver has 8 * 8 + 8 * 3 + 3 * 8 pairs of callback
        /// scripts, the task receiver 3 * 3 more in each of its six states.
        /// </summary>
        [Test]
        public void Binary_UniTask_ReportsEveryDefect()
        {
            ReportsEveryDefect(new Family
            {
                Run = defect => Binary(defect, new[] { 3 }),
                Header = "Toy.Match: sync ≡ async (UniTask)",
                Shapes = TwoCallbacks("first", "second", 0),
                Case = "receiver=3{0} first={1} second=CompletedValue",
                Callback = "first",
                Trace = "[first(3)]",
                Twice = "[first(3), first(3)]",
                Early = "[first(1)]",
                Cases = 838,
                Faults = 129,
            });
        }

        /// <summary>
        /// Each of the seven asynchronous overloads is run in its own shape: an implementation that is
        /// wrong in one overload only is reported in that shape only.
        /// </summary>
        [Test]
        public void Binary_UniTask_RunsEachOverloadInItsOwnShape([Values(0, 1, 2, 3, 4, 5, 6)] int broken)
        {
            Func<int, Func<int, UniTask<int>>, Func<int, UniTask<int>>, UniTask<int>> valueAsyncAsync = MatchCorrectly;
            Func<int, Func<int, UniTask<int>>, Func<int, int>, UniTask<int>> valueAsyncSync = (x, f, s) => MatchCorrectly(x, f, Lift(s));
            Func<int, Func<int, int>, Func<int, UniTask<int>>, UniTask<int>> valueSyncAsync = (x, f, s) => MatchCorrectly(x, Lift(f), s);
            Func<UniTask<int>, Func<int, int>, Func<int, int>, UniTask<int>> taskSyncSync = (x, f, s) => MatchCorrectly(x, Lift(f), Lift(s));
            Func<UniTask<int>, Func<int, UniTask<int>>, Func<int, UniTask<int>>, UniTask<int>> taskAsyncAsync = MatchCorrectly;
            Func<UniTask<int>, Func<int, UniTask<int>>, Func<int, int>, UniTask<int>> taskAsyncSync = (x, f, s) => MatchCorrectly(x, f, Lift(s));
            Func<UniTask<int>, Func<int, int>, Func<int, UniTask<int>>, UniTask<int>> taskSyncAsync = (x, f, s) => MatchCorrectly(x, Lift(f), s);
            switch (broken)
            {
                case 0: valueAsyncAsync = (x, f, s) => Done(-7); break;
                case 1: valueAsyncSync = (x, f, s) => Done(-7); break;
                case 2: valueSyncAsync = (x, f, s) => Done(-7); break;
                case 3: taskSyncSync = (x, f, s) => Done(-7); break;
                case 4: taskAsyncAsync = (x, f, s) => Done(-7); break;
                case 5: taskAsyncSync = (x, f, s) => Done(-7); break;
                default: taskSyncAsync = (x, f, s) => Done(-7); break;
            }

            var e = Assert.Throws<AssertionException>(() => UniTaskEquivalence.Binary<int, int, int, int>("Toy.Match", new[] { 3 }, v => v * 10, v => v + 100,
                (x, first, second) => x > 0 ? first(x) : second(-x),
                valueAsyncAsync, valueAsyncSync, valueSyncAsync, taskSyncSync, taskAsyncAsync, taskAsyncSync, taskSyncAsync));

            var report = (string[])e.Data[Failures.DataKey];
            var shape = TwoCallbacks("first", "second", 0)[broken].Text;
            Assert.That(report, Is.Not.Empty);
            foreach (var line in report)
            {
                StringAssert.StartsWith(shape + ": ", line);
            }
        }

        private static async UniTask<int> MatchCorrectly(int value, Func<int, UniTask<int>> first, Func<int, UniTask<int>> second)
        {
            return value > 0 ? await first(value) : await second(-value);
        }

        private static async UniTask<int> MatchCorrectly(UniTask<int> source, Func<int, UniTask<int>> first, Func<int, UniTask<int>> second)
        {
            return await MatchCorrectly(await source, first, second);
        }

        [Test]
        public void BinaryWithoutArgument_UniTask_AcceptsACorrectImplementation()
        {
            BinaryNoArgument(Defect.None, Receivers);
        }

        [Test]
        public void BinaryWithoutArgument_UniTask_ReportsEveryDefect()
        {
            ReportsEveryDefect(new Family
            {
                Run = defect => BinaryNoArgument(defect, new[] { -2 }),
                Header = "Toy.Match: sync ≡ async (UniTask)",
                Shapes = TwoCallbacks("first", "second", 1),
                Case = "receiver=-2{0} first=CompletedValue second={1}",
                Callback = "second",
                Trace = "[second()]",
                Twice = "[second(), second()]",
                Early = "[second()]",
                Cases = 838,
                Faults = 129,
            });
        }

        // ---- Chain -------------------------------------------------------------------------------------

        [Test]
        public void Chain_UniTask_AcceptsACorrectImplementation()
        {
            Chain(Defect.None, new[] { 3, 1, -2 });
        }

        /// <summary>
        /// The binder is the callback whose mode varies here. The selector faults in the cases in which
        /// the binder gives a value, so 164 of the 838 cases have a faulting callback: 129 by the binder.
        /// </summary>
        [Test]
        public void Chain_UniTask_ReportsEveryDefect()
        {
            ReportsEveryDefect(new Family
            {
                Run = defect => Chain(defect, new[] { 3 }),
                Header = "Toy.SelectMany: sync ≡ async (UniTask)",
                Shapes = TwoCallbacks("binder", "selector", 0),
                Case = "receiver=3{0} binder={1} selector=CompletedValue",
                Callback = "binder",
                Trace = "[binder(3), selector((3, 1))]",
                Twice = "[binder(3), selector((3, 1)), binder(3), selector((3, 1))]",
                Early = "[binder(1)]",
                Cases = 838,
                Faults = 164,
            });
        }

        /// <summary>The selector gets the receiver's value and the binder's, and its task is awaited as well.</summary>
        [Test]
        public void Chain_UniTask_ChecksTheSelectorToo()
        {
            var e = Assert.Throws<AssertionException>(() => Chain(Defect.SwallowsFault, new[] { 3 }));
            var report = (string[])e.Data[Failures.DataKey];
            var message = ": outcome Value(-7), sync overload gives Faulted(InvalidOperationException: selector fault)";
            CollectionAssert.Contains(report, "value receiver, async binder, async selector: receiver=3 binder=PendingValue selector=PendingFault" + message);
            CollectionAssert.Contains(report, "value receiver, sync binder, async selector: receiver=3 binder=CompletedValue selector=CompletedFault" + message);
            CollectionAssert.Contains(report, "task receiver, async binder, sync selector: receiver=3/PendingValue binder=CompletedValue selector=SyncThrow" + message);
        }

        /// <summary>
        /// Each case faults or cancels with fresh exception instances rather than reusing one across
        /// cases (#157), while still sharing that instance between the synchronous reference and the
        /// asynchronous run.
        /// </summary>
        [Test]
        public void EachCase_UniTask_UsesFreshExceptionInstances()
        {
            var observed = new List<Exception>();

            async UniTask<int> Observe(UniTask<int> source, Func<int, UniTask<int>> callback)
            {
                try
                {
                    var value = await source;
                    return value > 0 ? await callback(value) : value;
                }
                catch (Exception e)
                {
                    observed.Add(e);
                    throw;
                }
            }

            UniTaskEquivalence.Unary<int, int, int, int>("Toy.Observe", new[] { 3 }, v => v * 10,
                (x, f) => x > 0 ? f(x) : x,
                (x, f) => Observe(Done(x), f),
                (x, f) => Observe(x, Lift(f)),
                (x, f) => Observe(x, f));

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
