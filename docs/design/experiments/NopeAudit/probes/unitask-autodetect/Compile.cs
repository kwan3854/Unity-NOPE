// User code of a project that has UniTask installed and uses NOPE without the UniTask overloads.
// Every method compiles against the package without NOPE_UNITASK. The comments say what happens with it.
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

public static class Compile
{
    static UniTask<int> Load(int x) => UniTask.FromResult(x);

    // The lambda returns a UniTask. With the overloads, Map binds to Map(Func<T, UniTask<TNew>>): CS0029 on the assignment.
    public static void C1_Result_Map_TaskReturningLambda(Result<int, string> result)
    {
        Result<UniTask<int>, string> r = result.Map(x => Load(x));
    }

    // Same for Maybe: CS0029.
    public static void C2_Maybe_Map_TaskReturningLambda(Maybe<int> maybe)
    {
        Maybe<UniTask<int>> m = maybe.Map(x => Load(x));
    }

    // A lambda that only throws converts to Func<T, TNew> and to Func<T, UniTask<TNew>> alike: CS0121.
    public static void C3_Map_ThrowOnly(Result<int, string> result)
    {
        result.Map<int, int, string>(x => throw new InvalidOperationException());
    }

    public static void C4_Bind_ThrowOnly(Result<int, string> result)
    {
        result.Bind<int, int, string>(x => throw new InvalidOperationException());
    }

    public static void C5_Ensure_ThrowOnly(Result<int, string> result)
    {
        result.Ensure(x => throw new InvalidOperationException(), "e");
    }

    // Tap with a lambda that only throws binds to Tap(Func<T, UniTask>): CS0029 here. As a statement it would
    // keep compiling and return a task that nobody awaits (see Run.cs).
    public static void C6_Tap_ThrowOnly(Result<int, string> result)
    {
        Result<int, string> r = result.Tap(x => throw new InvalidOperationException());
    }

    // Unaffected: a block-bodied lambda and a lambda with an ordinary result.
    public static void C7_Unaffected(Result<int, string> result)
    {
        Result<int, string> a = result.Tap(x => { Load(x); });
        Result<int, string> b = result.Map(x => x + 1);
    }
}
