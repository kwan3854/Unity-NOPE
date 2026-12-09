// Compile-only stand-ins for the static members of UniTask and Awaitable that need Unity's PlayerLoop: the NuGet build
// of UniTask and the Awaitable double do not have them. The copies of Assets/Tests/Suite/UnitySmoke that
// NOPE.BothDefines.csproj compiles call these instead (the same redirection as build/UnityTestSources.targets).
// Nothing calls them: the project is never run.
using System;
using System.Collections;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace NOPE.BothDefines.Unity
{
    /// <summary>UniTask.ToCoroutine, NextFrame, WaitUntil and SwitchToMainThread.</summary>
    public static class UniTaskPlayerLoop
    {
        public static IEnumerator ToCoroutine(Func<UniTask> asyncAction) => throw NotRun();

        public static UniTask NextFrame() => throw NotRun();

        public static UniTask WaitUntil(Func<bool> predicate) => throw NotRun();

        public static UniTask SwitchToMainThread() => throw NotRun();

        internal static NotSupportedException NotRun() =>
            new NotSupportedException("tests/NOPE.BothDefines is compile-only: the PlayerLoop is not modelled.");
    }

    /// <summary>Awaitable.NextFrameAsync, MainThreadAsync and BackgroundThreadAsync.</summary>
    public static class AwaitablePlayerLoop
    {
        public static Awaitable NextFrameAsync() => throw UniTaskPlayerLoop.NotRun();

        public static Awaitable MainThreadAsync() => throw UniTaskPlayerLoop.NotRun();

        public static Awaitable BackgroundThreadAsync() => throw UniTaskPlayerLoop.NotRun();
    }
}
