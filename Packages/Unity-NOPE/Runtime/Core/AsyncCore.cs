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
    /// not an <c>async</c> method itself: it hands its receiver, its state and its callback to one of the three
    /// methods here and names its step as a type argument. The method awaits what the overload would have awaited, in
    /// the same order, and calls the step in between. IL2CPP compiles a generic <c>async</c> method that nothing calls
    /// to a state machine of about 5 KB; with a core, the overloads that nothing calls share the state machine of
    /// their core.
    /// <para>
    /// A step is a struct without fields that the core takes as a type argument, so a call is compiled for its step:
    /// no delegate is called and nothing is allocated for it, and the core's state machine holds the state and the
    /// callback as the overload's own state machine would. The core is the one <c>async</c> method of the call and
    /// starts on the caller's thread, as the overload's own <c>async</c> method did: exceptions, cancellation and the
    /// thread on which the code after the call resumes are those of that method (behavior-contract.md, A1 to A6).
    /// </para>
    /// <para>
    /// <c>TExtra</c> is what an overload takes besides its state and its callback: the error of <c>Ensure</c>, the
    /// second callback of <c>Match</c>. An overload that takes nothing else passes <see cref="NoExtra"/>.
    /// </para>
    /// </summary>
    internal static class AsyncCoreUniTask
    {
        /// <summary>The <c>TExtra</c> argument of an overload that takes only a state and a callback.</summary>
        internal const byte NoExtra = 0;

        /// <summary>The step of <c>Then</c>: what a synchronous callback makes of the receiver's value.</summary>
        internal interface IThen<TIn, TState, TFunc, TExtra, TOut>
        {
            TOut Invoke(TIn input, TState state, TFunc callback, TExtra extra);
        }

        /// <summary>The step of <c>ThenAwait</c>, for a callback that returns a task of a value.</summary>
        internal interface IThenAwait<TIn, TState, TFunc, TExtra, TMid, TOut>
        {
            /// <summary>Whether the input is on the callback's path.</summary>
            bool Runs(TIn input);

            /// <summary>Calls the callback and returns its task. The core calls it only when the step runs.</summary>
            UniTask<TMid> Start(TIn input, TState state, TFunc callback, TExtra extra);

            /// <summary>
            /// The outcome of the overload. With <paramref name="ran"/>, the step ran and <paramref name="value"/> is the
            /// value of the callback's task; without it, the step did not run and <paramref name="value"/> is
            /// <c>default</c>.
            /// </summary>
            TOut Finish(TIn input, TExtra extra, bool ran, TMid value);
        }

        /// <summary>The step of <c>ThenTap</c>, for a callback that returns a task without a value.</summary>
        internal interface IThenTap<TIn, TState, TFunc>
        {
            /// <summary>Whether the input is on the callback's path.</summary>
            bool Runs(TIn input);

            /// <summary>Calls the callback and returns its task. The core calls it only when the step runs.</summary>
            UniTask Start(TIn input, TState state, TFunc callback);
        }

        /// <summary>A task receiver and a synchronous callback: awaits the receiver, then runs the step.</summary>
        internal static async UniTask<TOut> Then<TIn, TState, TFunc, TExtra, TOut, TStep>(UniTask<TIn> receiver, TState state, TFunc callback, TExtra extra)
            where TStep : struct, IThen<TIn, TState, TFunc, TExtra, TOut>
        {
            return default(TStep).Invoke(await receiver, state, callback, extra);
        }

        /// <summary>
        /// A task receiver and a callback that returns a task of a value: awaits the receiver and, when the step runs,
        /// starts it and awaits the callback's task.
        /// </summary>
        internal static async UniTask<TOut> ThenAwait<TIn, TState, TFunc, TExtra, TMid, TOut, TStep>(UniTask<TIn> receiver, TState state, TFunc callback, TExtra extra)
            where TStep : struct, IThenAwait<TIn, TState, TFunc, TExtra, TMid, TOut>
        {
            var input = await receiver;
            if (!default(TStep).Runs(input)) return default(TStep).Finish(input, extra, false, default!);
            var value = await default(TStep).Start(input, state, callback, extra);
            return default(TStep).Finish(input, extra, true, value);
        }

        /// <summary>
        /// A task receiver and a callback that returns a task without a value: awaits the receiver and, when the step
        /// runs, starts it and awaits the callback's task. The outcome is the receiver's value.
        /// </summary>
        internal static async UniTask<TIn> ThenTap<TIn, TState, TFunc, TStep>(UniTask<TIn> receiver, TState state, TFunc callback)
            where TStep : struct, IThenTap<TIn, TState, TFunc>
        {
            var input = await receiver;
            if (default(TStep).Runs(input)) await default(TStep).Start(input, state, callback);
            return input;
        }
    }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/AsyncCore.template#AsyncCore
    /// <summary>
    /// The asynchronous methods that the state-passing overloads share (#238). An overload that is built on one is
    /// not an <c>async</c> method itself: it hands its receiver, its state and its callback to one of the three
    /// methods here and names its step as a type argument. The method awaits what the overload would have awaited, in
    /// the same order, and calls the step in between. IL2CPP compiles a generic <c>async</c> method that nothing calls
    /// to a state machine of about 5 KB; with a core, the overloads that nothing calls share the state machine of
    /// their core.
    /// <para>
    /// A step is a struct without fields that the core takes as a type argument, so a call is compiled for its step:
    /// no delegate is called and nothing is allocated for it, and the core's state machine holds the state and the
    /// callback as the overload's own state machine would. The core is the one <c>async</c> method of the call and
    /// starts on the caller's thread, as the overload's own <c>async</c> method did: exceptions, cancellation and the
    /// thread on which the code after the call resumes are those of that method (behavior-contract.md, A1 to A6).
    /// </para>
    /// <para>
    /// <c>TExtra</c> is what an overload takes besides its state and its callback: the error of <c>Ensure</c>, the
    /// second callback of <c>Match</c>. An overload that takes nothing else passes <see cref="NoExtra"/>.
    /// </para>
    /// </summary>
    internal static class AsyncCoreAwaitable
    {
        /// <summary>The <c>TExtra</c> argument of an overload that takes only a state and a callback.</summary>
        internal const byte NoExtra = 0;

        /// <summary>The step of <c>Then</c>: what a synchronous callback makes of the receiver's value.</summary>
        internal interface IThen<TIn, TState, TFunc, TExtra, TOut>
        {
            TOut Invoke(TIn input, TState state, TFunc callback, TExtra extra);
        }

        /// <summary>The step of <c>ThenAwait</c>, for a callback that returns a task of a value.</summary>
        internal interface IThenAwait<TIn, TState, TFunc, TExtra, TMid, TOut>
        {
            /// <summary>Whether the input is on the callback's path.</summary>
            bool Runs(TIn input);

            /// <summary>Calls the callback and returns its task. The core calls it only when the step runs.</summary>
            Awaitable<TMid> Start(TIn input, TState state, TFunc callback, TExtra extra);

            /// <summary>
            /// The outcome of the overload. With <paramref name="ran"/>, the step ran and <paramref name="value"/> is the
            /// value of the callback's task; without it, the step did not run and <paramref name="value"/> is
            /// <c>default</c>.
            /// </summary>
            TOut Finish(TIn input, TExtra extra, bool ran, TMid value);
        }

        /// <summary>The step of <c>ThenTap</c>, for a callback that returns a task without a value.</summary>
        internal interface IThenTap<TIn, TState, TFunc>
        {
            /// <summary>Whether the input is on the callback's path.</summary>
            bool Runs(TIn input);

            /// <summary>Calls the callback and returns its task. The core calls it only when the step runs.</summary>
            Awaitable Start(TIn input, TState state, TFunc callback);
        }

        /// <summary>A task receiver and a synchronous callback: awaits the receiver, then runs the step.</summary>
        internal static async Awaitable<TOut> Then<TIn, TState, TFunc, TExtra, TOut, TStep>(Awaitable<TIn> receiver, TState state, TFunc callback, TExtra extra)
            where TStep : struct, IThen<TIn, TState, TFunc, TExtra, TOut>
        {
            return default(TStep).Invoke(await receiver, state, callback, extra);
        }

        /// <summary>
        /// A task receiver and a callback that returns a task of a value: awaits the receiver and, when the step runs,
        /// starts it and awaits the callback's task.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal static Awaitable<TOut> ThenAwait<TIn, TState, TFunc, TExtra, TMid, TOut, TStep>(Awaitable<TIn> receiver, TState state, TFunc callback, TExtra extra)
            where TStep : struct, IThenAwait<TIn, TState, TFunc, TExtra, TMid, TOut>
        {
            return ThenAwait<TIn, TState, TFunc, TExtra, TMid, TOut, TStep>(receiver, true, default!, state, callback, extra);
        }

        /// <summary>
        /// A callback that returns a task of a value. With <paramref name="awaitReceiver"/>, awaits the task receiver
        /// first; without it there is no task receiver and <paramref name="input"/> is the receiver. Then, when the
        /// step runs, starts it and awaits the callback's task.
        /// </summary>
        internal static async Awaitable<TOut> ThenAwait<TIn, TState, TFunc, TExtra, TMid, TOut, TStep>(Awaitable<TIn> receiver, bool awaitReceiver, TIn input, TState state, TFunc callback, TExtra extra)
            where TStep : struct, IThenAwait<TIn, TState, TFunc, TExtra, TMid, TOut>
        {
            if (awaitReceiver) input = await receiver;
            if (!default(TStep).Runs(input)) return default(TStep).Finish(input, extra, false, default!);
            var value = await default(TStep).Start(input, state, callback, extra);
            return default(TStep).Finish(input, extra, true, value);
        }

        /// <summary>
        /// A task receiver and a callback that returns a task without a value: awaits the receiver and, when the step
        /// runs, starts it and awaits the callback's task. The outcome is the receiver's value.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        internal static Awaitable<TIn> ThenTap<TIn, TState, TFunc, TStep>(Awaitable<TIn> receiver, TState state, TFunc callback)
            where TStep : struct, IThenTap<TIn, TState, TFunc>
        {
            return ThenTap<TIn, TState, TFunc, TStep>(receiver, true, default!, state, callback);
        }

        /// <summary>
        /// A callback that returns a task without a value; the outcome is the input. With
        /// <paramref name="awaitReceiver"/>, awaits the task receiver first; without it there is no task receiver and
        /// <paramref name="input"/> is the receiver.
        /// </summary>
        internal static async Awaitable<TIn> ThenTap<TIn, TState, TFunc, TStep>(Awaitable<TIn> receiver, bool awaitReceiver, TIn input, TState state, TFunc callback)
            where TStep : struct, IThenTap<TIn, TState, TFunc>
        {
            if (awaitReceiver) input = await receiver;
            if (default(TStep).Runs(input)) await default(TStep).Start(input, state, callback);
            return input;
        }
    }
#endif
}
