// The calls of ForeignCalls (AllNamespaces.cs) without NOPE's namespaces and without the aliases: what UniTask, R3 and
// MessagePipe bind when nothing of NOPE is imported. tools/ApiCoverage (--coexistence) checks that every method here
// binds the same methods as its twin in ForeignCalls, so importing NOPE changes no binding of the other libraries.
// The method bodies are those of ForeignCalls; only the NOPE types they name are written in full.
#pragma warning disable IDE0005 // Unnecessary using directive: the same namespaces as AllNamespaces.cs, NOPE's excepted.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Cysharp.Threading.Tasks.CompilerServices;
using Cysharp.Threading.Tasks.Linq;
using MemoryPack;
using MemoryPack.Compression;
using MemoryPack.Formatters;
using MemoryPack.Internal;
using MessagePipe;
using R3;
using R3.Collections;
using UnityEngine;
using UnityEngine.Networking;
#if !UNITY_5_3_OR_NEWER
using Microsoft.Extensions.DependencyInjection;
#endif
#if UNITY_5_3_OR_NEWER
using Cysharp.Threading.Tasks.Triggers;
using MessagePipe.VContainer;
using R3.Triggers;
using VContainer;
using VContainer.Diagnostics;
using VContainer.Internal;
using VContainer.Unity;
#endif

namespace Coexistence
{
    /// <summary>The twin of <see cref="ForeignCalls"/>, without NOPE's namespaces.</summary>
    public static class ForeignCallsWithoutNope
    {
        public static IDisposable R3SubscribeTwoLambdas(Observable<NOPE.Runtime.Core.Result.Result<int, string>> results) =>
            results.Subscribe(next => Sink.Take(next), completed => Sink.Take(completed));

        public static IDisposable R3SubscribeOneLambda(Observable<NOPE.Runtime.Core.Result.Result<int, string>> results) =>
            results.Subscribe(next => Sink.Take(next));

        public static IDisposable R3SubscribeThreeLambdas(Observable<NOPE.Runtime.Core.Result.Result<int, string>> results) =>
            results.Subscribe(next => Sink.Take(next), error => Sink.Take(error), completed => Sink.Take(completed));

        public static IDisposable R3SubscribeMaybes(Observable<NOPE.Runtime.Core.Maybe.Maybe<int>> maybes) =>
            maybes.Subscribe(next => Sink.Take(next), completed => Sink.Take(completed));

        public static Observable<NOPE.Runtime.Core.Result.Result<int, string>> R3Operators(Observable<NOPE.Runtime.Core.Result.Result<int, string>> results) =>
            results
                .Select(r => Sink.Same(r))
                .Where(r => Sink.Keep(r))
                .Do(r => Sink.Take(r))
                .Catch((Exception e) => Observable.Return(Sink.Same(NOPE.Runtime.Core.Result.Result<int, string>.Failure(e.Message))))
                .Materialize()
                .Dematerialize()
                .OfType<NOPE.Runtime.Core.Result.Result<int, string>, NOPE.Runtime.Core.Result.Result<int, string>>()
                .Cast<NOPE.Runtime.Core.Result.Result<int, string>, NOPE.Runtime.Core.Result.Result<int, string>>();

        public static Observable<NOPE.Runtime.Core.Maybe.Maybe<int>> R3OperatorsOnMaybes(Observable<NOPE.Runtime.Core.Maybe.Maybe<int>> maybes) =>
            maybes.Select(m => Sink.Same(m)).Where(m => Sink.Keep(m)).Do(m => Sink.Take(m));

        public static Observable<NOPE.Runtime.Core.Result.Result<int, string>> R3Sources(
            NOPE.Runtime.Core.Result.Result<int, string> result, IEnumerable<NOPE.Runtime.Core.Result.Result<int, string>> results) =>
            Observable.Return(result).Concat(results.ToObservable());

        public static void R3Subject(Subject<NOPE.Runtime.Core.Result.Result<int, string>> subject, NOPE.Runtime.Core.Result.Result<int, string> result) =>
            subject.OnNext(result);

        public static ReactiveProperty<NOPE.Runtime.Core.Maybe.Maybe<int>> R3ReactiveProperty(NOPE.Runtime.Core.Maybe.Maybe<int> initial) =>
            new ReactiveProperty<NOPE.Runtime.Core.Maybe.Maybe<int>>(initial);

        public static Observable<NOPE.Runtime.Core.Result.Result<int, string>> R3FromAsync(NOPE.Runtime.Core.Result.Result<int, string> result) =>
            Observable.FromAsync(ct => new ValueTask<NOPE.Runtime.Core.Result.Result<int, string>>(Sink.Same(result)));

        public static Observable<NOPE.Runtime.Core.Result.Result<int, string>> R3SelectAwait(Observable<NOPE.Runtime.Core.Result.Result<int, string>> results) =>
            results.SelectAwait((r, ct) => new ValueTask<NOPE.Runtime.Core.Result.Result<int, string>>(Sink.Same(r)));

        public static Task<NOPE.Runtime.Core.Result.Result<int, string>> R3FirstOrDefaultAsync(Observable<NOPE.Runtime.Core.Result.Result<int, string>> results, CancellationToken token) =>
            results.FirstOrDefaultAsync(cancellationToken: token);

        public static Observable<NOPE.Runtime.Core.Maybe.Maybe<int>> R3ValueTaskToObservable(NOPE.Runtime.Core.Maybe.Maybe<int> maybe) =>
            new ValueTask<NOPE.Runtime.Core.Maybe.Maybe<int>>(Sink.Same(maybe)).ToObservable();

        public static IDisposable MessagePipeSubscribe(ISubscriber<NOPE.Runtime.Core.Result.Result<int, string>> subscriber) =>
            subscriber.Subscribe(message => Sink.Take(message));

        public static IDisposable MessagePipeSubscribeWithPredicate(ISubscriber<NOPE.Runtime.Core.Result.Result<int, string>> subscriber) =>
            subscriber.Subscribe(message => Sink.Take(message), message => Sink.Keep(message));

        public static void MessagePipePublish(IPublisher<NOPE.Runtime.Core.Result.Result<int, string>> publisher, NOPE.Runtime.Core.Result.Result<int, string> result) =>
            publisher.Publish(result);

        public static NOPE.Runtime.Core.Result.Result<int, string> MessagePipeRequest(IRequestHandler<int, NOPE.Runtime.Core.Result.Result<int, string>> handler) =>
            handler.Invoke(1);

        public static IDisposable MessagePipeKeyed(ISubscriber<string, NOPE.Runtime.Core.Maybe.Maybe<int>> subscriber) =>
            subscriber.Subscribe("key", message => Sink.Take(message), message => Sink.Keep(message));

        public static UniTask<NOPE.Runtime.Core.Result.Result<int, string>> UniTaskOnResults(UniTask<NOPE.Runtime.Core.Result.Result<int, string>> task, CancellationToken token) =>
            task.ContinueWith(r => Sink.Same(r)).AttachExternalCancellation(token);

        public static UniTask<NOPE.Runtime.Core.Maybe.Maybe<int>> UniTaskOnMaybes(UniTask<NOPE.Runtime.Core.Maybe.Maybe<int>> task, CancellationToken token) =>
            task.ContinueWith(m => Sink.Same(m)).AttachExternalCancellation(token);

        public static UniTask<(bool IsCanceled, NOPE.Runtime.Core.Result.Result<int, string> Result)> UniTaskSuppress(UniTask<NOPE.Runtime.Core.Result.Result<int, string>> task) =>
            task.SuppressCancellationThrow();

        public static UniTask<(NOPE.Runtime.Core.Result.Result<int, string>, NOPE.Runtime.Core.Maybe.Maybe<int>)> UniTaskWhenAll(
            UniTask<NOPE.Runtime.Core.Result.Result<int, string>> result, UniTask<NOPE.Runtime.Core.Maybe.Maybe<int>> maybe) =>
            UniTask.WhenAll(result, maybe);

        public static void UniTaskForget(UniTask<NOPE.Runtime.Core.Result.Result<int, string>> task) => task.Forget();

        public static UniTask<NOPE.Runtime.Core.Result.Result<int, string>> UniTaskAsyncEnumerable(IEnumerable<NOPE.Runtime.Core.Result.Result<int, string>> results) =>
            results.ToUniTaskAsyncEnumerable().Select(r => Sink.Same(r)).Where(r => Sink.Keep(r)).FirstAsync();

        public static byte[] MemoryPackSerializeResult(NOPE.Runtime.Core.Result.Result<int, string> result) =>
            MemoryPackSerializer.Serialize(result);

        public static byte[] MemoryPackSerializeMaybe(NOPE.Runtime.Core.Maybe.Maybe<int> maybe) =>
            MemoryPackSerializer.Serialize(maybe);

#if UNITY_5_3_OR_NEWER
        public static UniTask<(bool IsTimeout, NOPE.Runtime.Core.Result.Result<int, string> Result)> UniTaskTimeout(UniTask<NOPE.Runtime.Core.Result.Result<int, string>> result, UniTask<NOPE.Runtime.Core.Maybe.Maybe<int>> maybe)
        {
            _ = maybe.Timeout(TimeSpan.FromSeconds(1));
            return result.TimeoutWithoutException(TimeSpan.FromSeconds(1));
        }

        public static void VContainerRegister(IContainerBuilder builder)
        {
            builder.Register<Service>(Lifetime.Singleton);
            builder.RegisterInstance(NOPE.Runtime.Core.Maybe.Maybe<int>.None);
        }

        public static NOPE.Runtime.Core.Maybe.Maybe<int> VContainerResolve(IObjectResolver resolver) => resolver.Resolve<NOPE.Runtime.Core.Maybe.Maybe<int>>();

        public static IDisposable MessagePipeSubscribeAsync(IAsyncSubscriber<NOPE.Runtime.Core.Result.Result<int, string>> subscriber) =>
            subscriber.Subscribe((message, token) => UniTask.CompletedTask);

#if NOPE_AWAITABLE
        public static UniTask<NOPE.Runtime.Core.Result.Result<int, string>> UniTaskFromAwaitable(Awaitable<NOPE.Runtime.Core.Result.Result<int, string>> awaitable) =>
            awaitable.AsUniTask();
#endif
#endif
    }
}
