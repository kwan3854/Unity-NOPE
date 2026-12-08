#if NOPE_UNITASK
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

namespace NOPE.TestKit
{
    /// <summary>
    /// The <c>sync ≡ async</c> drivers of the UniTask flavor: one per call shape. A test passes the
    /// synchronous overload (the reference) and every asynchronous overload of a family as lambdas of
    /// the same text; the delegate types select the overload. The driver runs every state of every
    /// input and reports each case in which an asynchronous overload differs from the reference,
    /// completes or calls back too early, or does not await a task exactly once.
    /// <c>options</c> takes declared deviations (<see cref="Deviation"/>) and <see cref="Compare"/>.
    /// The checks themselves are in <see cref="Equivalence"/>, shared with the other flavor.
    /// </summary>
    public static class UniTaskEquivalence
    {
        private const string Flavor = "UniTask";

        /// <summary>Receiver and <c>Func&lt;TArg, TRet&gt;</c>: Map, Bind, MapError, Ensure, Finally, MapSafe, BindSafe, Select, Where.</summary>
        public static void Unary<TSrc, TArg, TRet, TOut>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TArg, TRet> body,
            Func<TSrc, Func<TArg, TRet>, TOut> sync,
            Func<TSrc, Func<TArg, UniTask<TRet>>, UniTask<TOut>> valueAsync,
            Func<UniTask<TSrc>, Func<TArg, TRet>, UniTask<TOut>> taskSync,
            Func<UniTask<TSrc>, Func<TArg, UniTask<TRet>>, UniTask<TOut>> taskAsync,
            params DriverOption[] options)
        {
            Equivalence.OneCallback(Flavor, family, sources, options, false,
                (source, slot) => sync(source, slot.Sync(body)),
                (source, slot) => UniTaskProbe.Observe(() => valueAsync(source, Async(slot, body))),
                (source, slot) => UniTaskProbe.Observe(() => taskSync(Task(source), slot.Sync(body))),
                (source, slot) => UniTaskProbe.Observe(() => taskAsync(Task(source), Async(slot, body))));
        }

        /// <summary>Receiver and <c>Action&lt;TArg&gt;</c>: Tap, TapSafe, Execute, Maybe.Finally.</summary>
        public static void UnaryAction<TSrc, TArg, TOut>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TSrc, Action<TArg>, TOut> sync,
            Func<TSrc, Func<TArg, UniTask>, UniTask<TOut>> valueAsync,
            Func<UniTask<TSrc>, Action<TArg>, UniTask<TOut>> taskSync,
            Func<UniTask<TSrc>, Func<TArg, UniTask>, UniTask<TOut>> taskAsync,
            params DriverOption[] options)
        {
            Equivalence.OneCallback(Flavor, family, sources, options, false,
                (source, slot) => sync(source, slot.SyncAction<TArg>()),
                (source, slot) => UniTaskProbe.Observe(() => valueAsync(source, AsyncAction<TArg>(slot))),
                (source, slot) => UniTaskProbe.Observe(() => taskSync(Task(source), slot.SyncAction<TArg>())),
                (source, slot) => UniTaskProbe.Observe(() => taskAsync(Task(source), AsyncAction<TArg>(slot))));
        }

        /// <summary>Receiver and <c>Func&lt;TRet&gt;</c>: OrElse.</summary>
        public static void Nullary<TSrc, TRet, TOut>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TRet> body,
            Func<TSrc, Func<TRet>, TOut> sync,
            Func<TSrc, Func<UniTask<TRet>>, UniTask<TOut>> valueAsync,
            Func<UniTask<TSrc>, Func<TRet>, UniTask<TOut>> taskSync,
            Func<UniTask<TSrc>, Func<UniTask<TRet>>, UniTask<TOut>> taskAsync,
            params DriverOption[] options)
        {
            Equivalence.OneCallback(Flavor, family, sources, options, false,
                (source, slot) => sync(source, slot.Sync(body)),
                (source, slot) => UniTaskProbe.Observe(() => valueAsync(source, Async(slot, body))),
                (source, slot) => UniTaskProbe.Observe(() => taskSync(Task(source), slot.Sync(body))),
                (source, slot) => UniTaskProbe.Observe(() => taskAsync(Task(source), Async(slot, body))));
        }

        /// <summary>Receiver and <c>Action</c>: Tap(Action), TapSafe(Action), ExecuteNoValue.</summary>
        public static void NullaryAction<TSrc, TOut>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TSrc, Action, TOut> sync,
            Func<TSrc, Func<UniTask>, UniTask<TOut>> valueAsync,
            Func<UniTask<TSrc>, Action, UniTask<TOut>> taskSync,
            Func<UniTask<TSrc>, Func<UniTask>, UniTask<TOut>> taskAsync,
            params DriverOption[] options)
        {
            Equivalence.OneCallback(Flavor, family, sources, options, false,
                (source, slot) => sync(source, slot.SyncAction()),
                (source, slot) => UniTaskProbe.Observe(() => valueAsync(source, AsyncAction(slot))),
                (source, slot) => UniTaskProbe.Observe(() => taskSync(Task(source), slot.SyncAction())),
                (source, slot) => UniTaskProbe.Observe(() => taskAsync(Task(source), AsyncAction(slot))));
        }

        /// <summary>
        /// A collection and one callback per item: Choose, TryFirst, TryLast with a selector or predicate.
        /// Besides every mode for all items, each single item gets every mode while the others return values.
        /// The synchronous lambda must enumerate a lazy result (<c>.ToList()</c>), or the reference runs no callback.
        /// </summary>
        public static void Sequence<TSrc, TArg, TRet, TOut>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TArg, TRet> body,
            Func<TSrc, Func<TArg, TRet>, TOut> sync,
            Func<TSrc, Func<TArg, UniTask<TRet>>, UniTask<TOut>> valueAsync,
            Func<UniTask<TSrc>, Func<TArg, TRet>, UniTask<TOut>> taskSync,
            Func<UniTask<TSrc>, Func<TArg, UniTask<TRet>>, UniTask<TOut>> taskAsync,
            params DriverOption[] options)
        {
            Equivalence.OneCallback(Flavor, family, sources, options, true,
                (source, slot) => sync(source, slot.Sync(body)),
                (source, slot) => UniTaskProbe.Observe(() => valueAsync(source, Async(slot, body))),
                (source, slot) => UniTaskProbe.Observe(() => taskSync(Task(source), slot.Sync(body))),
                (source, slot) => UniTaskProbe.Observe(() => taskAsync(Task(source), Async(slot, body))));
        }

        /// <summary>One <c>Func&lt;Task&lt;TRet&gt;&gt;</c> and no receiver: SuccessIf, FailureIf, Result.Of.</summary>
        public static void Factory<TRet, TOut>(
            string family,
            IEnumerable<TRet> results,
            Func<Func<TRet>, TOut> sync,
            Func<Func<UniTask<TRet>>, UniTask<TOut>> factory,
            params DriverOption[] options)
        {
            Equivalence.Factory(Flavor, family, results, options,
                (result, slot) => sync(slot.Sync(() => result)),
                (result, slot) => UniTaskProbe.Observe(() => factory(Async(slot, () => result))));
        }

        /// <summary>Receiver and two callbacks with one argument each, of which exactly one runs: Result.Match.</summary>
        public static void Binary<TSrc, TFirst, TSecond, TRet>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TFirst, TRet> firstBody,
            Func<TSecond, TRet> secondBody,
            Func<TSrc, Func<TFirst, TRet>, Func<TSecond, TRet>, TRet> sync,
            Func<TSrc, Func<TFirst, UniTask<TRet>>, Func<TSecond, UniTask<TRet>>, UniTask<TRet>> valueAsyncAsync,
            Func<TSrc, Func<TFirst, UniTask<TRet>>, Func<TSecond, TRet>, UniTask<TRet>> valueAsyncSync,
            Func<TSrc, Func<TFirst, TRet>, Func<TSecond, UniTask<TRet>>, UniTask<TRet>> valueSyncAsync,
            Func<UniTask<TSrc>, Func<TFirst, TRet>, Func<TSecond, TRet>, UniTask<TRet>> taskSyncSync,
            Func<UniTask<TSrc>, Func<TFirst, UniTask<TRet>>, Func<TSecond, UniTask<TRet>>, UniTask<TRet>> taskAsyncAsync,
            Func<UniTask<TSrc>, Func<TFirst, UniTask<TRet>>, Func<TSecond, TRet>, UniTask<TRet>> taskAsyncSync,
            Func<UniTask<TSrc>, Func<TFirst, TRet>, Func<TSecond, UniTask<TRet>>, UniTask<TRet>> taskSyncAsync,
            params DriverOption[] options)
        {
            Equivalence.TwoCallbacks(Flavor, family, "first", "second", sources, options,
                (source, first, second) => sync(source, first.Sync(firstBody), second.Sync(secondBody)),
                (source, first, second) => UniTaskProbe.Observe(() => valueAsyncAsync(source, Async(first, firstBody), Async(second, secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => valueAsyncSync(source, Async(first, firstBody), second.Sync(secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => valueSyncAsync(source, first.Sync(firstBody), Async(second, secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => taskSyncSync(Task(source), first.Sync(firstBody), second.Sync(secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => taskAsyncAsync(Task(source), Async(first, firstBody), Async(second, secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => taskAsyncSync(Task(source), Async(first, firstBody), second.Sync(secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => taskSyncAsync(Task(source), first.Sync(firstBody), Async(second, secondBody))));
        }

        /// <summary>As <see cref="Binary{TSrc,TFirst,TSecond,TRet}"/>, with a second callback that takes no argument: Maybe.Match.</summary>
        public static void Binary<TSrc, TFirst, TRet>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TFirst, TRet> firstBody,
            Func<TRet> secondBody,
            Func<TSrc, Func<TFirst, TRet>, Func<TRet>, TRet> sync,
            Func<TSrc, Func<TFirst, UniTask<TRet>>, Func<UniTask<TRet>>, UniTask<TRet>> valueAsyncAsync,
            Func<TSrc, Func<TFirst, UniTask<TRet>>, Func<TRet>, UniTask<TRet>> valueAsyncSync,
            Func<TSrc, Func<TFirst, TRet>, Func<UniTask<TRet>>, UniTask<TRet>> valueSyncAsync,
            Func<UniTask<TSrc>, Func<TFirst, TRet>, Func<TRet>, UniTask<TRet>> taskSyncSync,
            Func<UniTask<TSrc>, Func<TFirst, UniTask<TRet>>, Func<UniTask<TRet>>, UniTask<TRet>> taskAsyncAsync,
            Func<UniTask<TSrc>, Func<TFirst, UniTask<TRet>>, Func<TRet>, UniTask<TRet>> taskAsyncSync,
            Func<UniTask<TSrc>, Func<TFirst, TRet>, Func<UniTask<TRet>>, UniTask<TRet>> taskSyncAsync,
            params DriverOption[] options)
        {
            Equivalence.TwoCallbacks(Flavor, family, "first", "second", sources, options,
                (source, first, second) => sync(source, first.Sync(firstBody), second.Sync(secondBody)),
                (source, first, second) => UniTaskProbe.Observe(() => valueAsyncAsync(source, Async(first, firstBody), Async(second, secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => valueAsyncSync(source, Async(first, firstBody), second.Sync(secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => valueSyncAsync(source, first.Sync(firstBody), Async(second, secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => taskSyncSync(Task(source), first.Sync(firstBody), second.Sync(secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => taskAsyncAsync(Task(source), Async(first, firstBody), Async(second, secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => taskAsyncSync(Task(source), Async(first, firstBody), second.Sync(secondBody))),
                (source, first, second) => UniTaskProbe.Observe(() => taskSyncAsync(Task(source), first.Sync(firstBody), Async(second, secondBody))));
        }

        /// <summary>Receiver, a binder, and a selector that gets the receiver's value and the binder's: Maybe.SelectMany.</summary>
        public static void Chain<TSrc, TArg, TBound, TMid, TRet, TOut>(
            string family,
            IEnumerable<TSrc> sources,
            Func<TArg, TBound> binderBody,
            Func<TArg, TMid, TRet> selectorBody,
            Func<TSrc, Func<TArg, TBound>, Func<TArg, TMid, TRet>, TOut> sync,
            Func<TSrc, Func<TArg, UniTask<TBound>>, Func<TArg, TMid, UniTask<TRet>>, UniTask<TOut>> valueAsyncAsync,
            Func<TSrc, Func<TArg, UniTask<TBound>>, Func<TArg, TMid, TRet>, UniTask<TOut>> valueAsyncSync,
            Func<TSrc, Func<TArg, TBound>, Func<TArg, TMid, UniTask<TRet>>, UniTask<TOut>> valueSyncAsync,
            Func<UniTask<TSrc>, Func<TArg, TBound>, Func<TArg, TMid, TRet>, UniTask<TOut>> taskSyncSync,
            Func<UniTask<TSrc>, Func<TArg, UniTask<TBound>>, Func<TArg, TMid, UniTask<TRet>>, UniTask<TOut>> taskAsyncAsync,
            Func<UniTask<TSrc>, Func<TArg, UniTask<TBound>>, Func<TArg, TMid, TRet>, UniTask<TOut>> taskAsyncSync,
            Func<UniTask<TSrc>, Func<TArg, TBound>, Func<TArg, TMid, UniTask<TRet>>, UniTask<TOut>> taskSyncAsync,
            params DriverOption[] options)
        {
            Equivalence.TwoCallbacks(Flavor, family, "binder", "selector", sources, options,
                (source, binder, selector) => sync(source, binder.Sync(binderBody), selector.Sync(selectorBody)),
                (source, binder, selector) => UniTaskProbe.Observe(() => valueAsyncAsync(source, Async(binder, binderBody), Async(selector, selectorBody))),
                (source, binder, selector) => UniTaskProbe.Observe(() => valueAsyncSync(source, Async(binder, binderBody), selector.Sync(selectorBody))),
                (source, binder, selector) => UniTaskProbe.Observe(() => valueSyncAsync(source, binder.Sync(binderBody), Async(selector, selectorBody))),
                (source, binder, selector) => UniTaskProbe.Observe(() => taskSyncSync(Task(source), binder.Sync(binderBody), selector.Sync(selectorBody))),
                (source, binder, selector) => UniTaskProbe.Observe(() => taskAsyncAsync(Task(source), Async(binder, binderBody), Async(selector, selectorBody))),
                (source, binder, selector) => UniTaskProbe.Observe(() => taskAsyncSync(Task(source), Async(binder, binderBody), selector.Sync(selectorBody))),
                (source, binder, selector) => UniTaskProbe.Observe(() => taskSyncAsync(Task(source), binder.Sync(binderBody), Async(selector, selectorBody))));
        }

        /// <summary>
        /// One task input and no callback: Or, ToResult, GetValueOrDefault, GetValueOrThrow, TryFind, and the
        /// collection operators on a task. Other arguments are captured by the lambdas.
        /// Declare inputs that are not awaited with <see cref="Deviation.InputsNotAwaited{TValues}"/>.
        /// </summary>
        public static void Inputs<T1, TOut>(
            string family,
            IEnumerable<T1> values,
            Func<T1, TOut> sync,
            Func<UniTask<T1>, UniTask<TOut>> tasks,
            params DriverOption[] options)
        {
            Equivalence.Inputs(Flavor, family, values, options, value => 1, sync,
                (value, set) => UniTaskProbe.Observe(() => tasks(Task(set.Next(value)))));
        }

        /// <summary>Two task inputs: Or, Combine, CombineValues.</summary>
        public static void Inputs<T1, T2, TOut>(
            string family,
            IEnumerable<(T1, T2)> values,
            Func<T1, T2, TOut> sync,
            Func<UniTask<T1>, UniTask<T2>, UniTask<TOut>> tasks,
            params DriverOption[] options)
        {
            Equivalence.Inputs(Flavor, family, values, options, value => 2,
                value => sync(value.Item1, value.Item2),
                (value, set) => UniTaskProbe.Observe(() => tasks(Task(set.Next(value.Item1)), Task(set.Next(value.Item2)))));
        }

        /// <summary>Three task inputs: Combine, CombineValues.</summary>
        public static void Inputs<T1, T2, T3, TOut>(
            string family,
            IEnumerable<(T1, T2, T3)> values,
            Func<T1, T2, T3, TOut> sync,
            Func<UniTask<T1>, UniTask<T2>, UniTask<T3>, UniTask<TOut>> tasks,
            params DriverOption[] options)
        {
            Equivalence.Inputs(Flavor, family, values, options, value => 3,
                value => sync(value.Item1, value.Item2, value.Item3),
                (value, set) => UniTaskProbe.Observe(() => tasks(
                    Task(set.Next(value.Item1)), Task(set.Next(value.Item2)), Task(set.Next(value.Item3)))));
        }

        /// <summary>Four task inputs: Combine, CombineValues.</summary>
        public static void Inputs<T1, T2, T3, T4, TOut>(
            string family,
            IEnumerable<(T1, T2, T3, T4)> values,
            Func<T1, T2, T3, T4, TOut> sync,
            Func<UniTask<T1>, UniTask<T2>, UniTask<T3>, UniTask<T4>, UniTask<TOut>> tasks,
            params DriverOption[] options)
        {
            Equivalence.Inputs(Flavor, family, values, options, value => 4,
                value => sync(value.Item1, value.Item2, value.Item3, value.Item4),
                (value, set) => UniTaskProbe.Observe(() => tasks(
                    Task(set.Next(value.Item1)), Task(set.Next(value.Item2)), Task(set.Next(value.Item3)), Task(set.Next(value.Item4)))));
        }

        /// <summary>Five task inputs: Combine, CombineValues.</summary>
        public static void Inputs<T1, T2, T3, T4, T5, TOut>(
            string family,
            IEnumerable<(T1, T2, T3, T4, T5)> values,
            Func<T1, T2, T3, T4, T5, TOut> sync,
            Func<UniTask<T1>, UniTask<T2>, UniTask<T3>, UniTask<T4>, UniTask<T5>, UniTask<TOut>> tasks,
            params DriverOption[] options)
        {
            Equivalence.Inputs(Flavor, family, values, options, value => 5,
                value => sync(value.Item1, value.Item2, value.Item3, value.Item4, value.Item5),
                (value, set) => UniTaskProbe.Observe(() => tasks(
                    Task(set.Next(value.Item1)), Task(set.Next(value.Item2)), Task(set.Next(value.Item3)), Task(set.Next(value.Item4)),
                    Task(set.Next(value.Item5)))));
        }

        /// <summary>Any number of task inputs of one type: the <c>params</c> overloads of Combine and CombineValues.</summary>
        public static void InputArray<T, TOut>(
            string family,
            IEnumerable<T[]> values,
            Func<T[], TOut> sync,
            Func<UniTask<T>[], UniTask<TOut>> tasks,
            params DriverOption[] options)
        {
            Equivalence.Inputs(Flavor, family, values, options, value => value.Length, sync,
                (value, set) => UniTaskProbe.Observe(() => tasks(Tasks(set.NextAll(value)))));
        }

        /// <summary>The task of a scripted input. A callback that throws before returning its task throws here.</summary>
        public static UniTask<T> Task<T>(Scripted<T> scripted)
        {
            scripted.ThrowIfScripted();
            var manual = new ManualUniTask<T>();
            scripted.Bind(manual);
            return manual.Task;
        }

        /// <summary>The task of a scripted asynchronous action.</summary>
        public static UniTask Task(ScriptedVoid scripted)
        {
            scripted.ThrowIfScripted();
            var manual = new ManualUniTask();
            scripted.Bind(manual);
            return manual.Task;
        }

        private static UniTask<T>[] Tasks<T>(Scripted<T>[] scripted)
        {
            var tasks = new UniTask<T>[scripted.Length];
            for (var i = 0; i < scripted.Length; i++)
            {
                tasks[i] = Task(scripted[i]);
            }

            return tasks;
        }

        private static Func<UniTask<TRet>> Async<TRet>(Slot slot, Func<TRet> body)
        {
            var callback = slot.Async(body);
            return () => Task(callback());
        }

        private static Func<TArg, UniTask<TRet>> Async<TArg, TRet>(Slot slot, Func<TArg, TRet> body)
        {
            var callback = slot.Async(body);
            return arg => Task(callback(arg));
        }

        private static Func<TFirst, TSecond, UniTask<TRet>> Async<TFirst, TSecond, TRet>(Slot slot, Func<TFirst, TSecond, TRet> body)
        {
            var callback = slot.Async(body);
            return (first, second) => Task(callback(first, second));
        }

        private static Func<UniTask> AsyncAction(Slot slot)
        {
            var callback = slot.AsyncAction();
            return () => Task(callback());
        }

        private static Func<TArg, UniTask> AsyncAction<TArg>(Slot slot)
        {
            var callback = slot.AsyncAction<TArg>();
            return arg => Task(callback(arg));
        }
    }
}
#endif
