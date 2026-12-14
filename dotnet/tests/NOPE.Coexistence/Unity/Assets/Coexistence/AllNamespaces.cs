// The coexistence smoke test (#109): NOPE next to UniTask, R3, VContainer and MessagePipe in one file, with every
// namespace of the five libraries imported (docs/design/04-ecosystem-coexistence.md, E-1 and E-3).
//
//   NopeSurface   one call of every public NOPE type, of every extension family (declaring type, name and
//                 receiver) and of every other static method name, in the UniTask flavor and in the Awaitable
//                 flavor. tools/ApiCoverage (--coexistence) checks the calls against the runtime they compile with,
//                 whose public API is dotnet/api/*/PublicAPI.*.txt, so new API fails until it is called here.
//   ForeignCalls  calls of the other libraries on NOPE's types. ForeignCallsWithoutNope.cs holds the same calls
//                 without NOPE's namespaces; tools/ApiCoverage checks that both bind the same methods, so a NOPE
//                 overload that competes with one of them fails here, as an ambiguity (CS0121) or as a silent rebind.
//                 The lambdas only pass their parameter on (Sink), so that a competing overload would bind them too.
//   Scenario      (Unity) the libraries working together: VContainer resolves MessagePipe's broker, whose messages
//                 are Results that an R3 stream and NOPE's operators consume. NOPE.Coexistence.Tests runs it.
//
// The only aliases are the two that the documentation gives for R3 (README, "R3 in the same file");
// .github/scripts/check_coexistence.py fails when this file uses others. Without them, Unit and Result are ambiguous
// with R3's (CS0104): dotnet/tests/NOPE.Coexistence/KnownCollisions.cs pins those errors.
// Every namespace that holds a public type of UniTask, R3, VContainer or MessagePipe is imported below; in Unity,
// NOPE.Coexistence.Tests fails when one is missing. The .NET projects (dotnet/tests/NOPE.Coexistence*) compile this file
// against the NuGet packages, which have no VContainer and no Unity layers (the namespaces under UNITY_5_3_OR_NEWER),
// and whose MessagePipe has a namespace that its Unity package leaves out (the one under !UNITY_5_3_OR_NEWER).
#pragma warning disable IDE0005 // Unnecessary using directive: importing every namespace is the point of this file.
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
using NOPE.MemoryPack;
using NOPE.R3;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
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
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;

namespace Coexistence
{
    /// <summary>One call of every public type and extension family of NOPE (see the top of the file).</summary>
    public static class NopeSurface
    {
        public static void Sync(UnityWebRequest request, NopeError error)
        {
            Result<int, string> ok = 1;
            Maybe<int> some = 1;
            var list = new List<int> { 1, 2 };
            var maybes = new List<Maybe<int>> { some, Maybe<int>.None };
            IDictionary<string, int> dictionary = new Dictionary<string, int> { ["one"] = 1 };
            var concreteDictionary = new Dictionary<string, int> { ["one"] = 1 };
            IReadOnlyDictionary<string, int> readOnlyDictionary = concreteDictionary;

            // Types and static members.
            _ = Maybe<int>.From(1);
            _ = Maybe<int>.FromAlive(1);
            _ = new SerializableMaybe<int>(1).ToMaybe();
            _ = SerializableMaybe<int>.None;
            _ = Result<int, string>.Success(1);
            _ = Result<int, string>.Failure("error");
            _ = Result.Of(() => 1, exception => exception.Message);
            _ = Result.Of(() => 1, exception => exception.Message, CatchPolicy.PropagateCancellation);
            _ = Result.SuccessIf(true, 1, "error");
            _ = Result.FailureIf(false, 1, "error");
            _ = Result.Combine(ok, ok);
            _ = Result.CombineValues(ok, ok);
            Result<Unit, string> unit = Unit.Value;
            _ = unit.IsSuccess;
            _ = NopeJson.FromJson<int[]>("[1]");
            _ = NopeJson.FromJsonOverwrite("{}", new Payload(0));
            NopeErrorKind kind = error.Kind;
            _ = kind == NopeErrorKind.ProtocolError;

            // Result<T, E>
            _ = ok.Bind(x => Result<int, string>.Success(x + 1));
            _ = ok.BindSafe(x => Result<int, string>.Success(x + 1), exception => exception.Message);
            _ = ok.Check(x => Result<bool, string>.Success(x > 0));
            var (isSuccess, value, failure) = ok;
            _ = ok.Ensure(x => x > 0, "not positive");
            _ = ok.EnsureWith(x => x > 0, x => x + " is not positive");
            _ = ok.Finally(r => r.IsSuccess);
            _ = ok.GetValueOrDefault(0);
            _ = ok.Map(x => x * 2);
            _ = ok.MapError(e => e.Length);
            _ = ok.MapSafe(x => x * 2, exception => exception.Message);
            _ = ok.Match(x => x, e => -1);
            _ = ok.Or(Result<int, string>.Success(0));
            _ = ok.OrElse(() => Result<int, string>.Success(0));
            _ = ok.Tap(() => Sink.Take(isSuccess));
            _ = ok.TapError(e => Sink.Take(e));
            _ = ok.TapSafe(() => Sink.Take(value), exception => exception.Message);
            _ = ok.TryGetError(out var errorValue);
            _ = ok.TryGetValue(out var okValue);
            Sink.Take(failure + errorValue + okValue);

            // Maybe<T>
            _ = some.Bind(x => Maybe<int>.From(x + 1));
            var (hasValue, someValue) = some;
            _ = some.Finally(m => Sink.Take(m));
            _ = some.Map(x => x + 1);
            _ = some.Match(x => x, () => 0);
            _ = some.OrElse(() => Maybe<int>.None);
            _ = some.Tap(x => Sink.Take(x));
            _ = some.ToResult("none");
            _ = some.ToResultWith("state", state => state + ": none");
            _ = some.TryGetValue(out var maybeValue);
            _ = some.Select(x => x + 1);
            _ = some.SelectMany(x => Maybe<int>.From(x), (x, y) => x + y);
            _ = some.Execute(x => Sink.Take(x));
            _ = some.ExecuteNoValue(() => Sink.Take(hasValue));
            _ = some.GetValueOrDefault(0);
            _ = some.GetValueOrThrow();
            _ = some.Or(0);
            _ = some.Where(x => x > 0);
            _ = some.TryGetAlive(out var alive);
            _ = some.WhereAlive();
            Sink.Take(someValue + maybeValue + alive);

            // Collections and the Unity adapters
            _ = list.TryFirst();
            _ = list.TryLast();
            _ = maybes.Choose();
            _ = dictionary.TryFind("one");
            _ = concreteDictionary.TryFind("one");
            _ = readOnlyDictionary.TryFind("one");
            _ = request.ToResult();

            // R3 adapter (NOPE.R3)
            var resultStream = Observable.Return(ok);
            var maybeStream = Observable.Return(some);
            var valueStream = Observable.Return(1);
            _ = resultStream.WhereSuccess();
            _ = resultStream.WhereFailure();
            _ = resultStream.SelectSuccess(x => x + 1);
            _ = resultStream.BindSuccess(x => Result<int, string>.Success(x + 1));
            _ = resultStream.BindAwait((x, ct) => new ValueTask<Result<int, string>>(Result<int, string>.Success(x + 1)));
            _ = resultStream.DoSuccess(x => Sink.Take(x));
            _ = resultStream.DoFailure(e => Sink.Take(e));
            _ = resultStream.SelectFailure(e => e.Length);
            _ = resultStream.EnsureSuccess(x => x > 0, "not positive");
            using (resultStream.SubscribeResult(x => Sink.Take(x), e => Sink.Take(e))) { }
            _ = valueStream.ToResultObservable(ex => ex.Message);
            _ = maybeStream.WhereHasValue();
            _ = global::R3.Result.Success.ToNopeResult();

            // MemoryPack adapter (NOPE.MemoryPack)
            NopeMemoryPack.RegisterResult<int, string>();
            NopeMemoryPack.RegisterMaybe<int>();
        }

#if NOPE_UNITASK
        public static void UniTaskFlavor(UnityWebRequest request)
        {
            Result<int, string> ok = 1;
            Maybe<int> some = 1;
            var maybe = UniTask.FromResult(some);
            var result = UniTask.FromResult(ok);
            var list = UniTask.FromResult<IEnumerable<int>>(new List<int> { 1 });
            var maybes = UniTask.FromResult<IEnumerable<Maybe<int>>>(new List<Maybe<int>> { some });
            var dictionary = UniTask.FromResult<IDictionary<string, int>>(new Dictionary<string, int>());

            _ = Result.Of(() => UniTask.FromResult(1), exception => exception.Message);
            _ = UniTask.FromResult(1).SuppressCancellationThrow().ToMaybe();
            _ = NopeWebRequest.GetBytesUniTask("https://example.com");
            _ = NopeWebRequest.GetTextUniTask("https://example.com");
            _ = NopeWebRequest.SendUniTask(request);

            // UniTask<Maybe<T>>
            _ = maybe.Bind(x => Maybe<int>.From(x));
            _ = maybe.Finally(m => Sink.Take(m));
            _ = maybe.Map(x => x + 1);
            _ = maybe.Match(x => x, () => 0);
            _ = maybe.OrElse(() => Maybe<int>.None);
            _ = maybe.Tap(x => Sink.Take(x));
            _ = maybe.ToResult("none");
            _ = maybe.Select(x => x + 1);
            _ = maybe.SelectMany(x => Maybe<int>.From(x), (x, y) => x + y);
            _ = maybe.Execute(x => Sink.Take(x));
            _ = maybe.ExecuteNoValue(() => Sink.Take(some));
            _ = maybe.GetValueOrDefault(0);
            _ = maybe.GetValueOrThrow();
            _ = maybe.Or(0);
            _ = maybe.Where(x => x > 0);
            _ = maybe.WhereAlive();

            // UniTask<Result<T, E>>
            _ = result.Bind(x => Result<int, string>.Success(x + 1));
            _ = result.BindSafe(x => Result<int, string>.Success(x + 1), exception => exception.Message);
            _ = result.Check(x => Result<bool, string>.Success(x > 0));
            _ = result.Ensure(x => x > 0, "not positive");
            _ = result.EnsureWith(x => x > 0, x => x + " is not positive");
            _ = result.Finally(r => r.IsSuccess);
            _ = result.Map(x => x * 2);
            _ = result.MapError(e => e.Length);
            _ = result.MapSafe(x => x * 2, exception => exception.Message);
            _ = result.Match(x => x, e => -1);
            _ = result.Or(Result<int, string>.Success(0));
            _ = result.OrElse(() => Result<int, string>.Success(0));
            _ = result.Tap(x => Sink.Take(x));
            _ = result.TapError(e => Sink.Take(e));
            _ = result.TapSafe(x => Sink.Take(x), exception => exception.Message);

            // UniTask of a collection
            _ = list.TryFirst();
            _ = list.TryLast();
            _ = maybes.Choose();
            _ = dictionary.TryFind("one");
        }
#endif

#if NOPE_AWAITABLE
        public static void AwaitableFlavor(UnityWebRequest request)
        {
            Result<int, string> ok = 1;
            Maybe<int> some = 1;
            var maybe = Completed(some);
            var result = Completed(ok);
            var list = Completed<IEnumerable<int>>(new List<int> { 1 });
            var maybes = Completed<IEnumerable<Maybe<int>>>(new List<Maybe<int>> { some });
            var dictionary = Completed<IDictionary<string, int>>(new Dictionary<string, int>());

            _ = Result.Of(() => Completed(1), exception => exception.Message);
            _ = NopeWebRequest.GetBytesAwaitable("https://example.com");
            _ = NopeWebRequest.GetTextAwaitable("https://example.com");
            _ = NopeWebRequest.SendAwaitable(request);

            // Awaitable<Maybe<T>>
            _ = maybe.Bind(x => Maybe<int>.From(x));
            _ = maybe.Finally(m => Sink.Take(m));
            _ = maybe.Map(x => x + 1);
            _ = maybe.Match(x => x, () => 0);
            _ = maybe.OrElse(() => Maybe<int>.None);
            _ = maybe.Tap(x => Sink.Take(x));
            _ = maybe.ToResult("none");
            _ = maybe.Select(x => x + 1);
            _ = maybe.SelectMany(x => Maybe<int>.From(x), (x, y) => x + y);
            _ = maybe.Execute(x => Sink.Take(x));
            _ = maybe.ExecuteNoValue(() => Sink.Take(some));
            _ = maybe.GetValueOrDefault(0);
            _ = maybe.GetValueOrThrow();
            _ = maybe.Or(0);
            _ = maybe.Where(x => x > 0);
            _ = maybe.WhereAlive();

            // Awaitable<Result<T, E>>
            _ = result.Bind(x => Result<int, string>.Success(x + 1));
            _ = result.BindSafe(x => Result<int, string>.Success(x + 1), exception => exception.Message);
            _ = result.Check(x => Result<bool, string>.Success(x > 0));
            _ = result.Ensure(x => x > 0, "not positive");
            _ = result.EnsureWith(x => x > 0, x => x + " is not positive");
            _ = result.Finally(r => r.IsSuccess);
            _ = result.Map(x => x * 2);
            _ = result.MapError(e => e.Length);
            _ = result.MapSafe(x => x * 2, exception => exception.Message);
            _ = result.Match(x => x, e => -1);
            _ = result.Or(Result<int, string>.Success(0));
            _ = result.OrElse(() => Result<int, string>.Success(0));
            _ = result.Tap(x => Sink.Take(x));
            _ = result.TapError(e => Sink.Take(e));
            _ = result.TapSafe(x => Sink.Take(x), exception => exception.Message);

            // Awaitable of a collection
            _ = list.TryFirst();
            _ = list.TryLast();
            _ = maybes.Choose();
            _ = dictionary.TryFind("one");
        }

        /// <summary>A completed Awaitable without the Unity API that the .NET stub of Awaitable lacks.</summary>
        public static async Awaitable<T> Completed<T>(T value)
        {
            await System.Threading.Tasks.Task.CompletedTask;
            return value;
        }
#endif

        [Serializable]
        private sealed class Payload
        {
            public int Value;

            public Payload(int value) => Value = value;
        }
    }

    /// <summary>
    /// Calls of UniTask, R3 and MessagePipe on NOPE's types, with NOPE's namespaces imported. Each method has a twin
    /// of the same name in <see cref="ForeignCallsWithoutNope"/>, which must bind the same methods.
    /// </summary>
    public static class ForeignCalls
    {
        // R3's two-lambda Subscribe on Observable<Result<T, E>> (onNext, onCompleted: Action<R3.Result>). A NOPE
        // Subscribe(Action<T>, Action<E>) on the same receiver would make it ambiguous (CS0121, PR #114 review N7).
        public static IDisposable R3SubscribeTwoLambdas(Observable<Result<int, string>> results) =>
            results.Subscribe(next => Sink.Take(next), completed => Sink.Take(completed));

        public static IDisposable R3SubscribeOneLambda(Observable<Result<int, string>> results) =>
            results.Subscribe(next => Sink.Take(next));

        public static IDisposable R3SubscribeThreeLambdas(Observable<Result<int, string>> results) =>
            results.Subscribe(next => Sink.Take(next), error => Sink.Take(error), completed => Sink.Take(completed));

        public static IDisposable R3SubscribeMaybes(Observable<Maybe<int>> maybes) =>
            maybes.Subscribe(next => Sink.Take(next), completed => Sink.Take(completed));

        // The R3 operators that E-3 names, on streams of NOPE's types.
        public static Observable<Result<int, string>> R3Operators(Observable<Result<int, string>> results) =>
            results
                .Select(r => Sink.Same(r))
                .Where(r => Sink.Keep(r))
                .Do(r => Sink.Take(r))
                .Catch((Exception e) => Observable.Return(Sink.Same(Result<int, string>.Failure(e.Message))))
                .Materialize()
                .Dematerialize()
                .OfType<Result<int, string>, Result<int, string>>()
                .Cast<Result<int, string>, Result<int, string>>();

        public static Observable<Maybe<int>> R3OperatorsOnMaybes(Observable<Maybe<int>> maybes) =>
            maybes.Select(m => Sink.Same(m)).Where(m => Sink.Keep(m)).Do(m => Sink.Take(m));

        public static Observable<Result<int, string>> R3Sources(Result<int, string> result, IEnumerable<Result<int, string>> results) =>
            Observable.Return(result).Concat(results.ToObservable());

        public static void R3Subject(Subject<Result<int, string>> subject, Result<int, string> result) => subject.OnNext(result);

        public static ReactiveProperty<Maybe<int>> R3ReactiveProperty(Maybe<int> initial) => new ReactiveProperty<Maybe<int>>(initial);

        public static Observable<Result<int, string>> R3FromAsync(Result<int, string> result) =>
            Observable.FromAsync(ct => new ValueTask<Result<int, string>>(Sink.Same(result)));

        public static Observable<Result<int, string>> R3SelectAwait(Observable<Result<int, string>> results) =>
            results.SelectAwait((r, ct) => new ValueTask<Result<int, string>>(Sink.Same(r)));

        public static Task<Result<int, string>> R3FirstOrDefaultAsync(Observable<Result<int, string>> results, CancellationToken token) =>
            results.FirstOrDefaultAsync(cancellationToken: token);

        public static Observable<Maybe<int>> R3ValueTaskToObservable(Maybe<int> maybe) =>
            new ValueTask<Maybe<int>>(Sink.Same(maybe)).ToObservable();

        // MessagePipe: Result<T, E> as a message and as a response (E-6).
        public static IDisposable MessagePipeSubscribe(ISubscriber<Result<int, string>> subscriber) =>
            subscriber.Subscribe(message => Sink.Take(message));

        public static IDisposable MessagePipeSubscribeWithPredicate(ISubscriber<Result<int, string>> subscriber) =>
            subscriber.Subscribe(message => Sink.Take(message), message => Sink.Keep(message));

        public static void MessagePipePublish(IPublisher<Result<int, string>> publisher, Result<int, string> result) =>
            publisher.Publish(result);

        public static Result<int, string> MessagePipeRequest(IRequestHandler<int, Result<int, string>> handler) =>
            handler.Invoke(1);

        public static IDisposable MessagePipeKeyed(ISubscriber<string, Maybe<int>> subscriber) =>
            subscriber.Subscribe("key", message => Sink.Take(message), message => Sink.Keep(message));

        // UniTask's extensions on UniTask<T>, where NOPE's async operators live.
        public static UniTask<Result<int, string>> UniTaskOnResults(UniTask<Result<int, string>> task, CancellationToken token) =>
            task.ContinueWith(r => Sink.Same(r)).AttachExternalCancellation(token);

        public static UniTask<Maybe<int>> UniTaskOnMaybes(UniTask<Maybe<int>> task, CancellationToken token) =>
            task.ContinueWith(m => Sink.Same(m)).AttachExternalCancellation(token);

        public static UniTask<(bool IsCanceled, Result<int, string> Result)> UniTaskSuppress(UniTask<Result<int, string>> task) =>
            task.SuppressCancellationThrow();

        public static UniTask<(Result<int, string>, Maybe<int>)> UniTaskWhenAll(UniTask<Result<int, string>> result, UniTask<Maybe<int>> maybe) =>
            UniTask.WhenAll(result, maybe);

        public static void UniTaskForget(UniTask<Result<int, string>> task) => task.Forget();

        public static UniTask<Result<int, string>> UniTaskAsyncEnumerable(IEnumerable<Result<int, string>> results) =>
            results.ToUniTaskAsyncEnumerable().Select(r => Sink.Same(r)).Where(r => Sink.Keep(r)).FirstAsync();

        // MemoryPack: serializing NOPE's types.
        public static byte[] MemoryPackSerializeResult(Result<int, string> result) => MemoryPackSerializer.Serialize(result);

        public static byte[] MemoryPackSerializeMaybe(Maybe<int> maybe) => MemoryPackSerializer.Serialize(maybe);

#if UNITY_5_3_OR_NEWER
        // UniTask's Timeout needs the player loop: the NuGet package has none.
        public static UniTask<(bool IsTimeout, Result<int, string> Result)> UniTaskTimeout(UniTask<Result<int, string>> result, UniTask<Maybe<int>> maybe)
        {
            _ = maybe.Timeout(TimeSpan.FromSeconds(1));
            return result.TimeoutWithoutException(TimeSpan.FromSeconds(1));
        }

        // VContainer: registering and resolving types that hold NOPE's types (E-7).
        public static void VContainerRegister(IContainerBuilder builder)
        {
            builder.Register<Service>(Lifetime.Singleton);
            builder.RegisterInstance(Maybe<int>.None);
        }

        public static Maybe<int> VContainerResolve(IObjectResolver resolver) => resolver.Resolve<Maybe<int>>();

        // MessagePipe's async handlers return UniTask in Unity (ValueTask on .NET).
        public static IDisposable MessagePipeSubscribeAsync(IAsyncSubscriber<Result<int, string>> subscriber) =>
            subscriber.Subscribe((message, token) => UniTask.CompletedTask);

#if NOPE_AWAITABLE
        public static UniTask<Result<int, string>> UniTaskFromAwaitable(Awaitable<Result<int, string>> awaitable) =>
            awaitable.AsUniTask();
#endif
#endif
    }

#if UNITY_5_3_OR_NEWER
    /// <summary>A service that a container resolves, and that answers with a Result.</summary>
    public sealed class Service
    {
        public Result<int, string> Parse(string text) =>
            int.TryParse(text, out var value) ? value : Result<int, string>.Failure("not a number: " + text);
    }

    /// <summary>The libraries together, run by NOPE.Coexistence.Tests in the Editor.</summary>
    public static class Scenario
    {
        /// <summary>
        /// VContainer builds the container and MessagePipe's broker of Result messages; an R3 subject receives each
        /// message, and NOPE's operators split the stream into values and errors. Returns (sum of the values, errors).
        /// </summary>
        public static (int Sum, string Errors) Run(params string[] inputs)
        {
            var builder = new ContainerBuilder();
            var options = builder.RegisterMessagePipe();
            builder.RegisterMessageBroker<Result<int, string>>(options);
            builder.Register<Service>(Lifetime.Singleton);
            using var container = builder.Build();

            var service = container.Resolve<Service>();
            var publisher = container.Resolve<IPublisher<Result<int, string>>>();
            var subscriber = container.Resolve<ISubscriber<Result<int, string>>>();

            var sum = 0;
            var errors = new List<string>();
            using var subject = new Subject<Result<int, string>>();
            using var stream = subject
                .SelectSuccess(x => x * 10)
                .DoFailure(e => errors.Add(e))
                .WhereSuccess()
                .Subscribe(x => sum += x);
            using var bridge = subscriber.Subscribe(message => subject.OnNext(message));

            foreach (var input in inputs)
            {
                publisher.Publish(service.Parse(input).Ensure(x => x >= 0, "negative: " + input));
            }

            return (sum, string.Join(", ", errors));
        }
    }
#endif

    /// <summary>Lambda bodies that bind under any parameter type, so a competing overload stays applicable.</summary>
    internal static class Sink
    {
        public static void Take(object value) => GC.KeepAlive(value);

        public static bool Keep(object value) => value != null;

        public static T Same<T>(T value) => value;
    }
}
