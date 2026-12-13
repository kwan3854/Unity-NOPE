using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace Coexistence.Tests.MemoryPack
{
    /// <summary>
    /// Measures and prints the exact struct size (<see cref="Unsafe.SizeOf{T}"/>) and field offsets
    /// (<see cref="Unsafe.ByteOffset{T}"/>) of unmanaged <see cref="Result{T, E}"/> and <see cref="Maybe{T}"/>
    /// instantiations across .NET 8, .NET 9, Unity Mono, and Unity IL2CPP.
    /// </summary>
    public sealed class MemoryPackLayoutProbeTests
    {
        [Test]
        public void MeasureUnmanagedStructLayouts()
        {
            var runtime = DescribeRuntime();
            Log("[MemoryPackLayout] Runtime: " + runtime);

            var rIntEnum = MeasureResult(
                "Result<int, SampleErrorCode>",
                0x11223344,
                SampleErrorCode.Sentinel);
            var rLongByte = MeasureResult(
                "Result<long, byte>",
                0x0102030405060708L,
                (byte)0x5A);
            var mInt = MeasureMaybe("Maybe<int>", 0x11223344);
            var mByte = MeasureMaybe("Maybe<byte>", (byte)0x5A);

            // Enforce the documented 64-bit layout table on every runtime (.NET 8, .NET 9, Unity Mono, Unity IL2CPP).
            Assert.That(rIntEnum.Size, Is.EqualTo(12), "Result<int, SampleErrorCode> SizeOf");
            Assert.That(rIntEnum.ValueOffset, Is.EqualTo(0), "Result<int, SampleErrorCode> _value offset");
            Assert.That(rIntEnum.IsSuccessOffset, Is.EqualTo(4), "Result<int, SampleErrorCode> IsSuccess offset");
            Assert.That(rIntEnum.ErrorOffset, Is.EqualTo(8), "Result<int, SampleErrorCode> _error offset");

            Assert.That(rLongByte.Size, Is.EqualTo(16), "Result<long, byte> SizeOf");
            Assert.That(rLongByte.ValueOffset, Is.EqualTo(0), "Result<long, byte> _value offset");
            Assert.That(rLongByte.IsSuccessOffset, Is.EqualTo(8), "Result<long, byte> IsSuccess offset");
            Assert.That(rLongByte.ErrorOffset, Is.EqualTo(9), "Result<long, byte> _error offset");

            Assert.That(mInt.Size, Is.EqualTo(8), "Maybe<int> SizeOf");
            Assert.That(mInt.HasValueOffset, Is.EqualTo(0), "Maybe<int> _hasValue offset");
            Assert.That(mInt.ValueOffset, Is.EqualTo(4), "Maybe<int> _value offset");

            Assert.That(mByte.Size, Is.EqualTo(2), "Maybe<byte> SizeOf");
            Assert.That(mByte.HasValueOffset, Is.EqualTo(0), "Maybe<byte> _hasValue offset");
            Assert.That(mByte.ValueOffset, Is.EqualTo(1), "Maybe<byte> _value offset");
        }

        private static ResultLayout MeasureResult<T, TError>(string name, T valueSentinel, TError errorSentinel)
            where T : unmanaged
            where TError : unmanaged
        {
            var size = Unsafe.SizeOf<Result<T, TError>>();
            var defBytes = ToRawBytes(default(Result<T, TError>));
            var okZeroBytes = ToRawBytes(Result<T, TError>.Success(default));
            var okValBytes = ToRawBytes(Result<T, TError>.Success(valueSentinel));
            var errBytes = ToRawBytes(Result<T, TError>.Failure(errorSentinel));

            var isSuccessOffset = FindFirstDifferenceOffset(defBytes, okZeroBytes);
            var valueOffset = FindFirstDifferenceOffset(okZeroBytes, okValBytes);
            var errorOffset = FindFirstDifferenceOffset(defBytes, errBytes);

            Log(string.Concat(
                "[MemoryPackLayout] ", name,
                ": SizeOf=", size.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ", _value@", valueOffset.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ", IsSuccess@", isSuccessOffset.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ", _error@", errorOffset.ToString(System.Globalization.CultureInfo.InvariantCulture),
                " | ok=", BitConverter.ToString(okValBytes),
                " | err=", BitConverter.ToString(errBytes)));

            return new ResultLayout(size, valueOffset, isSuccessOffset, errorOffset);
        }

        private static MaybeLayout MeasureMaybe<T>(string name, T valueSentinel)
            where T : unmanaged
        {
            var size = Unsafe.SizeOf<Maybe<T>>();
            var noneBytes = ToRawBytes(Maybe<T>.None);
            var someZeroBytes = ToRawBytes(Maybe<T>.From(default));
            var someValBytes = ToRawBytes(Maybe<T>.From(valueSentinel));

            var hasValueOffset = FindFirstDifferenceOffset(noneBytes, someZeroBytes);
            var valueOffset = FindFirstDifferenceOffset(someZeroBytes, someValBytes);

            Log(string.Concat(
                "[MemoryPackLayout] ", name,
                ": SizeOf=", size.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ", _hasValue@", hasValueOffset.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ", _value@", valueOffset.ToString(System.Globalization.CultureInfo.InvariantCulture),
                " | some=", BitConverter.ToString(someValBytes),
                " | none=", BitConverter.ToString(noneBytes)));

            return new MaybeLayout(size, hasValueOffset, valueOffset);
        }

        private static byte[] ToRawBytes<T>(T value)
            where T : unmanaged
        {
            var bytes = new byte[Unsafe.SizeOf<T>()];
            Unsafe.WriteUnaligned(ref bytes[0], value);
            return bytes;
        }

        private static long FindFirstDifferenceOffset(byte[] baseline, byte[] mutated)
        {
            for (var i = 0; i < baseline.Length; i++)
            {
                if (baseline[i] != mutated[i])
                {
                    return (long)Unsafe.ByteOffset(ref baseline[0], ref baseline[i]);
                }
            }

            return -1;
        }

        private static string DescribeRuntime()
        {
#if ENABLE_IL2CPP
            var backend = "Unity-IL2CPP";
#elif ENABLE_MONO
            var backend = "Unity-Mono";
#elif UNITY_5_3_OR_NEWER
            var backend = "Unity-Other";
#else
            var backend = "DotNet";
#endif
            return backend + " | " + RuntimeInformation.FrameworkDescription + " | " + RuntimeInformation.ProcessArchitecture;
        }

        private static void Log(string line)
        {
            TestContext.Out.WriteLine(line);
#if UNITY_5_3_OR_NEWER
            UnityEngine.Debug.Log(line);
#endif
        }

        private readonly struct ResultLayout
        {
            public readonly int Size;
            public readonly long ValueOffset;
            public readonly long IsSuccessOffset;
            public readonly long ErrorOffset;

            public ResultLayout(int size, long valueOffset, long isSuccessOffset, long errorOffset)
            {
                Size = size;
                ValueOffset = valueOffset;
                IsSuccessOffset = isSuccessOffset;
                ErrorOffset = errorOffset;
            }
        }

        private readonly struct MaybeLayout
        {
            public readonly int Size;
            public readonly long HasValueOffset;
            public readonly long ValueOffset;

            public MaybeLayout(int size, long hasValueOffset, long valueOffset)
            {
                Size = size;
                HasValueOffset = hasValueOffset;
                ValueOffset = valueOffset;
            }
        }
    }
}
