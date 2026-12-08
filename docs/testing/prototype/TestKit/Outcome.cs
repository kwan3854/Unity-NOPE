using System;
using System.Collections.Generic;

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
        /// <summary>The returned task-like completed with an exception.</summary>
        Faulted,
        /// <summary>The returned task-like completed as canceled (OperationCanceledException).</summary>
        Canceled,
    }

    /// <summary>What a call produced: a value, an exception (thrown or carried by the task), or cancellation.</summary>
    public readonly struct Outcome<T> : IEquatable<Outcome<T>>
    {
        public readonly OutcomeKind Kind;
        public readonly T Value;
        public readonly Exception Exception;

        private Outcome(OutcomeKind kind, T value, Exception exception)
        {
            Kind = kind;
            Value = value;
            Exception = exception;
        }

        public static Outcome<T> Pending => new Outcome<T>(OutcomeKind.Pending, default, null);
        public static Outcome<T> OfValue(T value) => new Outcome<T>(OutcomeKind.Value, value, null);
        public static Outcome<T> Threw(Exception e) => new Outcome<T>(OutcomeKind.Threw, default, e);
        public static Outcome<T> Faulted(Exception e) => new Outcome<T>(OutcomeKind.Faulted, default, e);
        public static Outcome<T> Canceled(Exception e) => new Outcome<T>(OutcomeKind.Canceled, default, e);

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
        /// The same outcome as seen through an <c>async</c> method: a thrown exception becomes a faulted
        /// (or, for OperationCanceledException, canceled) task.
        /// </summary>
        public Outcome<T> AsAsync()
        {
            if (Kind != OutcomeKind.Threw) return this;
            return Exception is OperationCanceledException ? Canceled(Exception) : Faulted(Exception);
        }

        public bool Equals(Outcome<T> other)
        {
            if (Kind != other.Kind) return false;
            switch (Kind)
            {
                case OutcomeKind.Value:
                    return EqualityComparer<T>.Default.Equals(Value, other.Value);
                case OutcomeKind.Threw:
                case OutcomeKind.Faulted:
                    // The very same exception object must come out: no wrapping, no re-creation.
                    return ReferenceEquals(Exception, other.Exception);
                default:
                    // Canceled: the awaiter creates the OperationCanceledException, so there is no identity to compare.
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
                case OutcomeKind.Canceled: return "Canceled";
                default: return "Pending";
            }
        }
    }

    /// <summary>Observes one task-like from the outside: when it completed and with what.</summary>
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
}
