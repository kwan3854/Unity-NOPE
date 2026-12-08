using System;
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
        /// Without compiler optimizations every async method allocates, so a zero-allocation test of
        /// asynchronous code is inconclusive there and names the issue that tracks the missing runner option.
        /// </summary>
        [Test]
        public void RequireOptimizedCode_IsInconclusiveExactlyWhenTheCodeIsNotOptimized()
        {
            InconclusiveException inconclusive = null;
            try
            {
                AllocAssert.RequireOptimizedCode(75);
            }
            catch (InconclusiveException e)
            {
                inconclusive = e;
            }

            Assert.AreEqual(AllocAssert.OptimizedCode, inconclusive == null);
            if (inconclusive != null)
            {
                Assert.AreEqual(
                    "C# was compiled without optimizations, so every async method allocates its state machine "
                    + "and this assertion cannot be checked here (#75).",
                    inconclusive.Message);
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
