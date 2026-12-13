using System;
using System.Collections.Generic;
using System.Reflection;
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
    /// The fields are declared value, state, error, so the state packs next to a small value on Mono and IL2CPP; the
    /// state is still the backing field of the auto-property IsSuccess, with the name it had in 1.6.0. These tests
    /// run every shape whose layout the order changes through the factories, the conversions and the combinators,
    /// with payloads that are not default values, so a field read in the wrong state, or a payload that lands in the
    /// wrong field, shows. The field names are asserted by reflection; the size is asserted where a runtime lays the
    /// struct out by declaration order (Unity's Mono and IL2CPP, and on .NET a struct without references).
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
        /// way the package builds them, read every way it reads them. The method is generic, so its two implicit
        /// conversions bind once, to the operator from T and the operator from E, and both compile even when T and E
        /// are one type.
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
        public void Result_BoolPayloads_KeepTheStateApartFromThePayload()
        {
            // A bool payload next to the bool state: Success(false) is a success, Failure(true) is a failure.
            Assert.That(Result<bool, string>.Success(false).IsSuccess, Is.True, "Result<bool, string>.Success(false)");
            Assert.That(Result<bool, string>.Success(false).Value, Is.False, "Result<bool, string>.Success(false).Value");
            Assert.That(Result<bool, string>.Success(true).IsSuccess, Is.True, "Result<bool, string>.Success(true)");
            Assert.That(Result<string, bool>.Failure(true).IsSuccess, Is.False, "Result<string, bool>.Failure(true)");
            Assert.That(Result<string, bool>.Failure(true).Error, Is.True, "Result<string, bool>.Failure(true).Error");
            Assert.That(Result<string, bool>.Failure(false).IsSuccess, Is.False, "Result<string, bool>.Failure(false)");

            AssertShape(false, "e1", true, "e2", "Result<bool, string> holding false");
            AssertShape(true, "e1", false, "e2", "Result<bool, string> holding true");
            AssertShape("v1", true, "v2", false, "Result<string, bool> failing with true");
            AssertShape("v1", false, "v2", true, "Result<string, bool> failing with false");
            AssertShape(false, true, true, false, "Result<bool, bool>");
        }

        [Test]
        public void Result_SameTypeForValueAndError_KeepsStateAndPayload()
        {
            // T and E are one type. AssertShape is generic, so its implicit conversions still bind to the operator
            // from T and the operator from E; the state alone tells a success from a failure.
            AssertShape("v1", "e1", "v2", "e2", "Result<string, string>");
            AssertShape(1, 2, 3, 4, "Result<int, int>");

            var ok = Result<string, string>.Success("v1");
            var err = Result<string, string>.Failure("v1");
            Assert.That(ok.Equals(err), Is.False, "a success does not equal a failure with the same payload");
            Assert.That(ok.Match(v => "ok " + v, e => "err " + e), Is.EqualTo("ok v1"));
            Assert.That(err.Match(v => "ok " + v, e => "err " + e), Is.EqualTo("err v1"));
            Assert.That(ok.Bind(v => Result<string, string>.Failure(v + "!")).Error, Is.EqualTo("v1!"));
            Assert.That(err.OrElse(() => Result<string, string>.Success("v2")).Value, Is.EqualTo("v2"));
            Assert.That(Result.CombineValues(ok, err).Error, Is.EqualTo("v1"), "CombineValues, the failure");
        }

        [Test]
        public void Result_Fields_AreValueStateError_AndTheStateKeepsItsName()
        {
            // 1.6.0 stored the state in the backing field of the auto-property IsSuccess. A serializer that stores
            // fields by name (Odin with private fields, a reflection serializer) wrote it as <IsSuccess>k__BackingField,
            // so the state keeps that field; the compiler emits it where the property is declared, between the value
            // and the error (#98).
            var expected = new[] { "_value", "<IsSuccess>k__BackingField", "_error" };
            var types = new[] { typeof(Result<,>), typeof(Result<int, string>), typeof(Result<Hit, Code>) };
            foreach (var type in types)
            {
                var names = new List<string>();
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    names.Add(field.Name);
                }

                Assert.That(names, Is.EqualTo(expected), type.ToString());
            }
        }

        /// <summary>
        /// Where the state read of #197 is compiled. Without ENABLE_MONO and ENABLE_IL2CPP, as on CoreCLR (the .NET
        /// builds, Unity 7's ENABLE_CORECLR), Result has the internal accessor IsSuccessOf, which takes the result by
        /// value, and the synchronous Ensure, Map, Bind and Match read the state through it. Unity's Mono and IL2CPP do
        /// not compile it: their code reads IsSuccess, as 1.7.0 does. Unity before Unity 7 runs NOPE on Mono or IL2CPP
        /// only, so there one of those two defines is required: without it the accessor would be compiled, and cost Mono
        /// a copy of the result per call, with every other test still passing.
        /// </summary>
        [Test]
        public void Result_StateAccessor_ExistsExactlyWhereNeitherMonoNorIl2CppIsDefined_Issue197()
        {
#if !(ENABLE_MONO || ENABLE_IL2CPP) && UNITY_5_3_OR_NEWER && !UNITY_7000_0_OR_NEWER
            Assert.Fail("Unity before Unity 7 runs NOPE on Mono or IL2CPP, but this build defines neither ENABLE_MONO nor ENABLE_IL2CPP, so it compiles CoreCLR's state read of #197");
#endif
#if ENABLE_MONO || ENABLE_IL2CPP
            const bool expected = false;
#else
            const bool expected = true;
#endif
            var accessor = typeof(Result<,>).GetMethod("IsSuccessOf", BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(accessor != null, Is.EqualTo(expected), "Result<T, E>.IsSuccessOf");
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

            // Unit has no instance field: one byte, as an empty struct, and no room in a Result (#102).
            Assert.That(UnsafeUtility.SizeOf<Unit>(), Is.EqualTo(1), "Unit");
            Assert.That(UnsafeUtility.SizeOf<Result<Unit, int>>(), Is.EqualTo(8), "Result<Unit, int>");

            // No shape the audit measured grows.
            Assert.That(UnsafeUtility.SizeOf<Result<int, Code>>(), Is.EqualTo(12), "Result<int, enum>");
            Assert.That(UnsafeUtility.SizeOf<Result<Name, Code>>(), Is.EqualTo(16), "Result<class, enum>");
            Assert.That(UnsafeUtility.SizeOf<Result<Name, string>>(), Is.EqualTo(24), "Result<class, string>");
            Assert.That(UnsafeUtility.SizeOf<Result<Hit, Code>>(), Is.EqualTo(56), "Result<48-byte struct, enum>");
        }
#else
        [Test]
        [Category("DotnetOnly")]
        public void Result_SizeOnDotNet_PinsTheOrderValueStateError()
        {
            // CoreCLR lays out a struct without references in declaration order (one with references automatically),
            // so these shapes pin the order: with the state after the error, each one is larger.
            Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Result<byte, int>>(), Is.EqualTo(8), "Result<byte, int> (12 with the state last)");
            Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Result<short, int>>(), Is.EqualTo(8), "Result<short, int> (12 with the state last)");
            Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Result<Unit, int>>(), Is.EqualTo(8), "Result<Unit, int> (12 with the state last)");
            Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Result<byte, long>>(), Is.EqualTo(16), "Result<byte, long> (24 with the state last)");
            Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Unit>(), Is.EqualTo(1), "Unit: no instance field, one byte (#102)");

            // Shapes the order does not change: no shape grows.
            Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Result<int, short>>(), Is.EqualTo(8), "Result<int, short> (8 in either order)");
            Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Result<int, Code>>(), Is.EqualTo(12), "Result<int, enum>");
            Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Result<Hit, Code>>(), Is.EqualTo(56), "Result<48-byte struct, enum>");
            Assert.That(System.Runtime.CompilerServices.Unsafe.SizeOf<Result<int, string>>(), Is.EqualTo(16), "Result<int, string> (laid out automatically)");
        }
#endif
    }
}
