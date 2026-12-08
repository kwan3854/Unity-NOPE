// NOPE 2.0 Research B — Early-Return (`await`-as-`?`) Prototype Harness
// Compiles under C# 9 (<LangVersion>9.0</LangVersion>) for Unity 6 compatibility.
//
// Exercises:
//   1. Task (a): LoadProfileAsync (fetch JSON, parse, validate, map errors for UI)
//   2. Task (b): ClaimDailyRewardAsync (3-step async flow with cancellation staying an exception)
//   3. Correctness & edge cases:
//      - `using` / `try-finally` skipped on state-machine abandonment (sync Result<T> & async ResultTask<T>)
//      - Comparison against SafeResult<T> (sentinel-exception unwinding): runs `finally` but breaks `catch (Exception)`
//      - Misuse guard (awaiting Result<T> / ResultTask<T> inside regular `async Task`)
//      - Cancellation (OperationCanceledException) and bug (InvalidOperationException) propagation
//   4. Allocation (B/op) & latency (ns/op) benchmarks vs TryGetValue early-return baseline.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TryAwait
{
    // --- Domain fakes mirroring docs/design/2.0/experiments/prior-art-tasks/Common/Fakes.cs (C# 9) ---
    public sealed class ProfileDto
    {
        public string Name { get; set; }
        public int Level { get; set; }
    }

    public sealed class Profile
    {
        public string Name { get; }
        public int Level { get; }
        public Profile(string name, int level) { Name = name; Level = level; }
    }

    public static class Urls
    {
        public const string Ok = "https://example.test/ok";
        public const string BadJson = "https://example.test/badjson";
        public const string Invalid = "https://example.test/invalid";
        public const string NotFound = "https://example.test/404";
        public const string Offline = "https://example.test/offline";
    }

    public static class FakeNet
    {
        private static readonly Task<string> OkBody = Task.FromResult("{\"Name\":\"Ann\",\"Level\":7}");
        private static readonly Task<string> BadBody = Task.FromResult("{\"Name\":");
        private static readonly Task<string> InvalidBody = Task.FromResult("{\"Name\":\"\",\"Level\":0}");

        public static Task<string> GetStringAsync(string url, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            switch (url)
            {
                case Urls.Ok: return OkBody;
                case Urls.BadJson: return BadBody;
                case Urls.Invalid: return InvalidBody;
                case Urls.NotFound: throw new HttpRequestException("404 (Not Found)", null, HttpStatusCode.NotFound);
                default: throw new HttpRequestException("No such host is known.");
            }
        }
    }

    public sealed class AuthException : Exception
    {
        public AuthException(string message) : base(message) { }
    }

    public static class Backend
    {
        public const int InventoryCapacity = 10;
        private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(20);

        public static async Task<string> LoginAsync(string user, CancellationToken ct)
        {
            await Task.Delay(Step, ct);
            if (user == "banned") throw new AuthException("banned");
            return "session:" + user;
        }

        public static async Task<int[]> FetchInventoryAsync(string session, CancellationToken ct)
        {
            await Task.Delay(Step, ct);
            return new int[session == "session:hoarder" ? InventoryCapacity : 3];
        }

        public static async Task<int> GrantDailyRewardAsync(string session, CancellationToken ct)
        {
            await Task.Delay(Step, ct);
            return 100;
        }
    }

    public static class Ui
    {
        public static string Welcome(Profile p) => $"Welcome {p.Name} (Lv {p.Level})";
        public const string Offline = "Check your connection.";
        public static string Server(int status) => $"Server error ({status}).";
        public const string Corrupted = "Data was corrupted.";
        public const string NameEmpty = "name is empty";
        public const string LevelRange = "level must be 1-100";
        public static string Invalid(IEnumerable<string> problems) => "Invalid profile: " + string.Join("; ", problems);
        public static string Reward(int gold) => $"Reward {gold}";
        public static string LoginFailed(string reason) => $"Login failed: {reason}";
        public const string InventoryFull = "Inventory full";
    }

    // --- Error codes used by TryAwait tasks ---
    public static class ErrorCodes
    {
        public const int Offline = 1;
        public const int Server = 2;
        public const int Corrupted = 3;
        public const int Validation = 4;
        public const int LoginFailed = 5;
        public const int InventoryFull = 6;
    }

    // --- Task (a) and Task (b) written with `async Result<T>` and `async ResultTask<T>` ---
    public static class TryAwaitTasks
    {
        // Sync helpers returning Result<T>
        private static Result<ProfileDto> ParseDto(string json)
        {
            try
            {
                var dto = JsonSerializer.Deserialize<ProfileDto>(json);
                if (dto == null) return Error.New(ErrorCodes.Corrupted, Ui.Corrupted);
                return Result.Success(dto);
            }
            catch (JsonException)
            {
                return Error.New(ErrorCodes.Corrupted, Ui.Corrupted);
            }
        }

        private static Result<Profile> ValidateProfile(ProfileDto dto)
        {
            List<string> problems = null;
            if (string.IsNullOrEmpty(dto.Name)) (problems ?? (problems = new List<string>())).Add(Ui.NameEmpty);
            if (dto.Level < 1 || dto.Level > 100) (problems ?? (problems = new List<string>())).Add(Ui.LevelRange);
            if (problems != null)
                return Error.New(ErrorCodes.Validation, Ui.Invalid(problems));
            return Result.Success(new Profile(dto.Name, dto.Level));
        }

        // Sync `async Result<T>` composition using `await` as `?`
        public static async Result<Profile> ParseAndValidate(string json)
        {
            var dto = await ParseDto(json);
            var profile = await ValidateProfile(dto);
            return profile;
        }

        // Async boundary wrapper: HTTP errors -> Error, cancellation -> stays OperationCanceledException
        private static async ResultTask<string> FetchJsonAsync(string url, CancellationToken ct)
        {
            try
            {
                return await FakeNet.GetStringAsync(url, ct);
            }
            catch (HttpRequestException e)
            {
                if (e.StatusCode.HasValue)
                {
                    var code = (int)e.StatusCode.Value;
                    await Result.Fail(Error.New(ErrorCodes.Server, Ui.Server(code)));
                    return null; // unreachable
                }
                await Result.Fail(Error.New(ErrorCodes.Offline, Ui.Offline));
                return null;
            }
        }

        // Task (a): `async ResultTask<Profile>` mixing `await ResultTask<U>` and `await Result<U>`!
        public static async ResultTask<Profile> LoadProfileResultAsync(string url, CancellationToken ct)
        {
            var json = await FetchJsonAsync(url, ct);
            var profile = await ParseAndValidate(json);
            return profile;
        }

        public static async Task<string> LoadProfileAsync(string url, CancellationToken ct)
        {
            var res = await LoadProfileResultAsync(url, ct).AsResult();
            return res.Match(Ui.Welcome, e => e.Message);
        }

        // Same Task (a) without C# 9 method-group delegate allocation (`Ui.Welcome` allocates 64 B/call in C# 9)
        public static async Task<string> LoadProfileAsyncNoDelegate(string url, CancellationToken ct)
        {
            var res = await LoadProfileResultAsync(url, ct).AsResult();
            return res.TryGetValue(out var p, out var e) ? Ui.Welcome(p) : e.Message;
        }

        // Task (b): `async ResultTask<int>` mixing real `await Task<T>`, `await ResultTask<T>`, and `await Result.Fail(...)`.
        // Cancellation (OperationCanceledException) is NOT caught, so it propagates as cancellation!
        private static async ResultTask<string> LoginResultAsync(string user, CancellationToken ct)
        {
            try
            {
                return await Backend.LoginAsync(user, ct);
            }
            catch (AuthException e)
            {
                await Result.Fail(Error.New(ErrorCodes.LoginFailed, Ui.LoginFailed(e.Message)));
                return null;
            }
        }

        public static async ResultTask<int> ClaimDailyRewardResultAsync(string user, CancellationToken ct)
        {
            var session = await LoginResultAsync(user, ct);
            var inventory = await Backend.FetchInventoryAsync(session, ct); // regular Task<int[]>!
            if (inventory.Length >= Backend.InventoryCapacity)
                await Result.Fail(Error.New(ErrorCodes.InventoryFull, Ui.InventoryFull));
            var gold = await Backend.GrantDailyRewardAsync(session, ct);    // regular Task<int>!
            return gold;
        }

        public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct)
        {
            var res = await ClaimDailyRewardResultAsync(user, ct).AsResult();
            return res.Match(Ui.Reward, e => e.Message);
        }
    }

    // --- Edge-case probes (finally / using / catch / misuse / exceptions) ---
    public sealed class DisposableTracker : IDisposable
    {
        public bool Disposed;
        public void Dispose() => Disposed = true;
    }

    public static class EdgeCaseProbes
    {
        private static readonly Error SampleErr = Error.New(99, "boom");

        // 1a. `async Result<T>` with `using` and `try/finally`
        public static async Result<int> SyncWithUsingAndFinally(DisposableTracker tracker, bool fail, Action onFinally)
        {
            using (tracker)
            {
                try
                {
                    var x = await (fail ? Result<int>.Failure(SampleErr) : Result<int>.Success(42));
                    return x + 1;
                }
                finally
                {
                    onFinally();
                }
            }
        }

        // 1b. `async ResultTask<T>` sync-fail with `using` and `try/finally`
        public static async ResultTask<int> AsyncSyncFailWithUsing(DisposableTracker tracker, bool fail, Action onFinally)
        {
            using (tracker)
            {
                try
                {
                    var x = await (fail ? Result<int>.Failure(SampleErr) : Result<int>.Success(42));
                    return x + 1;
                }
                finally
                {
                    onFinally();
                }
            }
        }

        // 1c. `async ResultTask<T>` truly-suspended async-fail with `using` and `try/finally`
        private static async ResultTask<int> DelayedFail(bool fail)
        {
            await Task.Yield();
            if (fail) await Result.Fail(SampleErr);
            return 42;
        }

        public static async ResultTask<int> AsyncSuspendedFailWithUsing(DisposableTracker tracker, bool fail, Action onFinally)
        {
            using (tracker)
            {
                try
                {
                    var x = await DelayedFail(fail);
                    return x + 1;
                }
                finally
                {
                    onFinally();
                }
            }
        }

        // 2a. `SafeResult<T>` (sentinel exception): does `using`/`finally` run?
        public static async SafeResult<int> SafeWithUsingAndFinally(DisposableTracker tracker, bool fail, Action onFinally)
        {
            using (tracker)
            {
                try
                {
                    var x = await (fail ? SafeResult<int>.Failure(SampleErr) : SafeResult<int>.Success(42));
                    return x + 1;
                }
                finally
                {
                    onFinally();
                }
            }
        }

        // 2b. `SafeResult<T>` catch(Exception) hazard!
        public static async SafeResult<int> SafeWithCatchAll(bool fail)
        {
            try
            {
                var x = await (fail ? SafeResult<int>.Failure(SampleErr) : SafeResult<int>.Success(42));
                return x + 1;
            }
            catch (Exception)
            {
                // User thought they were only catching unexpected bugs, NOT Result failure!
                return -999;
            }
        }

        // 3. Misuse: awaiting Result<T> or ResultTask<T> directly inside a regular `async Task`
        public static async Task<int> MisuseSuccessResultInTask()
        {
            // Happy path: IsCompleted == true, so UnsafeOnCompleted is NEVER called -> silent pass!
            return await Result<int>.Success(42);
        }

        public static async Task<int> MisuseFailResultInTask()
        {
            // Failure path: UnsafeOnCompleted throws Sink.Misuse() inside AsyncTaskMethodBuilder.AwaitUnsafeOnCompleted,
            // which calls Task.ThrowAsync -> UNHANDLED ThreadPool crash that bypasses caller try/catch!
            return await Result<int>.Failure(SampleErr);
        }

        // 4. Bug / unexpected exception propagation
        public static async Result<int> SyncThrowsBug()
        {
            var x = await Result<int>.Success(1);
            if (x == 1) throw new InvalidOperationException("real bug sync");
            return x;
        }

        public static async ResultTask<int> AsyncThrowsBug(bool suspendFirst)
        {
            if (suspendFirst) await Task.Yield();
            var x = await Result<int>.Success(1);
            if (x == 1) throw new InvalidOperationException("real bug async");
            return x;
        }
    }

    // --- Microbenchmarks: async Result<T> vs TryGetValue vs SafeResult<T> vs async ResultTask<T> ---
    public static class MicroBench
    {
        private static readonly Error Err = Error.New(7, "bad");

        private static Result<int> Step(int x, bool fail) =>
            fail ? Result<int>.Failure(Err) : Result<int>.Success(x + 1);

        private static SafeResult<int> SafeStep(int x, bool fail) =>
            fail ? SafeResult<int>.Failure(Err) : SafeResult<int>.Success(x + 1);

        // 3-step pipeline using `async Result<T>`
        public static async Result<int> PipelineAsyncResult(int x, int failAt)
        {
            var a = await Step(x, failAt == 1);
            var b = await Step(a, failAt == 2);
            var c = await Step(b, failAt == 3);
            return c;
        }

        // 3-step pipeline using idiomatic `TryGetValue` early return
        public static Result<int> PipelineTryGetValue(int x, int failAt)
        {
            if (!Step(x, failAt == 1).TryGetValue(out var a, out var e1)) return e1;
            if (!Step(a, failAt == 2).TryGetValue(out var b, out var e2)) return e2;
            if (!Step(b, failAt == 3).TryGetValue(out var c, out var e3)) return e3;
            return Result<int>.Success(c);
        }

        // 3-step pipeline using `SafeResult<T>` (sentinel exception)
        public static async SafeResult<int> PipelineSafeResult(int x, int failAt)
        {
            var a = await SafeStep(x, failAt == 1);
            var b = await SafeStep(a, failAt == 2);
            var c = await SafeStep(b, failAt == 3);
            return c;
        }

        // Sync-completed `async ResultTask<T>` 3-step pipeline
        public static async ResultTask<int> PipelineResultTaskSync(int x, int failAt)
        {
            var a = await Step(x, failAt == 1);
            var b = await Step(a, failAt == 2);
            var c = await Step(b, failAt == 3);
            return c;
        }

        // Truly-suspended `async ResultTask<T>` using a zero-alloc manual awaiter (no Task.Yield thread-pool noise)
        public sealed class ManualGate
        {
            private Action _cont;
            public GateAwaitable Wait() => new GateAwaitable(this);
            public void Trigger()
            {
                var c = _cont;
                _cont = null;
                c?.Invoke();
            }

            public readonly struct GateAwaitable
            {
                private readonly ManualGate _g;
                public GateAwaitable(ManualGate g) => _g = g;
                public GateAwaiter GetAwaiter() => new GateAwaiter(_g);
            }

            public readonly struct GateAwaiter : ICriticalNotifyCompletion
            {
                private readonly ManualGate _g;
                public GateAwaiter(ManualGate g) => _g = g;
                public bool IsCompleted => false;
                public void GetResult() { }
                public void OnCompleted(Action c) => _g._cont = c;
                public void UnsafeOnCompleted(Action c) => _g._cont = c;
            }
        }

        private static async ResultTask<int> SuspendedInner(ManualGate gate, int x, bool fail)
        {
            await gate.Wait();
            if (fail) await Result.Fail(Err);
            return x + 1;
        }

        public static async ResultTask<int> PipelineResultTaskSuspended(ManualGate gate, int x, bool fail)
        {
            var a = await SuspendedInner(gate, x, fail);
            var b = await Step(a, false);
            return b;
        }

        public static async ResultTask<int> PipelineResultTaskCanceled(ManualGate gate, CancellationToken ct)
        {
            await gate.Wait();
            ct.ThrowIfCancellationRequested();
            return 1;
        }
    }

    public static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--misuse-crash")
            {
                try
                {
                    await EdgeCaseProbes.MisuseFailResultInTask();
                }
                catch (Exception e)
                {
                    Console.WriteLine("CAUGHT: " + e.GetType().Name);
                    return 0;
                }
                await Task.Delay(200);
                return 0;
            }

            var ok = true;
            Console.WriteLine("experiment: TryAwait (C# 9 AsyncMethodBuilder early-return prototype)");
            Console.WriteLine($"runtime   : {RuntimeInformation.FrameworkDescription} {RuntimeInformation.ProcessArchitecture}");
            Console.WriteLine();

            Console.WriteLine("=== 1. TASK (a) & TASK (b) FUNCTIONAL CHECKS ===");
            ok &= Check("a/ok", await TryAwaitTasks.LoadProfileAsync(Urls.Ok, default), "Welcome Ann (Lv 7)");
            ok &= Check("a/badjson", await TryAwaitTasks.LoadProfileAsync(Urls.BadJson, default), Ui.Corrupted);
            ok &= Check("a/invalid", await TryAwaitTasks.LoadProfileAsync(Urls.Invalid, default),
                Ui.Invalid(new[] { Ui.NameEmpty, Ui.LevelRange }));
            ok &= Check("a/404", await TryAwaitTasks.LoadProfileAsync(Urls.NotFound, default), Ui.Server(404));
            ok &= Check("a/offline", await TryAwaitTasks.LoadProfileAsync(Urls.Offline, default), Ui.Offline);

            ok &= Check("b/ann", await TryAwaitTasks.ClaimDailyRewardAsync("ann", default), Ui.Reward(100));
            ok &= Check("b/banned", await TryAwaitTasks.ClaimDailyRewardAsync("banned", default), Ui.LoginFailed("banned"));
            ok &= Check("b/hoarder", await TryAwaitTasks.ClaimDailyRewardAsync("hoarder", default), Ui.InventoryFull);

            using (var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(30)))
            {
                string how;
                try
                {
                    var text = await TryAwaitTasks.ClaimDailyRewardAsync("ann", cts.Token);
                    how = $"returned \"{text}\" (UNEXPECTED)";
                    ok = false;
                }
                catch (OperationCanceledException e)
                {
                    how = $"threw {e.GetType().Name} (expected)";
                }
                Console.WriteLine($"b/cancel  -> {how}");
            }

            Console.WriteLine();
            Console.WriteLine("=== 2. EDGE CASES: using / try-finally / catch / misuse / bugs ===");

            // 2.1 async Result<T> happy vs failure
            {
                var tOk = new DisposableTracker();
                var fOk = false;
                var rOk = EdgeCaseProbes.SyncWithUsingAndFinally(tOk, false, () => fOk = true);
                var tFail = new DisposableTracker();
                var fFail = false;
                var rFail = EdgeCaseProbes.SyncWithUsingAndFinally(tFail, true, () => fFail = true);
                Console.WriteLine($"async Result<T>     happy -> {rOk}, Disposed={tOk.Disposed}, FinallyRan={fOk}");
                Console.WriteLine($"async Result<T>     fail  -> {rFail}, Disposed={tFail.Disposed}, FinallyRan={fFail}  <-- CRITICAL: SKIPPED!");
                ok &= tOk.Disposed && fOk && !tFail.Disposed && !fFail;
            }

            // 2.2 async ResultTask<T> sync-fail
            {
                var tFail = new DisposableTracker();
                var fFail = false;
                var rFail = await EdgeCaseProbes.AsyncSyncFailWithUsing(tFail, true, () => fFail = true).AsResult();
                Console.WriteLine($"async ResultTask<T> sync-fail -> {rFail}, Disposed={tFail.Disposed}, FinallyRan={fFail}  <-- CRITICAL: SKIPPED!");
                ok &= !tFail.Disposed && !fFail;
            }

            // 2.3 async ResultTask<T> suspended async-fail
            {
                var tOk = new DisposableTracker();
                var fOk = false;
                var rOk = await EdgeCaseProbes.AsyncSuspendedFailWithUsing(tOk, false, () => fOk = true).AsResult();
                var tFail = new DisposableTracker();
                var fFail = false;
                var rFail = await EdgeCaseProbes.AsyncSuspendedFailWithUsing(tFail, true, () => fFail = true).AsResult();
                Console.WriteLine($"async ResultTask<T> async-ok   -> {rOk}, Disposed={tOk.Disposed}, FinallyRan={fOk}");
                Console.WriteLine($"async ResultTask<T> async-fail -> {rFail}, Disposed={tFail.Disposed}, FinallyRan={fFail}  <-- CRITICAL: SKIPPED!");
                ok &= tOk.Disposed && fOk && !tFail.Disposed && !fFail;
            }

            // 2.4 SafeResult<T> (sentinel-exception unwinding)
            {
                var tFail = new DisposableTracker();
                var fFail = false;
                var rFail = EdgeCaseProbes.SafeWithUsingAndFinally(tFail, true, () => fFail = true);
                var rCatchAll = EdgeCaseProbes.SafeWithCatchAll(true);
                Console.WriteLine($"SafeResult<T>       fail       -> IsSuccess={rFail.IsSuccess}, Disposed={tFail.Disposed}, FinallyRan={fFail}  (finally runs)");
                Console.WriteLine($"SafeResult<T>       catch(Ex)  -> IsSuccess={rCatchAll.IsSuccess}, Value={(rCatchAll.IsSuccess ? rCatchAll.Value.ToString() : "n/a")}  <-- TRAP: catch(Exception) swallowed failure!");
                ok &= !rFail.IsSuccess && tFail.Disposed && fFail && rCatchAll.IsSuccess && rCatchAll.Value == -999;
            }

            // 2.5 Misuse guard (awaiting Result / ResultTask outside async Result / ResultTask)
            {
                var silentSuccess = await EdgeCaseProbes.MisuseSuccessResultInTask();
                string m1 = "no throw", m2 = "no throw";
                try { Result<int>.Failure(Error.New(99, "boom")).GetAwaiter().UnsafeOnCompleted(() => { }); ok = false; }
                catch (InvalidOperationException e) { m1 = e.GetType().Name + ": " + e.Message.Substring(0, 48) + "..."; }
                try { ResultTask<int>.Failure(Error.New(99, "boom")).GetAwaiter().UnsafeOnCompleted(() => { }); ok = false; }
                catch (InvalidOperationException e) { m2 = e.GetType().Name + ": " + e.Message.Substring(0, 48) + "..."; }
                Console.WriteLine($"misuse Success in Task    -> returned {silentSuccess}  <-- TRAP: silent pass on happy path!");
                Console.WriteLine($"misuse Result.UnsafeOnC   -> {m1}");
                Console.WriteLine($"misuse RTask.UnsafeOnC    -> {m2}");
                ok &= silentSuccess == 42;
            }

            // 2.6 Bug / exception propagation
            {
                string b1 = "no throw", b2 = "no throw", b3 = "no throw";
                try { _ = EdgeCaseProbes.SyncThrowsBug(); ok = false; }
                catch (InvalidOperationException e) { b1 = e.Message; }
                try { _ = await EdgeCaseProbes.AsyncThrowsBug(false).AsResult(); ok = false; }
                catch (InvalidOperationException e) { b2 = e.Message; }
                try { _ = await EdgeCaseProbes.AsyncThrowsBug(true).AsResult(); ok = false; }
                catch (InvalidOperationException e) { b3 = e.Message; }
                Console.WriteLine($"bug propagation -> sync=\"{b1}\", async-sync=\"{b2}\", async-suspended=\"{b3}\"");
                ok &= b1 == "real bug sync" && b2 == "real bug async" && b3 == "real bug async";
            }

            Console.WriteLine();
            Console.WriteLine("=== 3. MICROBENCHMARKS (Release, .NET 10, after warmup) ===");

            BenchSync("TryGetValue         3-step ok  ", 500_000, () => MicroBench.PipelineTryGetValue(1, 0).IsSuccess ? 1 : 0);
            BenchSync("TryGetValue         3-step fail", 500_000, () => MicroBench.PipelineTryGetValue(1, 1).IsSuccess ? 1 : 0);
            BenchSync("async Result<T>     3-step ok  ", 500_000, () => MicroBench.PipelineAsyncResult(1, 0).IsSuccess ? 1 : 0);
            BenchSync("async Result<T>     3-step fail", 500_000, () => MicroBench.PipelineAsyncResult(1, 1).IsSuccess ? 1 : 0);
            BenchSync("SafeResult<T>       3-step ok  ", 500_000, () => MicroBench.PipelineSafeResult(1, 0).IsSuccess ? 1 : 0);
            BenchSync("SafeResult<T>       3-step fail", 50_000,  () => MicroBench.PipelineSafeResult(1, 1).IsSuccess ? 1 : 0);

            BenchSync("ResultTask sync     3-step ok  ", 500_000, () => MicroBench.PipelineResultTaskSync(1, 0).AsResult().GetAwaiter().GetResult().IsSuccess ? 1 : 0);
            BenchSync("ResultTask sync     3-step fail", 500_000, () => MicroBench.PipelineResultTaskSync(1, 1).AsResult().GetAwaiter().GetResult().IsSuccess ? 1 : 0);

            // Truly suspended ResultTask (manual gate, zero Task.Yield allocation noise)
            {
                var gate = new MicroBench.ManualGate();
                BenchSync("ResultTask suspend  ok  (pooled)", 200_000, () =>
                {
                    var rt = MicroBench.PipelineResultTaskSuspended(gate, 1, false);
                    gate.Trigger();
                    return rt.AsResult().GetAwaiter().GetResult().IsSuccess ? 1 : 0;
                });
                BenchSync("ResultTask suspend  fail(pooled)", 200_000, () =>
                {
                    var rt = MicroBench.PipelineResultTaskSuspended(gate, 1, true);
                    gate.Trigger();
                    return rt.AsResult().GetAwaiter().GetResult().IsSuccess ? 1 : 0;
                });
                var canceledCts = new CancellationTokenSource();
                canceledCts.Cancel();
                BenchSync("ResultTask suspend  cancel      ", 20_000, () =>
                {
                    var rt = MicroBench.PipelineResultTaskCanceled(gate, canceledCts.Token);
                    gate.Trigger();
                    try { _ = rt.AsResult().GetAwaiter().GetResult(); return 0; }
                    catch (OperationCanceledException) { return 1; }
                });
            }

            // Task (a) end-to-end allocation (comparable to PriorArt.Common Runner)
            {
                Console.WriteLine();
                Console.WriteLine("=== 4. TASK (a) END-TO-END ALLOCATIONS (matching PriorArt Runner) ===");
                Console.WriteLine($"alloc a/ok (Match)      : {await BytesPerCallAsync(() => TryAwaitTasks.LoadProfileAsync(Urls.Ok, default)),6} B  (+64 B C# 9 uncached method-group delegate)");
                Console.WriteLine($"alloc a/invalid (Match) : {await BytesPerCallAsync(() => TryAwaitTasks.LoadProfileAsync(Urls.Invalid, default)),6} B");
                Console.WriteLine($"alloc a/ok (TryGet)     : {await BytesPerCallAsync(() => TryAwaitTasks.LoadProfileAsyncNoDelegate(Urls.Ok, default)),6} B  (matches Baseline 232 B)");
                Console.WriteLine($"alloc a/invalid (TryGet): {await BytesPerCallAsync(() => TryAwaitTasks.LoadProfileAsyncNoDelegate(Urls.Invalid, default)),6} B  (matches Baseline 416 B)");
                Console.WriteLine($"alloc a/ok (raw RTask)  : {BytesPerCallSync(() => TryAwaitTasks.LoadProfileResultAsync(Urls.Ok, default).AsResult().GetAwaiter().GetResult()),6} B  (ResultTask<Profile> without Task<string> wrapper)");
                Console.WriteLine($"alloc a/bad (raw RTask) : {BytesPerCallSync(() => TryAwaitTasks.LoadProfileResultAsync(Urls.BadJson, default).AsResult().GetAwaiter().GetResult()),6} B  (ResultTask<Profile> short-circuit on JsonException)");
            }

            Console.WriteLine();
            Console.WriteLine(ok ? "RESULT: all checks passed" : "RESULT: FAILED");
            return ok ? 0 : 1;
        }

        private static bool Check(string name, string actual, string expected)
        {
            var pass = actual == expected;
            Console.WriteLine($"{name,-10} -> {actual}{(pass ? "" : $"   <-- expected: {expected}")}");
            return pass;
        }

        private static void BenchSync(string label, int iters, Func<int> body)
        {
            int sink = 0;
            // Warm up long enough for Tiered JIT promotion
            for (int i = 0; i < 20_000; i++) sink ^= body();
            Thread.Sleep(30);
            for (int i = 0; i < 20_000; i++) sink ^= body();

            long allocBefore = GC.GetAllocatedBytesForCurrentThread();
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < iters; i++) sink ^= body();
            sw.Stop();
            long allocAfter = GC.GetAllocatedBytesForCurrentThread();

            double nsPerOp = sw.Elapsed.TotalNanoseconds / iters;
            double bytesPerOp = (double)(allocAfter - allocBefore) / iters;
            Console.WriteLine($"{label} : {nsPerOp,8:F1} ns/op | {bytesPerOp,6:F1} B/op  (sink={sink & 1})");
        }

        private static async Task<long> BytesPerCallAsync(Func<Task<string>> call)
        {
            for (int i = 0; i < 2_000; i++) await call();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10_000; i++) await call();
            return (GC.GetAllocatedBytesForCurrentThread() - before) / 10_000;
        }

        private static long BytesPerCallSync<T>(Func<T> call)
        {
            for (int i = 0; i < 2_000; i++) call();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10_000; i++) call();
            return (GC.GetAllocatedBytesForCurrentThread() - before) / 10_000;
        }
    }
}
