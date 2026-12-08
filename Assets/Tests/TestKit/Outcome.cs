using System;
using System.Collections.Generic;
using System.Threading;

namespace NOPE.TestKit
{
    public enum OutcomeKind
    {
        /// <summary>The operation has not completed yet.</summary>
        Pending,

        /// <summary>Completed with a value.</summary>
        Value,

        /// <summary>The call itself threw before returning (a synchronous throw).</summary>
        Threw,

        /// <summary>The returned task completed with an exception.</summary>
        Faulted,

        /// <summary>The returned task completed as canceled (an OperationCanceledException came out of the await).</summary>
        Canceled,
    }

    /// <summary>
    /// What a call produced: a value, an exception (thrown or carried by the task), or cancellation.
    /// Two outcomes are equal when the behavior contract calls them the same:
    /// values by equality, thrown and faulted outcomes by exception instance, cancellations by their
    /// CancellationToken (contract X7: the instance of an OperationCanceledException is not promised).
    /// </summary>
    public readonly struct Outcome<T> : IEquatable<Outcome<T>>
    {
        public readonly OutcomeKind Kind;
        public readonly T Value;
        public readonly Exception Exception;
        public readonly CancellationToken Token;

        private Outcome(OutcomeKind kind, T value, Exception exception, CancellationToken token)
        {
            Kind = kind;
            Value = value;
            Exception = exception;
            Token = token;
        }

        public static Outcome<T> Pending => new Outcome<T>(OutcomeKind.Pending, default, null, default);

        public static Outcome<T> OfValue(T value) => new Outcome<T>(OutcomeKind.Value, value, null, default);

        public static Outcome<T> Threw(Exception e) => new Outcome<T>(OutcomeKind.Threw, default, e, default);

        public static Outcome<T> Faulted(Exception e) => new Outcome<T>(OutcomeKind.Faulted, default, e, default);

        public static Outcome<T> Canceled(OperationCanceledException e) =>
            new Outcome<T>(OutcomeKind.Canceled, default, e, e.CancellationToken);

        public static Outcome<T> Canceled(CancellationToken token) => new Outcome<T>(OutcomeKind.Canceled, default, null, token);

        /// <summary>Runs a synchronous call and captures its value or the exception it throws.</summary>
        public static Outcome<T> Capture(Func<T> call)
        {
            try
            {
                return OfValue(call());
            }
            catch (Exception e)
            {
                return Threw(e);
            }
        }

        /// <summary>
        /// The same outcome as seen through an <c>async</c> method (contract A1): a thrown exception
        /// becomes a faulted task, a thrown OperationCanceledException a canceled one.
        /// </summary>
        public Outcome<T> AsAsync()
        {
            if (Kind != OutcomeKind.Threw) return this;
            return Exception is OperationCanceledException canceled ? Canceled(canceled) : Faulted(Exception);
        }

        public bool Equals(Outcome<T> other) => Equals(other, null);

        /// <summary>Compares values with <paramref name="comparer"/>; <c>null</c> means <see cref="Same.Values{T}"/>.</summary>
        public bool Equals(Outcome<T> other, IEqualityComparer<T> comparer)
        {
            if (Kind != other.Kind) return false;
            switch (Kind)
            {
                case OutcomeKind.Value:
                    return comparer == null ? Same.Values(Value, other.Value) : comparer.Equals(Value, other.Value);
                case OutcomeKind.Threw:
                case OutcomeKind.Faulted:
                    // The very same exception object must come out: no wrapping, no re-creation.
                    return ReferenceEquals(Exception, other.Exception);
                case OutcomeKind.Canceled:
                    return Token.Equals(other.Token);
                default:
                    return true;
            }
        }

        public override bool Equals(object obj) => obj is Outcome<T> other && Equals(other);

        public override int GetHashCode() => (int)Kind;

        public override string ToString()
        {
            switch (Kind)
            {
                case OutcomeKind.Value: return "Value(" + Describe.Value(Value) + ")";
                case OutcomeKind.Threw: return "Threw(" + Describe.Exception(Exception) + ")";
                case OutcomeKind.Faulted: return "Faulted(" + Describe.Exception(Exception) + ")";
                case OutcomeKind.Canceled: return "Canceled(" + Describe.Token(Token) + ")";
                default: return "Pending";
            }
        }
    }

    /// <summary>Observes one task from the outside: when it completed and with what.</summary>
    public sealed class Probe<T>
    {
        /// <summary>How many times the completion callback ran. Anything but 0 or 1 is a bug.</summary>
        public int CompletionCount { get; private set; }

        /// <summary>True when the call had already completed by the time it returned.</summary>
        public bool CompletedSynchronously { get; private set; }

        public Outcome<T> Outcome { get; private set; } = Outcome<T>.Pending;

        public bool IsPending => Outcome.Kind == OutcomeKind.Pending;

        public bool IsCompleted => Outcome.Kind != OutcomeKind.Pending;

        public void Complete(Outcome<T> outcome, bool synchronously)
        {
            CompletionCount++;
            CompletedSynchronously = synchronously;
            Outcome = outcome;
        }
    }

    /// <summary>Equality as the suite means it: IEquatable first, element by element for sequences.</summary>
    public static class Same
    {
        public static bool Values<T>(T left, T right)
        {
            if (EqualityComparer<T>.Default.Equals(left, right)) return true;
            return Sequences(left, right);
        }

        private static bool Sequences(object left, object right)
        {
            if (left is string || right is string) return false;
            if (!(left is System.Collections.IEnumerable leftItems) || !(right is System.Collections.IEnumerable rightItems)) return false;

            var l = leftItems.GetEnumerator();
            var r = rightItems.GetEnumerator();
            while (true)
            {
                var hasLeft = l.MoveNext();
                var hasRight = r.MoveNext();
                if (hasLeft != hasRight) return false;
                if (!hasLeft) return true;
                if (!Equals(l.Current, r.Current) && !Sequences(l.Current, r.Current)) return false;
            }
        }
    }
}
