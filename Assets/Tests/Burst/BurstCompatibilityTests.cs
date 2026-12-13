// Verifies that Result<T, E> and Maybe<T> with unmanaged type arguments compile and execute under
// Unity Burst (issue #93; docs/design/positioning.md sections 4.7 and 6.3).
//
// Each job uses [BurstCompile(CompileSynchronously = true)] and calls a [BurstDiscard] probe.
// Burst strips [BurstDiscard] calls from native code, so RanManaged[0] == 0 proves the Burst-compiled
// path actually executed; a managed fallback leaves RanManaged[0] == 1 and fails the test.
//
// Delegate-taking operators (Map, Bind, Ensure, etc.) are intentionally absent from this assembly:
// Burst rejects delegates with BC1016, and a single BC1016 in an assembly forces Burst to fall back
// to managed code for every entry point in that assembly (and fails AOT player builds).
//
// NOPE.Tests.Burst.asmdef references UniTask solely because MaybeUtilExtensions.GetValueOrDefault
// declares a UniTask<Maybe<T>> overload under NOPE_UNITASK; without the reference, C# overload
// resolution on GetValueOrDefault fails with CS0012 (the same reason NOPE.Tests.EditMode.asmdef
// references UniTask).
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace NOPE.Tests.Burst
{
    public enum BurstError
    {
        None = 0,
        NotFound = 1,
        OutOfRange = 2,
    }

    public struct BurstErrorInfo
    {
        public int Code;
        public float Severity;
    }

    internal static class BurstProbe
    {
        [BurstDiscard]
        internal static void MarkManaged(ref int ranManaged)
        {
            ranManaged = 1;
        }
    }

    [TestFixture]
    [Category("UnityOnly")]
    public sealed class BurstCompatibilityTests
    {
        [Test]
        public void BurstDiscardProbe_MarksManagedExecution_OutsideBurst()
        {
            using var ranManaged = new NativeArray<int>(1, Allocator.TempJob);
            var job = new ManagedProbeJob { RanManaged = ranManaged };
            job.Run();
            Assert.That(ranManaged[0], Is.EqualTo(1),
                "A non-Burst job must keep [BurstDiscard] and mark RanManaged[0] == 1, so a managed fallback cannot pass silently.");
        }

        [Test]
        public void ResultIntEnum_ConstructBranchAndRead_CompilesAndRunsUnderBurst()
        {
            AssertBurstEnabled();

            Assert.That(RunResultIntEnumBranch(41), Is.EqualTo(41));
            Assert.That(RunResultIntEnumBranch(1), Is.EqualTo(1));
            Assert.That(RunResultIntEnumBranch(0), Is.EqualTo(-(int)BurstError.NotFound));
            Assert.That(RunResultIntEnumBranch(-5), Is.EqualTo(-(int)BurstError.OutOfRange));
        }

        [Test]
        public void ResultIntEnum_TryGetValue_CompilesAndRunsUnderBurst()
        {
            AssertBurstEnabled();

            Assert.That(RunResultIntEnumTryGet(41), Is.EqualTo(41));
            Assert.That(RunResultIntEnumTryGet(0), Is.EqualTo(-(int)BurstError.NotFound));
        }

        [Test]
        public void ResultFloatStruct_ConstructBranchAndRead_CompilesAndRunsUnderBurst()
        {
            AssertBurstEnabled();

            Assert.That(RunResultFloatStructBranch(12.5f), Is.EqualTo(12.5f).Within(1e-5f));
            Assert.That(RunResultFloatStructBranch(-1.0f), Is.EqualTo(-9.5f).Within(1e-5f));
        }

        [Test]
        public void ResultFloatStruct_TryGetValue_CompilesAndRunsUnderBurst()
        {
            AssertBurstEnabled();

            Assert.That(RunResultFloatStructTryGet(6.25f), Is.EqualTo(6.25f).Within(1e-5f));
            Assert.That(RunResultFloatStructTryGet(0.0f), Is.EqualTo(-9.5f).Within(1e-5f));
        }

        [Test]
        public void MaybeInt_ConstructBranchAndRead_CompilesAndRunsUnderBurst()
        {
            AssertBurstEnabled();

            Assert.That(RunMaybeIntBranch(41), Is.EqualTo(41));
            Assert.That(RunMaybeIntBranch(1), Is.EqualTo(1));
            Assert.That(RunMaybeIntBranch(0), Is.EqualTo(-1));
        }

        [Test]
        public void MaybeInt_TryGetValue_CompilesAndRunsUnderBurst()
        {
            AssertBurstEnabled();

            Assert.That(RunMaybeIntTryGet(41), Is.EqualTo(41));
            Assert.That(RunMaybeIntTryGet(0), Is.EqualTo(-1));
        }

        [Test]
        public void ResultAndMaybe_DeconstructAndGetValueOrDefault_CompilesAndRunsUnderBurst()
        {
            AssertBurstEnabled();

            Assert.That(RunDeconstructAndDefault(41), Is.EqualTo(41));
            Assert.That(RunDeconstructAndDefault(0), Is.EqualTo(-1));
        }

        private static void AssertBurstEnabled()
        {
            Assert.That(BurstCompiler.IsEnabled, Is.True,
                "BurstCompiler.IsEnabled is false; Burst compilation must be enabled for this test.");
        }

        private static int RunResultIntEnumBranch(int input)
        {
            using var output = new NativeArray<int>(1, Allocator.TempJob);
            using var ranManaged = new NativeArray<int>(1, Allocator.TempJob);

            var job = new ResultIntEnumBranchJob
            {
                Input = input,
                Output = output,
                RanManaged = ranManaged,
            };
            job.Run();

            Assert.That(ranManaged[0], Is.EqualTo(0),
                "Result<int, BurstError> branch job fell back to managed code instead of running Burst-compiled code.");
            return output[0];
        }

        private static int RunResultIntEnumTryGet(int input)
        {
            using var output = new NativeArray<int>(1, Allocator.TempJob);
            using var ranManaged = new NativeArray<int>(1, Allocator.TempJob);

            var job = new ResultIntEnumTryGetJob
            {
                Input = input,
                Output = output,
                RanManaged = ranManaged,
            };
            job.Run();

            Assert.That(ranManaged[0], Is.EqualTo(0),
                "Result<int, BurstError> TryGetValue job fell back to managed code instead of running Burst-compiled code.");
            return output[0];
        }

        private static float RunResultFloatStructBranch(float input)
        {
            using var output = new NativeArray<float>(1, Allocator.TempJob);
            using var ranManaged = new NativeArray<int>(1, Allocator.TempJob);

            var job = new ResultFloatStructBranchJob
            {
                Input = input,
                Output = output,
                RanManaged = ranManaged,
            };
            job.Run();

            Assert.That(ranManaged[0], Is.EqualTo(0),
                "Result<float, BurstErrorInfo> branch job fell back to managed code instead of running Burst-compiled code.");
            return output[0];
        }

        private static float RunResultFloatStructTryGet(float input)
        {
            using var output = new NativeArray<float>(1, Allocator.TempJob);
            using var ranManaged = new NativeArray<int>(1, Allocator.TempJob);

            var job = new ResultFloatStructTryGetJob
            {
                Input = input,
                Output = output,
                RanManaged = ranManaged,
            };
            job.Run();

            Assert.That(ranManaged[0], Is.EqualTo(0),
                "Result<float, BurstErrorInfo> TryGetValue job fell back to managed code instead of running Burst-compiled code.");
            return output[0];
        }

        private static int RunMaybeIntBranch(int input)
        {
            using var output = new NativeArray<int>(1, Allocator.TempJob);
            using var ranManaged = new NativeArray<int>(1, Allocator.TempJob);

            var job = new MaybeIntBranchJob
            {
                Input = input,
                Output = output,
                RanManaged = ranManaged,
            };
            job.Run();

            Assert.That(ranManaged[0], Is.EqualTo(0),
                "Maybe<int> branch job fell back to managed code instead of running Burst-compiled code.");
            return output[0];
        }

        private static int RunMaybeIntTryGet(int input)
        {
            using var output = new NativeArray<int>(1, Allocator.TempJob);
            using var ranManaged = new NativeArray<int>(1, Allocator.TempJob);

            var job = new MaybeIntTryGetJob
            {
                Input = input,
                Output = output,
                RanManaged = ranManaged,
            };
            job.Run();

            Assert.That(ranManaged[0], Is.EqualTo(0),
                "Maybe<int> TryGetValue job fell back to managed code instead of running Burst-compiled code.");
            return output[0];
        }

        private static int RunDeconstructAndDefault(int input)
        {
            using var output = new NativeArray<int>(1, Allocator.TempJob);
            using var ranManaged = new NativeArray<int>(1, Allocator.TempJob);

            var job = new DeconstructAndDefaultJob
            {
                Input = input,
                Output = output,
                RanManaged = ranManaged,
            };
            job.Run();

            Assert.That(ranManaged[0], Is.EqualTo(0),
                "Deconstruct / GetValueOrDefault job fell back to managed code instead of running Burst-compiled code.");
            return output[0];
        }

        // Intentionally NOT marked [BurstCompile]: exercises the exact IJob.Run() managed path.
        private struct ManagedProbeJob : IJob
        {
            public NativeArray<int> RanManaged;

            public void Execute()
            {
                int managed = 0;
                BurstProbe.MarkManaged(ref managed);
                RanManaged[0] = managed;
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct ResultIntEnumBranchJob : IJob
        {
            public int Input;
            public NativeArray<int> Output;
            public NativeArray<int> RanManaged;

            public void Execute()
            {
                int managed = 0;
                BurstProbe.MarkManaged(ref managed);
                RanManaged[0] = managed;

                Result<int, BurstError> r;
                if (Input == 1)
                {
                    r = Input;
                }
                else if (Input > 0)
                {
                    r = Result<int, BurstError>.Success(Input);
                }
                else if (Input == 0)
                {
                    r = Result<int, BurstError>.Failure(BurstError.NotFound);
                }
                else
                {
                    r = BurstError.OutOfRange;
                }

                if (r.IsSuccess && !r.IsFailure)
                {
                    Output[0] = r.Value;
                }
                else
                {
                    Output[0] = -(int)r.Error;
                }
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct ResultIntEnumTryGetJob : IJob
        {
            public int Input;
            public NativeArray<int> Output;
            public NativeArray<int> RanManaged;

            public void Execute()
            {
                int managed = 0;
                BurstProbe.MarkManaged(ref managed);
                RanManaged[0] = managed;

                Result<int, BurstError> r = Input > 0
                    ? Result<int, BurstError>.Success(Input)
                    : Result<int, BurstError>.Failure(BurstError.NotFound);

                if (r.TryGetValue(out int value))
                {
                    Output[0] = value;
                }
                else if (r.TryGetError(out BurstError error))
                {
                    Output[0] = -(int)error;
                }
                else
                {
                    Output[0] = -999;
                }
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct ResultFloatStructBranchJob : IJob
        {
            public float Input;
            public NativeArray<float> Output;
            public NativeArray<int> RanManaged;

            public void Execute()
            {
                int managed = 0;
                BurstProbe.MarkManaged(ref managed);
                RanManaged[0] = managed;

                Result<float, BurstErrorInfo> r = Input > 0f
                    ? Result<float, BurstErrorInfo>.Success(Input)
                    : Result<float, BurstErrorInfo>.Failure(new BurstErrorInfo { Code = 7, Severity = 2.5f });

                if (r.IsSuccess && !r.IsFailure)
                {
                    Output[0] = r.Value;
                }
                else
                {
                    BurstErrorInfo err = r.Error;
                    Output[0] = -(err.Code + err.Severity);
                }
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct ResultFloatStructTryGetJob : IJob
        {
            public float Input;
            public NativeArray<float> Output;
            public NativeArray<int> RanManaged;

            public void Execute()
            {
                int managed = 0;
                BurstProbe.MarkManaged(ref managed);
                RanManaged[0] = managed;

                Result<float, BurstErrorInfo> r = Input > 0f
                    ? Result<float, BurstErrorInfo>.Success(Input)
                    : Result<float, BurstErrorInfo>.Failure(new BurstErrorInfo { Code = 7, Severity = 2.5f });

                if (r.TryGetValue(out float value))
                {
                    Output[0] = value;
                }
                else if (r.TryGetError(out BurstErrorInfo err))
                {
                    Output[0] = -(err.Code + err.Severity);
                }
                else
                {
                    Output[0] = -999f;
                }
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct MaybeIntBranchJob : IJob
        {
            public int Input;
            public NativeArray<int> Output;
            public NativeArray<int> RanManaged;

            public void Execute()
            {
                int managed = 0;
                BurstProbe.MarkManaged(ref managed);
                RanManaged[0] = managed;

                Maybe<int> m;
                if (Input == 1)
                {
                    m = Input;
                }
                else
                {
                    m = Input > 0 ? Maybe<int>.From(Input) : Maybe<int>.None;
                }
                Output[0] = m.HasValue && !m.HasNoValue ? m.Value : -1;
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct MaybeIntTryGetJob : IJob
        {
            public int Input;
            public NativeArray<int> Output;
            public NativeArray<int> RanManaged;

            public void Execute()
            {
                int managed = 0;
                BurstProbe.MarkManaged(ref managed);
                RanManaged[0] = managed;

                Maybe<int> m = Input > 0 ? Maybe<int>.From(Input) : Maybe<int>.None;
                Output[0] = m.TryGetValue(out int value) ? value : -1;
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct DeconstructAndDefaultJob : IJob
        {
            public int Input;
            public NativeArray<int> Output;
            public NativeArray<int> RanManaged;

            public void Execute()
            {
                int managed = 0;
                BurstProbe.MarkManaged(ref managed);
                RanManaged[0] = managed;

                Result<int, BurstError> r = Input > 0
                    ? Result<int, BurstError>.Success(Input)
                    : Result<int, BurstError>.Failure(BurstError.NotFound);
                var (isSuccess, rValue, rError) = r;
                int fromResult = isSuccess ? rValue : -(int)rError;
                int fromResultPattern = r is (true, var rv, _) ? rv : -1;

                Result<float, BurstErrorInfo> rf = Input > 0
                    ? Result<float, BurstErrorInfo>.Success(Input)
                    : Result<float, BurstErrorInfo>.Failure(new BurstErrorInfo { Code = 1, Severity = 0.5f });
                var (rfOk, rfVal, _) = rf;
                int fromFloatResult = rfOk ? (int)rfVal : -1;

                Maybe<int> m = Input > 0 ? Maybe<int>.From(Input) : Maybe<int>.None;
                int fromMaybePattern = m is (true, var mv) ? mv : -1;

                int fromDefaults = r.GetValueOrDefault(-1)
                    + Result<int, BurstError>.Failure(BurstError.OutOfRange).GetValueOrDefault()
                    + (int)rf.GetValueOrDefault(-1f)
                    + m.GetValueOrDefault(-1)
                    + Maybe<int>.None.GetValueOrDefault();

                // When Input > 0, all four expressions equal Input and fromDefaults == 3 * Input.
                // When Input <= 0, fromResult == -1, fromResultPattern == -1, fromFloatResult == -1,
                // fromMaybePattern == -1, and fromDefaults == -3.
                if (fromResult == fromResultPattern
                    && fromResult == fromFloatResult
                    && fromResult == fromMaybePattern
                    && fromDefaults == 3 * fromResult)
                {
                    Output[0] = fromResult;
                }
                else
                {
                    Output[0] = -999;
                }
            }
        }
    }
}
