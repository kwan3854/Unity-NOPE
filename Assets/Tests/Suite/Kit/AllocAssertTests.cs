using System;
using System.Threading;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    /// <summary>
    /// The allocation assertion must fail where it should. It runs on every runtime: where the
    /// runtime cannot record allocations, these tests fail instead of every allocation test passing.
    /// </summary>
    public sealed class AllocAssertTests
    {
        private static object _sink;
        private static int _counter;

        [Test]
        public void Allocates_SeesAnAllocation()
        {
            AllocAssert.Allocates(() => _sink = new object(), "new object()");
            AllocAssert.Allocates(() => _sink = new byte[64], "new byte[64]");
            AllocAssert.EnsureMeasurementWorks();
        }

        [Test]
        public void Allocates_Fails_WhenNothingIsAllocated()
        {
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Allocates(() => _counter++, "the counter"));

            Assert.AreEqual("the counter was expected to allocate, but no allocation was recorded", e.Message);
        }

        [Test]
        public void Zero_Passes_WhenNothingIsAllocated()
        {
            AllocAssert.Zero(() => _counter++, "the counter");
        }

        [Test]
        public void Zero_Fails_WhenSomethingIsAllocated()
        {
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Zero(() => _sink = new object(), "new object()"));

            Assert.AreEqual("new object() allocated managed memory", e.Message);
        }

        [Test]
        public void TheDelegateIsWarmedUp_SoOneTimeCostsDoNotCount()
        {
            object cache = null;

            AllocAssert.Zero(() => cache = cache ?? new object(), "a value that is created once");

            Assert.IsNotNull(cache);
        }

        /// <summary>
        /// An allocation assertion is about the calling thread. .NET counts per thread. Unity's recorder is
        /// filtered to the thread, but next to a thread that allocates it sometimes counts one of that thread's
        /// samples, so AllocAssert repeats a measurement that has fewer samples than calls. The other thread
        /// here allocates until the assertions are done; nothing waits for it.
        /// </summary>
        [Test]
        public void Zero_IsNotDisturbedByAnotherThreadThatAllocates()
        {
            var stop = 0;
            var other = new Thread(() =>
            {
                object keep = null;
                while (Volatile.Read(ref stop) == 0) keep = new byte[48];
                GC.KeepAlive(keep);
            });
            other.IsBackground = true;
            other.Start();
            try
            {
                for (var i = 0; i < 100; i++)
                {
                    AllocAssert.Zero(() => _counter++, "the counter, next to a thread that allocates");
                }

                Assert.IsFalse(AllocAssert.Measured(() => _counter++).Allocated);
                AllocAssert.Allocates(() => _sink = new object(), "new object()");
                Assert.IsTrue(AllocAssert.Measured(() => _sink = new object()).Allocated);
            }
            finally
            {
                Volatile.Write(ref stop, 1);
                other.Join();
            }
        }

        [Test]
        public void Bytes_PassesOnZero_WhenNothingIsAllocated()
        {
            AllocAssert.Bytes(0, () => _counter++, "the counter");
        }

        [Test]
        public void Bytes_Fails_WhenLessIsAllocatedThanExpected()
        {
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(24, () => _counter++, "the counter"));

            Assert.AreEqual("the counter allocated 0 B per call, expected 24 B per call", e.Message);
        }

        [Test]
        public void Bytes_Fails_WhenMoreIsAllocatedThanExpected()
        {
            var e = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(0, () => _sink = new object(), "new object()"));

            StringAssert.StartsWith("new object() allocated ", e.Message);
            StringAssert.EndsWith(", expected 0 B per call", e.Message);
            StringAssert.DoesNotContain("allocated 0 B", e.Message);
        }

        [Test]
        public void Bytes_WarmsTheDelegateUp()
        {
            byte[] cache = null;

            AllocAssert.Bytes(0, () => cache = cache ?? new byte[4096], "a value that is created once");

            Assert.IsNotNull(cache);
        }

        [Test]
        public void Measured_ReportsNoAllocation_WhenNothingIsAllocated()
        {
            var measured = AllocAssert.Measured(() => _counter++);

            Assert.IsFalse(measured.Allocated);
            Assert.AreEqual(64, measured.Calls);
            Assert.AreEqual(AllocAssert.CountsBytes ? 0 : -1, measured.TotalBytes);
        }

        [Test]
        public void Measured_ReportsAnAllocation_WithItsBytesWhereTheRuntimeCountsThem()
        {
            var measured = AllocAssert.Measured(() => _sink = new object());

            Assert.IsTrue(measured.Allocated);
            Assert.AreEqual(64, measured.Calls);
            Assert.AreEqual(AllocAssert.CountsBytes, measured.TotalBytes > 0, measured.ToString());
            Assert.AreEqual(AllocAssert.CountsBytes, measured.HasBytes);
        }

        [Test]
        public void Measurement_WithBytes_PrintsThemPerCall()
        {
            var nothing = new AllocMeasurement(false, 0, 64);
            var even = new AllocMeasurement(true, 64 * 104, 64);
            var large = new AllocMeasurement(true, 64 * 1234567, 64);

            Assert.IsTrue(nothing.HasBytes);
            Assert.AreEqual(0, nothing.BytesPerCall);
            Assert.AreEqual("0 B per call", nothing.ToString());
            Assert.IsTrue(even.HasBytes);
            Assert.AreEqual(64 * 104, even.TotalBytes);
            Assert.AreEqual(104, even.BytesPerCall);
            Assert.AreEqual("104 B per call", even.ToString());
            Assert.AreEqual("1234567 B per call", large.ToString());
        }

        [Test]
        public void Measurement_WithBytesThatAreNotTheSameInEveryCall_PrintsTheTotal()
        {
            var uneven = new AllocMeasurement(true, 100, 64);
            var oneByteShort = new AllocMeasurement(true, 64 * 104 - 1, 64);

            Assert.IsTrue(uneven.HasBytes);
            Assert.AreEqual(-1, uneven.BytesPerCall);
            Assert.AreEqual("100 B in 64 calls", uneven.ToString());
            Assert.AreEqual(-1, oneByteShort.BytesPerCall);
            Assert.AreEqual("6655 B in 64 calls", oneByteShort.ToString());
        }

        [Test]
        public void Measurement_WithoutBytes_SaysWhetherSomethingWasAllocated()
        {
            var allocated = new AllocMeasurement(true, -1, 64);
            var nothing = new AllocMeasurement(false, -1, 64);

            Assert.IsFalse(allocated.HasBytes);
            Assert.IsTrue(allocated.Allocated);
            Assert.AreEqual(-1, allocated.BytesPerCall);
            Assert.AreEqual("allocations (bytes not counted)", allocated.ToString());
            Assert.IsFalse(nothing.HasBytes);
            Assert.IsFalse(nothing.Allocated);
            Assert.AreEqual(-1, nothing.BytesPerCall);
            Assert.AreEqual("no allocation", nothing.ToString());
        }

        /// <summary>
        /// Without compiler optimizations every async method allocates, so a zero-allocation test of
        /// asynchronous code is skipped there and names the issue that tracks the missing runner option.
        /// </summary>
        [Test]
        public void RequireOptimizedCode_SkipsExactlyWhenTheCodeIsNotOptimized()
        {
            IgnoreException skipped = null;
            try
            {
                AllocAssert.RequireOptimizedCode(75);
            }
            catch (IgnoreException e)
            {
                skipped = e;
            }

            Assert.AreEqual(AllocAssert.OptimizedCode, skipped == null);
            if (skipped != null)
            {
                Assert.AreEqual(
                    "C# was compiled without optimizations, so every async method allocates its state machine "
                    + "and this assertion cannot be checked here (#75).",
                    skipped.Message);
            }
        }

#if !UNITY_5_3_OR_NEWER
        [Test]
        [Category("DotnetOnly")]
        public void BytesPerCall_IsExactOnDotNet()
        {
            Assert.AreEqual(0, AllocAssert.BytesPerCall(() => _counter++));
            Assert.AreEqual(IntPtr.Size * 3, AllocAssert.BytesPerCall(() => _sink = new object()), "an object without fields: header, method table, padding");
            Assert.AreEqual(2 * IntPtr.Size * 3, AllocAssert.BytesPerCall(() =>
            {
                _sink = new object();
                _sink = new object();
            }));
        }

        [Test]
        [Category("DotnetOnly")]
        public void BytesPerCall_WarmsTheDelegateUp()
        {
            byte[] cache = null;

            Assert.AreEqual(0, AllocAssert.BytesPerCall(() => cache = cache ?? new byte[4096]), "a value that is created once");
        }

        [Test]
        [Category("DotnetOnly")]
        public void CountsBytes_IsTrueOnDotNet()
        {
            Assert.IsTrue(AllocAssert.CountsBytes);
        }

        [Test]
        [Category("DotnetOnly")]
        public void Bytes_IsExactToTheByteOnDotNet()
        {
            var size = IntPtr.Size * 3;

            AllocAssert.Bytes(size, () => _sink = new object(), "new object()");
            var oneMore = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(size + 1, () => _sink = new object(), "new object()"));
            var oneLess = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(size - 1, () => _sink = new object(), "new object()"));

            Assert.AreEqual("new object() allocated 24 B per call, expected 25 B per call", oneMore.Message);
            Assert.AreEqual("new object() allocated 24 B per call, expected 23 B per call", oneLess.Message);
        }

        /// <summary>One allocation in the 64 measured calls (the 16 warm-up calls come first): no whole number per call fits.</summary>
        [Test]
        [Category("DotnetOnly")]
        public void Bytes_Fails_WhenOnlySomeCallsAllocate()
        {
            var calls = 0;
            Action sometimes = () =>
            {
                if (++calls == 40) _sink = new object();
            };

            var e = Assert.Throws<AssertionException>(() => AllocAssert.Bytes(0, sometimes, "one call in 64"));

            Assert.AreEqual("one call in 64 allocated 24 B in 64 calls, expected 0 B per call", e.Message);
        }

        /// <summary>Sixteen warm-up calls, then the 64 measured ones: the 17th call to the 80th, and no 81st.</summary>
        [Test]
        [Category("DotnetOnly")]
        public void Measured_CoversTheSixtyFourCallsAfterTheWarmUp()
        {
            Assert.IsFalse(AllocatesInCall(16), "the last warm-up call");
            Assert.IsTrue(AllocatesInCall(17), "the first measured call");
            Assert.IsTrue(AllocatesInCall(80), "the last measured call");
            Assert.IsFalse(AllocatesInCall(81), "a call that is never made");
        }

        private static bool AllocatesInCall(int number)
        {
            var calls = 0;
            return AllocAssert.Measured(() =>
            {
                if (++calls == number) _sink = new object();
            }).Allocated;
        }

        [Test]
        [Category("DotnetOnly")]
        public void Measured_IsExactOnDotNet()
        {
            var nothing = AllocAssert.Measured(() => _counter++);
            var anObject = AllocAssert.Measured(() => _sink = new object());

            Assert.AreEqual(0, nothing.TotalBytes);
            Assert.AreEqual("0 B per call", nothing.ToString());
            Assert.AreEqual(64 * 24, anObject.TotalBytes);
            Assert.AreEqual(24, anObject.BytesPerCall);
            Assert.AreEqual("24 B per call", anObject.ToString());
        }

        /// <summary>
        /// OptimizedCode measures what the compiler did; the assembly says what it was told. On .NET
        /// the two must agree (Release: optimized, Debug: not).
        /// </summary>
        [Test]
        [Category("DotnetOnly")]
        public void OptimizedCode_AgreesWithTheCompilerOptionsOfTheKit()
        {
            var debuggable = (System.Diagnostics.DebuggableAttribute)Attribute.GetCustomAttribute(
                typeof(AllocAssert).Assembly, typeof(System.Diagnostics.DebuggableAttribute));
            var optimized = debuggable == null || !debuggable.IsJITOptimizerDisabled;

            Assert.AreEqual(optimized, AllocAssert.OptimizedCode);
        }
#endif
    }
}
