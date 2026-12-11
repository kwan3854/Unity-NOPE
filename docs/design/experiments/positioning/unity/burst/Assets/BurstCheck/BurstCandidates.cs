// Can NOPE's Result be used inside Burst-compiled code? Each candidate is compiled on its own by
// BurstCheckRunner (Editor), so one failure does not hide the others.
//
// Every candidate adds 1000 to its return value when it runs as managed code: MarkManaged is removed by
// Burst ([BurstDiscard]), so a result below 1000 proves that the Burst-compiled version ran.
//
// The candidate that Burst is expected to reject lives in its own assembly (BurstCheckDelegate): Burst
// compiles the entry points of an assembly together, and one error makes all of them fall back to managed.
using System.Runtime.InteropServices;
using NOPE.Runtime.Core.Result;
using Unity.Burst;

namespace PositioningBench
{
    public enum GameError
    {
        None = 0,
        NotFound = 1,
        LevelTooLow = 2,
    }

    // The delegate-free shape measured in the benchmarks (prototype, not part of NOPE).
    public interface IFunc<in T, out TResult>
    {
        TResult Invoke(T arg);
    }

    public static class StructFunctorOps
    {
        public static Result<TNew, E> MapF<T, TNew, E, TFunc>(this Result<T, E> result, TFunc selector)
            where TFunc : struct, IFunc<T, TNew>
            => result.IsSuccess
                ? Result<TNew, E>.Success(selector.Invoke(result.Value))
                : Result<TNew, E>.Failure(result.Error);
    }

    public struct AddOne : IFunc<int, int>
    {
        public int Invoke(int v) => v + 1;
    }

    [BurstCompile]
    public static class BurstCandidates
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int IntFunc(int x);

        [BurstDiscard]
        public static void MarkManaged(ref int managed) => managed = 1000;

        // 1. Construct a Result of unmanaged types, branch on it and read it. No extension methods.
        [BurstCompile(CompileSynchronously = true)]
        public static int StructOnly(int x)
        {
            Result<int, GameError> r = x > 0
                ? Result<int, GameError>.Success(x)
                : Result<int, GameError>.Failure(GameError.NotFound);
            int managed = 0;
            MarkManaged(ref managed);
            return managed + (r.IsSuccess ? r.Value : -(int)r.Error);
        }

        // 2. The same through the non-throwing accessor.
        [BurstCompile(CompileSynchronously = true)]
        public static int TryGetValue(int x)
        {
            Result<int, GameError> r = x > 0
                ? Result<int, GameError>.Success(x)
                : Result<int, GameError>.Failure(GameError.NotFound);
            int managed = 0;
            MarkManaged(ref managed);
            return managed + (r.TryGetValue(out int value) ? value : -1);
        }

        // 3. The struct-functor prototype.
        [BurstCompile(CompileSynchronously = true)]
        public static int StructFunctorMap(int x)
        {
            Result<int, GameError> r = Result<int, GameError>.Success(x);
            Result<int, GameError> mapped = r.MapF<int, int, GameError, AddOne>(new AddOne());
            int managed = 0;
            MarkManaged(ref managed);
            return managed + (mapped.IsSuccess ? mapped.Value : -1);
        }

        // 5. GetValueOrDefault (#91, an extension method of ResultExtensions), with and without the default value, on a
        //    success and on a failure.
        [BurstCompile(CompileSynchronously = true)]
        public static int ValueOrDefault(int x)
        {
            Result<int, GameError> r = x > 0
                ? Result<int, GameError>.Success(x)
                : Result<int, GameError>.Failure(GameError.NotFound);
            Result<int, GameError> failed = Result<int, GameError>.Failure(GameError.LevelTooLow);
            int managed = 0;
            MarkManaged(ref managed);
            return managed + r.GetValueOrDefault(-1) + failed.GetValueOrDefault(7) - 7 + failed.GetValueOrDefault();
        }
    }
}
