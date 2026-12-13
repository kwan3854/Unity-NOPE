using System;
using System.Collections.Generic;
using System.Threading;

namespace NOPE.TestKit
{
    /// <summary>
    /// The exceptions and tokens of one role ("source", "callback", "input 2"). Each role keeps one
    /// canceled token for the run, while exceptions are created fresh per case and shared only
    /// between that case's synchronous reference and asynchronous run. Reusing one exception across
    /// cases accumulates captured stack frames on every <c>ExceptionDispatchInfo.Capture</c> and
    /// exhausts memory on Unity 7 IL2CPP (#157).
    /// </summary>
    internal static class Roles
    {
        private static readonly Dictionary<string, CancellationToken> Tokens = new Dictionary<string, CancellationToken>();

        public static Exception NewFault(string role) => new InvalidOperationException(role + " fault");

        public static OperationCanceledException NewCancel(string role) => new OperationCanceledException(Token(role));

        private static CancellationToken Token(string role)
        {
            if (!Tokens.TryGetValue(role, out var token))
            {
                token = CancelTokens.Create(role + " token");
                Tokens.Add(role, token);
            }

            return token;
        }
    }

    /// <summary>What one callback parameter does in one case.</summary>
    internal sealed class SlotSpec
    {
        public SlotSpec(string name, bool isAsync, AsyncMode mode, int position)
        {
            Name = name;
            IsAsync = isAsync;
            Mode = mode;
            Position = position;
        }

        public readonly string Name;
        public readonly bool IsAsync;
        public readonly AsyncMode Mode;

        /// <summary>-1: every invocation has <see cref="Mode"/>. Otherwise only this invocation has it and the others return a value.</summary>
        public readonly int Position;

        public string Text => Name + "=" + Mode + (Position < 0 ? "" : "@" + Position);
    }

    /// <summary>
    /// One callback parameter of the overload under test. It records every invocation in the trace and
    /// behaves as its mode says. <c>Sync…</c> gives the delegate for a synchronous overload,
    /// <c>Async…</c> the one for an asynchronous overload: it returns the scripted task, and the flavor
    /// turns that into a UniTask or an Awaitable.
    /// </summary>
    public sealed class Slot
    {
        private readonly SlotSpec _spec;
        private readonly Trace _trace;
        private readonly List<Scripted> _tasks;

        internal Slot(SlotSpec spec, Trace trace, List<Scripted> tasks)
            : this(spec, trace, tasks, Roles.NewFault(spec.Name), Roles.NewCancel(spec.Name))
        {
        }

        internal Slot(SlotSpec spec, Trace trace, List<Scripted> tasks, Exception fault, OperationCanceledException cancel)
        {
            _spec = spec;
            _trace = trace;
            _tasks = tasks;
            Fault = fault;
            Cancel = cancel;
        }

        public string Name => _spec.Name;

        /// <summary>True when the overload of this case takes the asynchronous form of the callback.</summary>
        public bool IsAsync => _spec.IsAsync;

        public AsyncMode Mode => _spec.Mode;

        /// <summary>The exception the callback throws, or its task carries, in the fault modes.</summary>
        public Exception Fault { get; }

        /// <summary>The exception the callback throws in the cancel modes; its token cancels the callback's task.</summary>
        public OperationCanceledException Cancel { get; }

        /// <summary>How many times the callback has run.</summary>
        public int Invocations { get; private set; }

        public Func<TRet> Sync<TRet>(Func<TRet> body)
        {
            return () =>
            {
                ThrowUnlessValue(Enter());
                return body();
            };
        }

        public Func<TArg, TRet> Sync<TArg, TRet>(Func<TArg, TRet> body)
        {
            return arg =>
            {
                ThrowUnlessValue(Enter(arg));
                return body(arg);
            };
        }

        public Func<TFirst, TSecond, TRet> Sync<TFirst, TSecond, TRet>(Func<TFirst, TSecond, TRet> body)
        {
            return (first, second) =>
            {
                ThrowUnlessValue(Enter((first, second)));
                return body(first, second);
            };
        }

        public Action SyncAction()
        {
            return () => ThrowUnlessValue(Enter());
        }

        public Action<TArg> SyncAction<TArg>()
        {
            return arg => ThrowUnlessValue(Enter(arg));
        }

        public Func<Scripted<TRet>> Async<TRet>(Func<TRet> body)
        {
            return () =>
            {
                var mode = Enter();
                return Script(new Scripted<TRet>(Name, mode, AsyncModes.IsValue(mode) ? body() : default, Fault, Cancel));
            };
        }

        public Func<TArg, Scripted<TRet>> Async<TArg, TRet>(Func<TArg, TRet> body)
        {
            return arg =>
            {
                var mode = Enter(arg);
                return Script(new Scripted<TRet>(Name, mode, AsyncModes.IsValue(mode) ? body(arg) : default, Fault, Cancel));
            };
        }

        public Func<TFirst, TSecond, Scripted<TRet>> Async<TFirst, TSecond, TRet>(Func<TFirst, TSecond, TRet> body)
        {
            return (first, second) =>
            {
                var mode = Enter((first, second));
                return Script(new Scripted<TRet>(Name, mode, AsyncModes.IsValue(mode) ? body(first, second) : default, Fault, Cancel));
            };
        }

        public Func<ScriptedVoid> AsyncAction()
        {
            return () => Script(new ScriptedVoid(Name, Enter(), Fault, Cancel));
        }

        public Func<TArg, ScriptedVoid> AsyncAction<TArg>()
        {
            return arg => Script(new ScriptedVoid(Name, Enter(arg), Fault, Cancel));
        }

        private AsyncMode Enter()
        {
            _trace.Add(Name);
            return NextMode();
        }

        private AsyncMode Enter(object argument)
        {
            _trace.Add(Name, argument);
            return NextMode();
        }

        private AsyncMode NextMode()
        {
            var index = Invocations++;
            return _spec.Position < 0 || _spec.Position == index ? _spec.Mode : AsyncMode.CompletedValue;
        }

        private void ThrowUnlessValue(AsyncMode mode)
        {
            if (AsyncModes.IsValue(mode)) return;
            if (AsyncModes.IsCancel(mode)) throw Cancel;
            throw Fault;
        }

        private TScripted Script<TScripted>(TScripted scripted)
            where TScripted : Scripted
        {
            _tasks.Add(scripted);
            return scripted;
        }
    }

    /// <summary>The scripted input tasks of one case of an <c>Inputs</c> driver, handed out in argument order.</summary>
    public sealed class InputSet
    {
        private readonly AsyncMode[] _modes;
        private readonly List<Scripted> _inputs = new List<Scripted>();

        internal InputSet(AsyncMode[] modes)
        {
            _modes = modes;
        }

        internal IReadOnlyList<Scripted> Inputs => _inputs;

        public Scripted<T> Next<T>(T value)
        {
            var role = "input " + (_inputs.Count + 1);
            var input = new Scripted<T>(role, _modes[_inputs.Count], value, Roles.NewFault(role), Roles.NewCancel(role));
            _inputs.Add(input);
            return input;
        }

        public Scripted<T>[] NextAll<T>(T[] values)
        {
            var inputs = new Scripted<T>[values.Length];
            for (var i = 0; i < values.Length; i++)
            {
                inputs[i] = Next(values[i]);
            }

            return inputs;
        }
    }

    /// <summary>
    /// The flavor-neutral part of the <c>sync ≡ async</c> drivers. The synchronous overload is the
    /// reference: every asynchronous overload must give the same outcome and the same callback trace
    /// for every state of its inputs, must not complete or call back before what it awaits has
    /// completed, and must await every task exactly once.
    /// The flavor files (<c>UniTaskEquivalence</c>, <c>AwaitableEquivalence</c>) only convert
    /// <see cref="Scripted{T}"/> to their task type and observe the returned task.
    /// </summary>
    internal static class Equivalence
    {
        public const string Callback = "callback";

        /// <summary>
        /// Receiver and one callback: <c>Unary</c>, <c>UnaryAction</c>, <c>Nullary</c>, <c>NullaryAction</c>, <c>Sequence</c>.
        /// With <c>callbackPerItem</c> the callback runs once per item, and every single invocation also gets every mode.
        /// </summary>
        public static void OneCallback<TSrc, TOut>(
            string flavor,
            string family,
            IEnumerable<TSrc> sources,
            DriverOption[] options,
            bool callbackPerItem,
            Func<TSrc, Slot, TOut> sync,
            Func<TSrc, Slot, Probe<TOut>> valueAsync,
            Func<Scripted<TSrc>, Slot, Probe<TOut>> taskSync,
            Func<Scripted<TSrc>, Slot, Probe<TOut>> taskAsync)
        {
            var run = new EquivalenceRun<TOut>(flavor, family, options);
            foreach (var item in sources)
            {
                var source = item;
                var text = "receiver=" + Describe.Value(source);
                var invocations = callbackPerItem ? Invocations(source, sync) : 0;

                foreach (var spec in Specs(Callback, true, invocations))
                {
                    run.Check("value receiver, async callback", text, null, new[] { spec },
                        slots => sync(source, slots[0]), slots => valueAsync(source, slots[0]));
                }

                foreach (var mode in AsyncModes.ForTasks)
                {
                    foreach (var spec in Specs(Callback, false, invocations))
                    {
                        var receiver = Receiver(mode, source);
                        run.Check("task receiver, sync callback", text, receiver, new[] { spec },
                            slots => sync(source, slots[0]), slots => taskSync(receiver, slots[0]));
                    }

                    foreach (var spec in Specs(Callback, true, invocations))
                    {
                        var receiver = Receiver(mode, source);
                        run.Check("task receiver, async callback", text, receiver, new[] { spec },
                            slots => sync(source, slots[0]), slots => taskAsync(receiver, slots[0]));
                    }
                }
            }

            run.AssertNone();
        }

        /// <summary>One asynchronous callback and no receiver: <c>Factory</c>.</summary>
        public static void Factory<TRet, TOut>(
            string flavor,
            string family,
            IEnumerable<TRet> results,
            DriverOption[] options,
            Func<TRet, Slot, TOut> sync,
            Func<TRet, Slot, Probe<TOut>> factory)
        {
            var run = new EquivalenceRun<TOut>(flavor, family, options);
            foreach (var item in results)
            {
                var result = item;
                foreach (var spec in Specs(Callback, true, 0))
                {
                    run.Check("async callback", "result=" + Describe.Value(result), null, new[] { spec },
                        slots => sync(result, slots[0]), slots => factory(result, slots[0]));
                }
            }

            run.AssertNone();
        }

        /// <summary>Receiver and two callbacks: <c>Binary</c> (exactly one runs) and <c>Chain</c> (the second runs after the first).</summary>
        public static void TwoCallbacks<TSrc, TOut>(
            string flavor,
            string family,
            string first,
            string second,
            IEnumerable<TSrc> sources,
            DriverOption[] options,
            Func<TSrc, Slot, Slot, TOut> sync,
            Func<TSrc, Slot, Slot, Probe<TOut>> valueAsyncAsync,
            Func<TSrc, Slot, Slot, Probe<TOut>> valueAsyncSync,
            Func<TSrc, Slot, Slot, Probe<TOut>> valueSyncAsync,
            Func<Scripted<TSrc>, Slot, Slot, Probe<TOut>> taskSyncSync,
            Func<Scripted<TSrc>, Slot, Slot, Probe<TOut>> taskAsyncAsync,
            Func<Scripted<TSrc>, Slot, Slot, Probe<TOut>> taskAsyncSync,
            Func<Scripted<TSrc>, Slot, Slot, Probe<TOut>> taskSyncAsync)
        {
            var run = new EquivalenceRun<TOut>(flavor, family, options);
            foreach (var item in sources)
            {
                var source = item;
                var text = "receiver=" + Describe.Value(source);
                Func<Slot[], TOut> reference = slots => sync(source, slots[0], slots[1]);

                for (var shape = 0; shape < 4; shape++)
                {
                    var firstAsync = shape == 1 || shape == 2;
                    var secondAsync = shape == 1 || shape == 3;
                    var shapeText = (firstAsync ? "async " : "sync ") + first + ", " + (secondAsync ? "async " : "sync ") + second;
                    var onValue = shape == 1 ? valueAsyncAsync : shape == 2 ? valueAsyncSync : valueSyncAsync;
                    var onTask = shape == 0 ? taskSyncSync : shape == 1 ? taskAsyncAsync : shape == 2 ? taskAsyncSync : taskSyncAsync;

                    foreach (var firstSpec in Specs(first, firstAsync, 0))
                    {
                        foreach (var secondSpec in Specs(second, secondAsync, 0))
                        {
                            var specs = new[] { firstSpec, secondSpec };
                            if (shape != 0)
                            {
                                run.Check("value receiver, " + shapeText, text, null, specs,
                                    reference, slots => onValue(source, slots[0], slots[1]));
                            }

                            foreach (var mode in AsyncModes.ForTasks)
                            {
                                var receiver = Receiver(mode, source);
                                run.Check("task receiver, " + shapeText, text, receiver, specs,
                                    reference, slots => onTask(receiver, slots[0], slots[1]));
                            }
                        }
                    }
                }
            }

            run.AssertNone();
        }

        /// <summary>Task inputs and no callback: <c>Inputs</c>. <paramref name="arity"/> gives the number of inputs of one value.</summary>
        public static void Inputs<TValues, TOut>(
            string flavor,
            string family,
            IEnumerable<TValues> values,
            DriverOption[] options,
            Func<TValues, int> arity,
            Func<TValues, TOut> sync,
            Func<TValues, InputSet, Probe<TOut>> invoke)
        {
            var run = new EquivalenceRun<TOut>(flavor, family, options);
            var rule = run.Find<InputsNotAwaited<TValues>>();
            foreach (var item in values)
            {
                var value = item;
                var count = arity(value);
                var needed = rule == null ? count : Math.Max(0, Math.Min(count, rule.Awaited(value)));
                run.CheckInputs("values=" + Describe.Value(value), count, needed, needed < count ? rule : null,
                    () => sync(value), set => invoke(value, set));
            }

            run.AssertNone();
        }

        private static Scripted<TSrc> Receiver<TSrc>(AsyncMode mode, TSrc source)
        {
            return new Scripted<TSrc>("source", mode, source, Roles.NewFault("source"), Roles.NewCancel("source"));
        }

        /// <summary>How often the synchronous overload calls back when every callback returns a value.</summary>
        private static int Invocations<TSrc, TOut>(TSrc source, Func<TSrc, Slot, TOut> sync)
        {
            var slot = new Slot(new SlotSpec(Callback, false, AsyncMode.CompletedValue, -1), new Trace(), null);
            Outcome<TOut>.Capture(() => sync(source, slot));
            return slot.Invocations;
        }

        /// <summary>Every mode for every invocation; with more than one invocation, also every mode for each single invocation.</summary>
        private static List<SlotSpec> Specs(string name, bool isAsync, int invocations)
        {
            var modes = isAsync ? AsyncModes.ForAsyncCallbacks : AsyncModes.ForSyncCallbacks;
            var specs = new List<SlotSpec>();
            foreach (var mode in modes)
            {
                specs.Add(new SlotSpec(name, isAsync, mode, -1));
            }

            for (var position = 0; invocations > 1 && position < invocations; position++)
            {
                foreach (var mode in modes)
                {
                    if (mode != AsyncMode.CompletedValue) specs.Add(new SlotSpec(name, isAsync, mode, position));
                }
            }

            return specs;
        }
    }

    /// <summary>One driver call: checks the cases, collects the failures, and accounts for the declared deviations.</summary>
    internal sealed class EquivalenceRun<TOut>
    {
        private readonly string _what;
        private readonly Failures _failures = new Failures();
        private readonly List<Deviation> _deviations = new List<Deviation>();
        private readonly IEqualityComparer<TOut> _comparer;

        public EquivalenceRun(string flavor, string family, DriverOption[] options)
        {
            _what = family + ": sync ≡ async (" + flavor + ")";
            foreach (var option in options)
            {
                if (option is Deviation deviation) _deviations.Add(deviation);
                else if (option is OutcomeComparer<TOut> comparer) _comparer = comparer;
                else throw new ArgumentException(family + ": this driver cannot use the option " + option);
            }
        }

        public TOption Find<TOption>()
            where TOption : Deviation
        {
            foreach (var deviation in _deviations)
            {
                if (deviation is TOption found) return found;
            }

            return null;
        }

        public void AssertNone()
        {
            foreach (var deviation in _deviations)
            {
                if (deviation.Applied == 0) _failures.Add("deviations", "declared deviation " + deviation + " did not apply to any case");
            }

            _failures.AssertNone(_what);
        }

        /// <summary>One case of a driver with callbacks. <paramref name="receiver"/> is null for a value receiver.</summary>
        public void Check(
            string shape,
            string receiverText,
            Scripted receiver,
            SlotSpec[] specs,
            Func<Slot[], TOut> reference,
            Func<Slot[], Probe<TOut>> invoke)
        {
            _failures.Case();
            var caseName = shape + ": " + receiverText + (receiver == null ? "" : "/" + receiver.Mode);
            foreach (var spec in specs)
            {
                caseName += " " + spec.Text;
            }

            // Reference: the synchronous overload. A receiver task that is not a value never reaches it:
            // it is the same as a synchronous call that throws.
            var referenceTrace = new Trace();
            var referenceSlots = Slots(specs, referenceTrace, null);
            Outcome<TOut> referenceOutcome;
            if (receiver == null || AsyncModes.IsValue(receiver.Mode)) referenceOutcome = Outcome<TOut>.Capture(() => reference(referenceSlots));
            else if (AsyncModes.IsCancel(receiver.Mode)) referenceOutcome = Outcome<TOut>.Threw(receiver.Cancel);
            else referenceOutcome = Outcome<TOut>.Threw(receiver.Fault);

            var info = new EquivalenceCase(shape, receiver != null, receiver == null ? AsyncMode.CompletedValue : receiver.Mode, referenceSlots);
            var contract = referenceOutcome.AsAsync();
            var expected = Expected(info, referenceOutcome, contract, out var deviation);

            // Actual: the asynchronous overload, driven step by step.
            var trace = new Trace();
            var tasks = new List<Scripted>();
            var probe = invoke(Slots(specs, trace, tasks, referenceSlots));
            if (receiver != null && receiver.IsPending)
            {
                if (probe.IsCompleted) _failures.Add(caseName, "completed before its source completed: " + probe.Outcome);
                if (trace.Count != 0) _failures.Add(caseName, "invoked the callback before its source completed: " + trace);
                receiver.Release();
            }

            // The list grows while it is walked: releasing one callback task can run the next callback.
            for (var i = 0; i < tasks.Count; i++)
            {
                if (!tasks[i].IsPending) continue;
                if (probe.IsCompleted) _failures.Add(caseName, "completed before the callback's task completed (not awaited): " + probe.Outcome);
                tasks[i].Release();
            }

            CheckOutcome(caseName, probe, contract, expected, deviation);
            if (!trace.Equals(referenceTrace)) _failures.Add(caseName, "callback trace " + trace + ", sync overload gives " + referenceTrace);

            if (receiver != null) CheckAwaitedOnce(caseName, receiver, "its source");
            foreach (var task in tasks)
            {
                if (task.IsBound) CheckAwaitedOnce(caseName, task, "the callback's task");
            }
        }

        /// <summary>
        /// One value of an <c>Inputs</c> driver, in every combination of input states the driver uses.
        /// Inputs are awaited in argument order, and the first one that is not a value decides the
        /// outcome; only the first <paramref name="needed"/> inputs are awaited at all.
        /// </summary>
        public void CheckInputs(
            string valuesText,
            int arity,
            int needed,
            Deviation notAwaited,
            Func<TOut> reference,
            Func<InputSet, Probe<TOut>> invoke)
        {
            if (notAwaited != null) notAwaited.Applied++;
            foreach (var modes in ModeVectors(arity))
            {
                CheckInputs(valuesText, modes, needed, notAwaited, false, reference, invoke);
                if (PendingAmong(modes, needed) > 1) CheckInputs(valuesText, modes, needed, notAwaited, true, reference, invoke);
            }
        }

        private void CheckInputs(
            string valuesText,
            AsyncMode[] modes,
            int needed,
            Deviation notAwaited,
            bool reverse,
            Func<TOut> reference,
            Func<InputSet, Probe<TOut>> invoke)
        {
            _failures.Case();
            var caseName = "inputs: " + valuesText + " modes=" + Describe.Value(modes) + (reverse ? " released in reverse order" : "");

            var set = new InputSet(modes);
            var probe = invoke(set);
            var inputs = set.Inputs;

            // Reference: the first input (in argument order) that is not a value ends the call.
            var awaited = needed;
            Outcome<TOut> referenceOutcome = default;
            for (var i = 0; i < needed; i++)
            {
                if (AsyncModes.IsValue(modes[i])) continue;
                referenceOutcome = AsyncModes.IsCancel(modes[i]) ? Outcome<TOut>.Threw(inputs[i].Cancel) : Outcome<TOut>.Threw(inputs[i].Fault);
                awaited = i + 1;
                break;
            }

            if (referenceOutcome.Kind == OutcomeKind.Pending) referenceOutcome = Outcome<TOut>.Capture(reference);
            var info = new EquivalenceCase("inputs", true, AsyncMode.CompletedValue, new Slot[0]);
            var contract = referenceOutcome.AsAsync();
            var expected = Expected(info, referenceOutcome, contract, out var deviation);

            for (var step = 0; step < awaited; step++)
            {
                var index = reverse ? awaited - 1 - step : step;
                if (!inputs[index].IsPending) continue;
                if (probe.IsCompleted) _failures.Add(caseName, "completed before its source completed: input " + (index + 1) + ", " + probe.Outcome);
                inputs[index].Release();
            }

            var doesNotOccur = notAwaited == null ? "" : ": declared deviation " + notAwaited + " does not occur";
            var released = false;
            for (var index = awaited; index < inputs.Count; index++)
            {
                if (!inputs[index].IsPending) continue;
                if (probe.IsPending && !released)
                {
                    _failures.Add(caseName, "did not complete when the inputs it needs had completed" + (index < needed ? "" : doesNotOccur));
                }

                released = true;
                inputs[index].Release();
            }

            CheckOutcome(caseName, probe, contract, expected, deviation);

            for (var index = 0; index < inputs.Count; index++)
            {
                var count = inputs[index].AwaitCount;
                if (count < 0) continue;
                var name = "input " + (index + 1);
                if (index < awaited) CheckAwaitedOnce(caseName, inputs[index], name);
                else if (count > 0 && index >= needed) _failures.Add(caseName, "awaited " + name + doesNotOccur);
                else if (count > 0) _failures.Add(caseName, "awaited " + name + " after input " + awaited + " had ended the call");
            }
        }

        private static Slot[] Slots(SlotSpec[] specs, Trace trace, List<Scripted> tasks)
        {
            var slots = new Slot[specs.Length];
            for (var i = 0; i < specs.Length; i++)
            {
                slots[i] = new Slot(specs[i], trace, tasks);
            }

            return slots;
        }

        private static Slot[] Slots(SlotSpec[] specs, Trace trace, List<Scripted> tasks, Slot[] shared)
        {
            var slots = new Slot[specs.Length];
            for (var i = 0; i < specs.Length; i++)
            {
                slots[i] = new Slot(specs[i], trace, tasks, shared[i].Fault, shared[i].Cancel);
            }

            return slots;
        }

        private Outcome<TOut> Expected(EquivalenceCase info, Outcome<TOut> reference, Outcome<TOut> contract, out Deviation applied)
        {
            foreach (var deviation in _deviations)
            {
                var changed = deviation.Change(info, reference, contract);
                if (changed.Equals(contract, _comparer)) continue;
                deviation.Applied++;
                applied = deviation;
                return changed;
            }

            applied = null;
            return contract;
        }

        private void CheckOutcome(string caseName, Probe<TOut> probe, Outcome<TOut> contract, Outcome<TOut> expected, Deviation deviation)
        {
            if (probe.IsPending)
            {
                _failures.Add(caseName, "never completed");
                return;
            }

            if (probe.CompletionCount != 1) _failures.Add(caseName, "completed " + probe.CompletionCount + " times");
            if (probe.Outcome.Equals(expected, _comparer)) return;

            if (deviation == null)
            {
                _failures.Add(caseName, "outcome " + probe.Outcome + ", sync overload gives " + expected);
            }
            else if (probe.Outcome.Equals(contract, _comparer))
            {
                _failures.Add(caseName, "declared deviation " + deviation + " does not occur: outcome " + probe.Outcome + " is what the sync overload gives");
            }
            else
            {
                _failures.Add(caseName, "outcome " + probe.Outcome + ", declared deviation " + deviation + " gives " + expected);
            }
        }

        private void CheckAwaitedOnce(string caseName, Scripted task, string name)
        {
            var count = task.AwaitCount;
            if (count == 0) _failures.Add(caseName, "never awaited " + name);
            else if (count > 1) _failures.Add(caseName, "awaited " + name + " " + count + " times");
        }

        private static int PendingAmong(AsyncMode[] modes, int needed)
        {
            var pending = 0;
            for (var i = 0; i < needed; i++)
            {
                if (AsyncModes.IsPending(modes[i])) pending++;
                if (!AsyncModes.IsValue(modes[i])) break;
            }

            return pending;
        }

        /// <summary>
        /// All inputs completed, all pending, and every single input in every state while the others
        /// are completed or pending values. With n inputs that is at most 2 + 10 n vectors instead of 6^n.
        /// </summary>
        private static List<AsyncMode[]> ModeVectors(int arity)
        {
            var vectors = new List<AsyncMode[]>();
            var seen = new HashSet<string>();
            foreach (var others in new[] { AsyncMode.CompletedValue, AsyncMode.PendingValue })
            {
                for (var index = -1; index < arity; index++)
                {
                    foreach (var mode in AsyncModes.ForTasks)
                    {
                        var vector = new AsyncMode[arity];
                        for (var i = 0; i < arity; i++)
                        {
                            vector[i] = i == index ? mode : others;
                        }

                        if (seen.Add(Describe.Value(vector))) vectors.Add(vector);
                        if (index < 0) break;
                    }
                }
            }

            return vectors;
        }
    }
}
