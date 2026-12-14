#nullable enable

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/AsyncCore.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/AsyncCore.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core
{
#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/AsyncCore.template#AsyncCore
    /// <summary>
    /// The asynchronous methods that the state-passing overloads share (#238). An overload that is built on one is
    /// not an <c>async</c> method itself: it puts its arguments into a struct, its step, and hands the receiver and the
    /// step to one of the three methods here, which awaits what the overload would have awaited, in the same order, and
    /// calls the step in between. IL2CPP compiles a generic <c>async</c> method that nothing calls to a state machine of
    /// about 5 KB; with a core, the overloads that nothing calls share the state machine of their core.
    /// <para>
    /// A step is a struct that the core takes as a type argument, so a call is compiled for its step: no delegate
    /// is called and nothing is allocated for it. The core is the one <c>async</c> method of the call and starts on
    /// the caller's thread, as the overload's own <c>async</c> method did: exceptions, cancellation and the thread on
    /// which the code after the call resumes are those of that method (behavior-contract.md, A1 to A6).
    /// </para>
    /// </summary>
    internal static class AsyncCoreUniTask
    {
        /// <summary>The step of <see cref="Then{TIn, TOut, TStep}"/>: what a synchronous callback makes of the receiver's value.</summary>
        internal interface IThen<TIn, TOut>
        {
            TOut Invoke(TIn input);
        }

        /// <summary>
        /// The step of <see cref="ThenAwait{TIn, TMid, TOut, TStep}"/>, for a callback that returns a task of a value.
        /// </summary>
        internal interface IThenAwait<TIn, TMid, TOut>
        {
            /// <summary>
            /// Calls the callback when the input is on its path and returns true with its task; otherwise returns false
            /// with the outcome of the overload.
            /// </summary>
            bool Start(TIn input, out UniTask<TMid> pending, out TOut outcome);

            /// <summary>The outcome of the overload, from the input and the value of the callback's task.</summary>
            TOut Finish(TIn input, TMid value);
        }

        /// <summary>
        /// The step of <see cref="ThenTap{TIn, TStep}"/>, for a callback that returns a task without a value: calls
        /// the callback when the input is on its path and returns true with its task.
        /// </summary>
        internal interface IThenTap<TIn>
        {
            bool Start(TIn input, out UniTask pending);
        }

        /// <summary>A task receiver and a synchronous callback: awaits the receiver, then runs the step.</summary>
        internal static async UniTask<TOut> Then<TIn, TOut, TStep>(UniTask<TIn> receiver, TStep step)
            where TStep : struct, IThen<TIn, TOut>
        {
            return step.Invoke(await receiver);
        }

        /// <summary>
        /// A callback that returns a task of a value. With <paramref name="awaitReceiver"/>, awaits the task receiver
        /// first; without it there is no task receiver and <paramref name="input"/> is the receiver. Then starts the
        /// step and, when it called the callback, awaits the callback's task.
        /// </summary>
        internal static async UniTask<TOut> ThenAwait<TIn, TMid, TOut, TStep>(UniTask<TIn> receiver, bool awaitReceiver, TIn input, TStep step)
            where TStep : struct, IThenAwait<TIn, TMid, TOut>
        {
            if (awaitReceiver) input = await receiver;
            if (!step.Start(input, out var pending, out var outcome)) return outcome;
            return step.Finish(input, await pending);
        }

        /// <summary>
        /// A callback that returns a task without a value; the outcome is the input. With
        /// <paramref name="awaitReceiver"/>, awaits the task receiver first; without it there is no task receiver and
        /// <paramref name="input"/> is the receiver.
        /// </summary>
        internal static async UniTask<TIn> ThenTap<TIn, TStep>(UniTask<TIn> receiver, bool awaitReceiver, TIn input, TStep step)
            where TStep : struct, IThenTap<TIn>
        {
            if (awaitReceiver) input = await receiver;
            if (step.Start(input, out var pending)) await pending;
            return input;
        }
    }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/AsyncCore.template#AsyncCore
    /// <summary>
    /// The asynchronous methods that the state-passing overloads share (#238). An overload that is built on one is
    /// not an <c>async</c> method itself: it puts its arguments into a struct, its step, and hands the receiver and the
    /// step to one of the three methods here, which awaits what the overload would have awaited, in the same order, and
    /// calls the step in between. IL2CPP compiles a generic <c>async</c> method that nothing calls to a state machine of
    /// about 5 KB; with a core, the overloads that nothing calls share the state machine of their core.
    /// <para>
    /// A step is a struct that the core takes as a type argument, so a call is compiled for its step: no delegate
    /// is called and nothing is allocated for it. The core is the one <c>async</c> method of the call and starts on
    /// the caller's thread, as the overload's own <c>async</c> method did: exceptions, cancellation and the thread on
    /// which the code after the call resumes are those of that method (behavior-contract.md, A1 to A6).
    /// </para>
    /// </summary>
    internal static class AsyncCoreAwaitable
    {
        /// <summary>The step of <see cref="Then{TIn, TOut, TStep}"/>: what a synchronous callback makes of the receiver's value.</summary>
        internal interface IThen<TIn, TOut>
        {
            TOut Invoke(TIn input);
        }

        /// <summary>
        /// The step of <see cref="ThenAwait{TIn, TMid, TOut, TStep}"/>, for a callback that returns a task of a value.
        /// </summary>
        internal interface IThenAwait<TIn, TMid, TOut>
        {
            /// <summary>
            /// Calls the callback when the input is on its path and returns true with its task; otherwise returns false
            /// with the outcome of the overload.
            /// </summary>
            bool Start(TIn input, out Awaitable<TMid> pending, out TOut outcome);

            /// <summary>The outcome of the overload, from the input and the value of the callback's task.</summary>
            TOut Finish(TIn input, TMid value);
        }

        /// <summary>
        /// The step of <see cref="ThenTap{TIn, TStep}"/>, for a callback that returns a task without a value: calls
        /// the callback when the input is on its path and returns true with its task.
        /// </summary>
        internal interface IThenTap<TIn>
        {
            bool Start(TIn input, out Awaitable pending);
        }

        /// <summary>A task receiver and a synchronous callback: awaits the receiver, then runs the step.</summary>
        internal static async Awaitable<TOut> Then<TIn, TOut, TStep>(Awaitable<TIn> receiver, TStep step)
            where TStep : struct, IThen<TIn, TOut>
        {
            return step.Invoke(await receiver);
        }

        /// <summary>
        /// A callback that returns a task of a value. With <paramref name="awaitReceiver"/>, awaits the task receiver
        /// first; without it there is no task receiver and <paramref name="input"/> is the receiver. Then starts the
        /// step and, when it called the callback, awaits the callback's task.
        /// </summary>
        internal static async Awaitable<TOut> ThenAwait<TIn, TMid, TOut, TStep>(Awaitable<TIn> receiver, bool awaitReceiver, TIn input, TStep step)
            where TStep : struct, IThenAwait<TIn, TMid, TOut>
        {
            if (awaitReceiver) input = await receiver;
            if (!step.Start(input, out var pending, out var outcome)) return outcome;
            return step.Finish(input, await pending);
        }

        /// <summary>
        /// A callback that returns a task without a value; the outcome is the input. With
        /// <paramref name="awaitReceiver"/>, awaits the task receiver first; without it there is no task receiver and
        /// <paramref name="input"/> is the receiver.
        /// </summary>
        internal static async Awaitable<TIn> ThenTap<TIn, TStep>(Awaitable<TIn> receiver, bool awaitReceiver, TIn input, TStep step)
            where TStep : struct, IThenTap<TIn>
        {
            if (awaitReceiver) input = await receiver;
            if (step.Start(input, out var pending)) await pending;
            return input;
        }
    }
#endif
}
