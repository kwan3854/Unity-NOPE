using System;
using System.Collections.Generic;

namespace NOPE.TestKit
{
    /// <summary>Something a test passes to a driver besides the overloads: a declared deviation, or how to compare results.</summary>
    public abstract class DriverOption
    {
    }

    /// <summary>What a deviation may look at to decide whether it applies to a case.</summary>
    public sealed class EquivalenceCase
    {
        internal EquivalenceCase(string shape, bool receiverIsTask, AsyncMode receiverMode, IReadOnlyList<Slot> callbacks)
        {
            Shape = shape;
            ReceiverIsTask = receiverIsTask;
            ReceiverMode = receiverMode;
            Callbacks = callbacks;
        }

        /// <summary>The overload shape, for example "value receiver, async callback".</summary>
        public string Shape { get; }

        public bool ReceiverIsTask { get; }

        /// <summary><see cref="AsyncMode.CompletedValue"/> for a value receiver.</summary>
        public AsyncMode ReceiverMode { get; }

        /// <summary>The callbacks as the synchronous reference saw them (mode, number of invocations).</summary>
        public IReadOnlyList<Slot> Callbacks { get; }
    }

    /// <summary>
    /// A known difference between an asynchronous overload and the synchronous reference, declared as
    /// data with the number of the issue that tracks it. A driver expects the deviation exactly where
    /// it is declared: the test fails when the deviation does not occur (the issue was fixed, so the
    /// contract and the test have to change), when it applies to no case, and of course when an
    /// undeclared difference occurs.
    /// </summary>
    public abstract class Deviation : DriverOption
    {
        protected Deviation(int issue, string description)
        {
            Issue = issue;
            Description = description;
        }

        public int Issue { get; }

        public string Description { get; }

        /// <summary>Number of cases whose expectation this deviation changed.</summary>
        public int Applied { get; internal set; }

        public override string ToString() => "#" + Issue + " (" + Description + ")";

        /// <summary>
        /// Contract X1: with a value receiver, an asynchronous callback that throws before it returns
        /// its task makes the method throw synchronously instead of returning a faulted task.
        /// </summary>
        public static Deviation SynchronousThrow(int issue, string description)
        {
            return new SynchronousThrowDeviation(issue, description);
        }

        /// <summary>A different outcome for the cases that <paramref name="when"/> selects.</summary>
        public static Deviation Outcome<TOut>(
            int issue, string description, Func<EquivalenceCase, bool> when, Func<Outcome<TOut>, Outcome<TOut>> expected)
        {
            return new OutcomeDeviation<TOut>(issue, description, when, expected);
        }

        /// <summary>
        /// Contract X3, for the <c>Inputs</c> drivers: only the first <c>awaited(values)</c> inputs are
        /// awaited; the others are left alone. <typeparamref name="TValues"/> is the element type of
        /// the driver's value list (a tuple for two or more inputs).
        /// </summary>
        public static InputsNotAwaited<TValues> InputsNotAwaited<TValues>(int issue, string description, Func<TValues, int> awaited)
        {
            return new InputsNotAwaited<TValues>(issue, description, awaited);
        }

        /// <summary>Returns the expectation for this case; the same value when the deviation does not apply.</summary>
        internal virtual Outcome<TOut> Change<TOut>(EquivalenceCase info, Outcome<TOut> reference, Outcome<TOut> expected)
        {
            return expected;
        }

        private sealed class SynchronousThrowDeviation : Deviation
        {
            public SynchronousThrowDeviation(int issue, string description)
                : base(issue, description)
            {
            }

            internal override Outcome<TOut> Change<TOut>(EquivalenceCase info, Outcome<TOut> reference, Outcome<TOut> expected)
            {
                if (info.ReceiverIsTask || reference.Kind != OutcomeKind.Threw) return expected;
                for (var i = 0; i < info.Callbacks.Count; i++)
                {
                    var callback = info.Callbacks[i];
                    if (!callback.IsAsync || !AsyncModes.ThrowsBeforeReturning(callback.Mode)) continue;
                    if (ReferenceEquals(reference.Exception, callback.Fault) || ReferenceEquals(reference.Exception, callback.Cancel))
                    {
                        return reference;
                    }
                }

                return expected;
            }
        }

        private sealed class OutcomeDeviation<T> : Deviation
        {
            private readonly Func<EquivalenceCase, bool> _when;
            private readonly Func<Outcome<T>, Outcome<T>> _expected;

            public OutcomeDeviation(int issue, string description, Func<EquivalenceCase, bool> when, Func<Outcome<T>, Outcome<T>> expected)
                : base(issue, description)
            {
                _when = when;
                _expected = expected;
            }

            internal override Outcome<TOut> Change<TOut>(EquivalenceCase info, Outcome<TOut> reference, Outcome<TOut> expected)
            {
                if (!(expected is Outcome<T> typed) || !_when(info)) return expected;
                return (Outcome<TOut>)(object)_expected(typed);
            }
        }
    }

    /// <summary>See <see cref="Deviation.InputsNotAwaited{TValues}"/>.</summary>
    public sealed class InputsNotAwaited<TValues> : Deviation
    {
        internal InputsNotAwaited(int issue, string description, Func<TValues, int> awaited)
            : base(issue, description)
        {
            Awaited = awaited;
        }

        public Func<TValues, int> Awaited { get; }
    }

    /// <summary>
    /// How a driver compares the results of the two overloads when IEquatable is not enough, for
    /// example <c>Result&lt;T[], E&gt;</c>, whose equality compares the arrays by reference.
    /// </summary>
    public sealed class OutcomeComparer<TOut> : DriverOption, IEqualityComparer<TOut>
    {
        private readonly Func<TOut, TOut, bool> _equals;

        internal OutcomeComparer(Func<TOut, TOut, bool> equals)
        {
            _equals = equals;
        }

        public bool Equals(TOut x, TOut y) => _equals(x, y);

        public int GetHashCode(TOut obj) => 0;
    }

    public static class Compare
    {
        /// <summary>Two results are the same when their keys are (compared with <see cref="Same.Values{T}"/>).</summary>
        public static OutcomeComparer<TOut> By<TOut, TKey>(Func<TOut, TKey> key)
        {
            return new OutcomeComparer<TOut>((x, y) => Same.Values(key(x), key(y)));
        }
    }
}
