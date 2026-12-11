// A CSharpFunctionalExtensions chain on Task continued as a NOPE chain on UniTask (the guide:
// Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md). Needs UniTask and the scripting
// define NOPE_UNITASK, as NOPE's own UniTask operators do; without them this file compiles to nothing.
//
// Each method awaits the task itself, with ConfigureAwait(true): it resumes on the SynchronizationContext of the caller
// (the main thread, when it is called there), whatever thread completed the task; called where there is no
// SynchronizationContext (a worker thread), it resumes on the thread that completed the task. The NOPE operators after
// it add no thread switch of their own. Not task.AsUniTask(): without a SynchronizationContext, that throws
// InvalidOperationException ("The current SynchronizationContext may not be used as a TaskScheduler").
#if NOPE_UNITASK
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core;
using Cfe = CSharpFunctionalExtensions;
using Nope = NOPE.Runtime.Core.Result;

namespace NOPE.Samples.CSharpFunctionalExtensionsInterop
{
    /// <summary><c>ToNope()</c> for a <c>Task</c> of a CSharpFunctionalExtensions result.</summary>
    public static class CfeTaskInterop
    {
        /// <summary><c>Task&lt;Result&lt;T, E&gt;&gt;</c> as <c>UniTask&lt;Result&lt;T, E&gt;&gt;</c>.</summary>
        public static async UniTask<Nope.Result<T, E>> ToNope<T, E>(this Task<Cfe.Result<T, E>> task)
        {
            var result = await task.ConfigureAwait(true);
            return result.ToNope();
        }

        /// <summary><c>Task&lt;Result&lt;T&gt;&gt;</c> as <c>UniTask&lt;Result&lt;T, string&gt;&gt;</c>.</summary>
        public static async UniTask<Nope.Result<T, string>> ToNope<T>(this Task<Cfe.Result<T>> task)
        {
            var result = await task.ConfigureAwait(true);
            return result.ToNope();
        }

        /// <summary><c>Task&lt;UnitResult&lt;E&gt;&gt;</c> as <c>UniTask&lt;Result&lt;Unit, E&gt;&gt;</c>.</summary>
        public static async UniTask<Nope.Result<Unit, E>> ToNope<E>(this Task<Cfe.UnitResult<E>> task)
        {
            var result = await task.ConfigureAwait(true);
            return result.ToNope();
        }

        /// <summary><c>Task&lt;Result&gt;</c> as <c>UniTask&lt;Result&lt;Unit, string&gt;&gt;</c>.</summary>
        public static async UniTask<Nope.Result<Unit, string>> ToNope(this Task<Cfe.Result> task)
        {
            var result = await task.ConfigureAwait(true);
            return result.ToNope();
        }
    }
}
#endif
