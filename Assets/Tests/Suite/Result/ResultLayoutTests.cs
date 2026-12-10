using System;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
#if UNITY_5_3_OR_NEWER
using Unity.Collections.LowLevel.Unsafe;
#endif

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// The in-memory layout of Result&lt;T, E&gt; (#98, findings P-1 and P-2 of docs/design/01-runtime-performance.md).
    /// The fields are declared value, state, error, so the state packs next to a small value on Mono and IL2CPP, and
    /// the package's own methods read the fields directly. These tests run every shape whose layout the order changes
    /// through the factories, the conversions and the combinators, with payloads that are not default values, so a
    /// field read in the wrong state, or a payload that lands in the wrong field, shows. The size itself is asserted
    /// where a runtime lays the struct out by declaration order (Unity's Mono and IL2CPP).
    /// </summary>
    public sealed class ResultLayoutTests
    {
        private const string ValueMessage = "Attempted to access Value of a failed Result.";
        private const string ErrorMessage = "Attempted to access Error of a successful Result.";

        private enum Code
        {
            None = 0,
            NotFound = 7,
            Blocked = 9,
        }

        /// <summary>A 48-byte payload, the shape of the benchmark's S3: every field set, so a partial copy shows.</summary>
        private struct Hit : IEquatable<Hit>
        {
            public long A;
            public long B;
            public long C;
            public long D;
            public long E;
            public long F;

            public static Hit Of(long seed)
            {
                return new Hit { A = seed, B = seed + 1, C = seed + 2, D = seed + 3, E = seed + 4, F = seed + 5 };
            }

            public bool Equals(Hit other)
            {
                return A == other.A && B == other.B && C == other.C && D == other.D && E == other.E && F == other.F;
            }

            public override bool Equals(object obj) => obj is Hit other && Equals(other);

            public override int GetHashCode() => unchecked((int)(A ^ B ^ C ^ D ^ E ^ F));
        }

        private sealed class Name
        {
            public readonly string Text;

            public Name(string text)
            {
                Text = text;
            }
        }

        private static string Thrown<T>(Func<T> read)
        {
            try
            {
                read();
                return "no exception";
            }
            catch (Exception e)
            {
                return e.GetType().FullName + ": " + e.Message;
            }
        }

        /// <summary>
        /// One shape: a success with <paramref name="value"/> and a failure with <paramref name="error"/>, built every
        /// way the package builds them, read every way it reads them. T and E are different types, so both implicit
        /// conversions compile.
        /// </summary>
        private static void AssertShape<T, E>(T value, E error, T otherValue, E otherError, string shape)
        {
            Result<T, E> fromValue = value;
            Result<T, E> fromError = error;
            var successes = new[] { Result<T, E>.Success(value), fromValue };
            var failures = new[] { Result<T, E>.Failure(error), fromError };

            foreach (var ok in successes)
            {
                Assert.That(ok.IsSuccess, Is.True, shape + ": IsSuccess");
                Assert.That(ok.IsFailure, Is.False, shape + ": IsFailure");
                Assert.That(ok.Value, Is.EqualTo(value), shape + ": Value");
                Assert.That(Thrown(() => ok.Error), Is.EqualTo("System.InvalidOperationException: " + ErrorMessage), shape + ": Error of a success");
                Assert.That(ok.TryGetValue(out var read), Is.True, shape + ": TryGetValue");
                Assert.That(read, Is.EqualTo(value), shape + ": TryGetValue's value");
                Assert.That(ok.TryGetError(out var noError), Is.False, shape + ": TryGetError of a success");
                Assert.That(noError, Is.EqualTo(default(E)), shape + ": TryGetError's default");
                Assert.That(ok.Map(v => v).Value, Is.EqualTo(value), shape + ": Map");
                Assert.That(ok.Map(_ => otherValue).Value, Is.EqualTo(otherValue), shape + ": Map to another value");
                Assert.That(ok.Bind(v => Result<T, E>.Success(v)).Value, Is.EqualTo(value), shape + ": Bind");
                Assert.That(ok.Bind(_ => Result<T, E>.Failure(otherError)).Error, Is.EqualTo(otherError), shape + ": Bind to a failure");
                Assert.That(ok.Ensure(_ => true, otherError), Is.EqualTo(ok), shape + ": Ensure that holds");
                Assert.That(ok.Ensure(_ => false, otherError).Error, Is.EqualTo(otherError), shape + ": Ensure that fails");
                Assert.That(ok.MapError(e => otherError).Value, Is.EqualTo(value), shape + ": MapError of a success");
                Assert.That(ok.OrElse(() => Result<T, E>.Success(otherValue)).Value, Is.EqualTo(value), shape + ": OrElse of a success");
                Assert.That(ok.Match(v => v, _ => otherValue), Is.EqualTo(value), shape + ": Match");
                var tapped = default(T);
                Assert.That(ok.Tap(v => tapped = v), Is.EqualTo(ok), shape + ": Tap returns the receiver");
                Assert.That(tapped, Is.EqualTo(value), shape + ": Tap's argument");
                Assert.That(ok.Equals(Result<T, E>.Success(value)), Is.True, shape + ": Equals");
                Assert.That(ok.GetHashCode(), Is.EqualTo(value.GetHashCode()), shape + ": GetHashCode");
            }

            foreach (var err in failures)
            {
                Assert.That(err.IsSuccess, Is.False, shape + ": IsSuccess of a failure");
                Assert.That(err.IsFailure, Is.True, shape + ": IsFailure of a failure");
                Assert.That(err.Error, Is.EqualTo(error), shape + ": Error");
                Assert.That(Thrown(() => err.Value), Is.EqualTo("System.InvalidOperationException: " + ValueMessage), shape + ": Value of a failure");
                Assert.That(err.TryGetError(out var read), Is.True, shape + ": TryGetError");
                Assert.That(read, Is.EqualTo(error), shape + ": TryGetError's error");
                Assert.That(err.TryGetValue(out var noValue), Is.False, shape + ": TryGetValue of a failure");
                Assert.That(noValue, Is.EqualTo(default(T)), shape + ": TryGetValue's default");
                Assert.That(err.Map(_ => otherValue).Error, Is.EqualTo(error), shape + ": Map of a failure");
                Assert.That(err.Bind(_ => Result<T, E>.Success(otherValue)).Error, Is.EqualTo(error), shape + ": Bind of a failure");
                Assert.That(err.Ensure(_ => false, otherError).Error, Is.EqualTo(error), shape + ": Ensure of a failure");
                Assert.That(err.MapError(e => e).Error, Is.EqualTo(error), shape + ": MapError");
                Assert.That(err.MapError(_ => otherError).Error, Is.EqualTo(otherError), shape + ": MapError to another error");
                Assert.That(err.OrElse(() => Result<T, E>.Success(otherValue)).Value, Is.EqualTo(otherValue), shape + ": OrElse");
                Assert.That(err.Match(_ => otherError, e => e), Is.EqualTo(error), shape + ": Match");
                Assert.That(err.Tap(_ => Assert.Fail(shape + ": Tap ran on a failure")), Is.EqualTo(err), shape + ": Tap of a failure");
                Assert.That(err.Equals(Result<T, E>.Failure(error)), Is.True, shape + ": Equals");
                Assert.That(err.Equals(Result<T, E>.Success(value)), Is.False, shape + ": a failure does not equal a success");
                Assert.That(err.GetHashCode(), Is.EqualTo(error.GetHashCode()), shape + ": GetHashCode");
            }

            var byDefault = default(Result<T, E>);
            Assert.That(byDefault.IsFailure, Is.True, shape + ": default is a failure");
            Assert.That(byDefault.Error, Is.EqualTo(default(E)), shape + ": default's error");
            Assert.That(byDefault.Equals(Result<T, E>.Failure(default)), Is.True, shape + ": default equals Failure(default)");

            Assert.That(Result.CombineValues(Result<T, E>.Success(value), Result<T, E>.Success(otherValue)).Value,
                Is.EqualTo((value, otherValue)), shape + ": CombineValues");
            Assert.That(Result.CombineValues(Result<T, E>.Success(value), Result<T, E>.Failure(error), Result<T, E>.Failure(otherError)).Error,
                Is.EqualTo(error), shape + ": CombineValues, the first failure");
        }

        [Test]
        public void Result_ShapesWhoseLayoutTheFieldOrderChanges_KeepStateAndPayload()
        {
            AssertShape(42, "e1", 43, "e2", "Result<int, string>");
            AssertShape(true, "e1", false, "e2", "Result<bool, string>");
            AssertShape((byte)200, 70000, (byte)201, 70001, "Result<byte, int>");
            AssertShape(long.MaxValue, (byte)250, long.MinValue, (byte)251, "Result<long, byte>");
            AssertShape(Hit.Of(11), Code.Blocked, Hit.Of(101), Code.NotFound, "Result<48-byte struct, enum>");
            AssertShape("v1", Code.NotFound, "v2", Code.Blocked, "Result<string, enum>");
            AssertShape(7, Hit.Of(21), 8, Hit.Of(31), "Result<int, 48-byte struct>");
        }

        [Test]
        public void Result_UnitShape_KeepsStateAndPayload()
        {
            var ok = Result<Unit, string>.Success(Unit.Value);
            var err = Result<Unit, string>.Failure("e1");

            Assert.That(ok.IsSuccess, Is.True);
            Assert.That(ok.Value, Is.EqualTo(Unit.Value));
            Assert.That(err.IsFailure, Is.True);
            Assert.That(err.Error, Is.EqualTo("e1"));
            Assert.That(ok.Map(_ => 5).Value, Is.EqualTo(5));
            Assert.That(err.Map(_ => 5).Error, Is.EqualTo("e1"));
            Assert.That(err.MapError(e => e + "!").Error, Is.EqualTo("e1!"));
            Assert.That(Thrown(() => err.Value), Is.EqualTo("System.InvalidOperationException: " + ValueMessage));
            Assert.That(Thrown(() => ok.Error), Is.EqualTo("System.InvalidOperationException: " + ErrorMessage));
        }

        [Test]
        public void Maybe_LargeStructAndReferencePayloads_KeepStateAndPayload()
        {
            var hit = Hit.Of(41);
            var some = Maybe<Hit>.From(hit);
            Maybe<Hit> implicitSome = hit;
            var name = new Name("n1");

            Assert.That(some.HasValue, Is.True);
            Assert.That(some.Value, Is.EqualTo(hit));
            Assert.That(implicitSome.Value, Is.EqualTo(hit));
            Assert.That(some.Map(h => h.F).Value, Is.EqualTo(hit.F));
            Assert.That(some.Where(h => h.A == 41).Value, Is.EqualTo(hit));
            Assert.That(some.Where(_ => false).HasNoValue, Is.True);
            Assert.That(some.Bind(h => Maybe<long>.From(h.C)).Value, Is.EqualTo(hit.C));
            Assert.That(some.GetValueOrDefault(Hit.Of(1)), Is.EqualTo(hit));
            Assert.That(some.Match(h => h.E, () => -1L), Is.EqualTo(hit.E));
            Assert.That(some.ToResult(Code.NotFound).Value, Is.EqualTo(hit));
            Assert.That(some.TryGetValue(out var read), Is.True);
            Assert.That(read, Is.EqualTo(hit));

            var none = Maybe<Hit>.None;
            Assert.That(none.HasNoValue, Is.True);
            Assert.That(none.GetValueOrDefault(Hit.Of(1)), Is.EqualTo(Hit.Of(1)));
            Assert.That(none.ToResult(Code.NotFound).Error, Is.EqualTo(Code.NotFound));
            Assert.That(Thrown(() => none.Value), Is.EqualTo("System.InvalidOperationException: No value in Maybe."));
            Assert.That(default(Maybe<Hit>).Equals(none), Is.True);

            Assert.That(Maybe<Name>.From(name).Value, Is.SameAs(name));
            Assert.That(Maybe<Name>.From(name).Map(n => n.Text).Value, Is.EqualTo("n1"));
            Assert.That(Maybe<Name>.From(null).HasNoValue, Is.True);
        }

#if UNITY_5_3_OR_NEWER
        [Test]
        [Category("UnityOnly")]
        public void Result_Size_IsTheSizeOfItsFieldsInDeclarationOrder_ValueStateError()
        {
            // Mono and IL2CPP lay a struct out in declaration order; CoreCLR (the Unity 7 player) reorders a struct with
            // references, and gets the same sizes. Value, state, error: the bool fills the padding after a small value.
            Assert.That(UnsafeUtility.SizeOf<Result<int, string>>(), Is.EqualTo(16), "Result<int, string> (24 with the bool last)");
            Assert.That(UnsafeUtility.SizeOf<Result<bool, string>>(), Is.EqualTo(16), "Result<bool, string> (24 with the bool last)");
            Assert.That(UnsafeUtility.SizeOf<Result<Unit, string>>(), Is.EqualTo(16), "Result<Unit, string> (24 with the bool last)");
            Assert.That(UnsafeUtility.SizeOf<Result<byte, int>>(), Is.EqualTo(8), "Result<byte, int> (12 with the bool last)");

            // No shape the audit measured grows.
            Assert.That(UnsafeUtility.SizeOf<Result<int, Code>>(), Is.EqualTo(12), "Result<int, enum>");
            Assert.That(UnsafeUtility.SizeOf<Result<Name, Code>>(), Is.EqualTo(16), "Result<class, enum>");
            Assert.That(UnsafeUtility.SizeOf<Result<Name, string>>(), Is.EqualTo(24), "Result<class, string>");
            Assert.That(UnsafeUtility.SizeOf<Result<Hit, Code>>(), Is.EqualTo(56), "Result<48-byte struct, enum>");
        }
#endif
    }
}
