// Behaviour checks that run inside the player before the timed rows. Lines are "PASS", "FAIL" or "INFO".
// INFO lines record what CFE 3.7.0 does in the same situation; they are observations, not requirements.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE;
using NOPE.Unity;
using NopeCompanion;
using UnityEngine;
using Cfe = CSharpFunctionalExtensions;

namespace ProtoBench
{
    [Serializable]
    public sealed class SaveData
    {
        public string name;
        public int level;
        public Maybe<int> lastSlot;
        public Maybe<string> nickname;
        public Maybe<int> unset;
        public SerializableMaybe<int> companionSlot;
    }

    public sealed class Correctness
    {
        public readonly List<string> Lines = new List<string>();
        public int Failures;
        public bool Done;

        private void Check(string name, bool pass, string detail = null)
        {
            if (!pass) Failures++;
            Lines.Add((pass ? "PASS " : "FAIL ") + name + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]"));
        }

        private void Info(string name, string detail) => Lines.Add("INFO " + name + "  [" + detail + "]");

        private static int ThrowCanceled() => throw new OperationCanceledException();
        private static int ThrowInvalid() => throw new InvalidOperationException("boom");

        // ------------------------------------------------------------------ synchronous checks
        public void RunSync()
        {
            try
            {
                RunSyncCore();
            }
            catch (Exception e)
            {
                Failures++;
                Lines.Add("FAIL synchronous checks threw " + e.GetType().Name + ": " + e.Message);
            }
        }

        private void RunSyncCore()
        {
            // default(Result)
            Result<int, Error> own = default;
            Check("own default(Result<int, Error>) is a failure with ErrorKind.Uninitialized",
                own.IsFailure && own.TryGetError(out Error de) && de.Kind == ErrorKind.Uninitialized);
            Cfe.Result<int, Error> cfe = default;
            Info("CFE default(Result<int, Error>)", "IsSuccess = " + cfe.IsSuccess + ", IsFailure = " + cfe.IsFailure
                + (cfe.IsSuccess ? ", Value = " + cfe.Value : ""));

            // Try and cancellation
            bool ownRethrew = false;
            try { Result.Try(ThrowCanceled); }
            catch (OperationCanceledException) { ownRethrew = true; }
            Check("own Result.Try lets OperationCanceledException through", ownRethrew);

            string cfeTry;
            try
            {
                Cfe.Result<int> r = Cfe.Result.Try(ThrowCanceled);
                cfeTry = "returned a Result: IsFailure = " + r.IsFailure + (r.IsFailure ? ", Error = \"" + r.Error + "\"" : "");
            }
            catch (OperationCanceledException) { cfeTry = "threw OperationCanceledException"; }
            Info("CFE Result.Try(() => throw new OperationCanceledException())", cfeTry);

            bool companionRethrew = false;
            try { UnityResult.Try(ThrowCanceled); }
            catch (OperationCanceledException) { companionRethrew = true; }
            Check("Companion UnityResult.Try (CFE types) lets OperationCanceledException through", companionRethrew);

            Result<int, Error> thrown = Result.Try(ThrowInvalid);
            Check("own Result.Try turns an exception into a failure that keeps the exception",
                thrown.TryGetError(out Error te) && te.Exception is InvalidOperationException, te.ToString());

            // Error creation site in this (release) player
            Error site = Error.New("probe.site", "where am I", ErrorKind.Invalid);
            Check("Error records file name and line in this player", site.FileName == "Correctness.cs" && site.Line > 0, site.ToString());
            Info("Error.File (the string the compiler embedded)", Sanitize(site.File));
            string trace = Environment.StackTrace ?? "";
            Info("Environment.StackTrace has file names in this player", (trace.Contains("Correctness.cs") ? "yes" : "no"));

            // Adapters, synchronous
            Check("Json.Parse: valid text", Json.Parse<SaveData>("{\"name\":\"Ann\",\"level\":7}").TryGetValue(out SaveData sd) && sd.name == "Ann" && sd.level == 7);
            Check("Json.Parse: empty text is a failure", Json.Parse<SaveData>("").TryGetError(out Error je) && je.Is("json.empty") && je.Kind == ErrorKind.Corrupt);
            Check("Json.Parse: broken text is a failure", Json.Parse<SaveData>("{\"name\":").TryGetError(out Error js) && js.Is("json.syntax"), js.ToString());
            Check("Companion CfeJson.Parse: broken text is a failure (CFE Result)", CfeJson.Parse<SaveData>("{\"name\":").TryGetError(out Error cjs) && cjs.Is("json.syntax"));

            string dir = Path.Combine(Application.temporaryCachePath, "nope-proto");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "save.json");
            if (File.Exists(path)) File.Delete(path);
            Check("SaveFiles.ReadText: a missing file is NotFound", SaveFiles.ReadText(path).TryGetError(out Error missing) && missing.Kind == ErrorKind.NotFound);
            Check("SaveFiles.WriteText then ReadText", SaveFiles.WriteText(path, "{\"name\":\"Bo\",\"level\":3}").IsSuccess
                && SaveFiles.ReadText(path).TryGetValue(out string text) && text.Contains("Bo"));

            // Serialization of Maybe in the player
            var data = new SaveData { name = "Ann", level = 7, lastSlot = 2, nickname = "A", companionSlot = Cfe.Maybe<int>.From(5) };
            string json = JsonUtility.ToJson(data);
            SaveData back = JsonUtility.FromJson<SaveData>(json);
            Check("own Maybe<T> round-trips through JsonUtility",
                back.lastSlot.TryGetValue(out int slot) && slot == 2 && back.nickname.TryGetValue(out string nick) && nick == "A" && !back.unset.HasValue, json);
            Cfe.Maybe<int> companionBack = back.companionSlot;
            Check("Companion SerializableMaybe<T> round-trips through JsonUtility and converts to CFE Maybe",
                companionBack.HasValue && companionBack.Value == 5);
        }

        // ------------------------------------------------------------------ destroyed objects (needs frames)
        private static string Row(string when, Maybe<GameObject> own, Cfe.Maybe<GameObject> cfe, GameObject raw)
            => when + ": own HasValue = " + own.HasValue + ", CFE HasValue = " + cfe.HasValue
               + ", CFE + TryGetAlive = " + cfe.TryGetAlive(out _) + ", Unity (go != null) = " + (raw != null);

        public async UniTaskVoid RunAsync(CancellationToken quit)
        {
            try
            {
                await DestroyedObjects();
                await AsyncChecks();
            }
            catch (Exception e)
            {
                Failures++;
                Lines.Add("FAIL correctness run threw " + e.GetType().Name + ": " + e.Message);
            }
            Done = true;
        }

        private async UniTask DestroyedObjects()
        {
            // Concrete type, Destroy: alive in the same frame, dead in the next.
            var go = new GameObject("victim");
            Maybe<GameObject> own = go;
            Cfe.Maybe<GameObject> cfe = Cfe.Maybe<GameObject>.From(go);
            UnityEngine.Object.Destroy(go);
            Check("Destroy, same frame: the object is still alive and own Maybe has a value", own.HasValue && go != null, Row("same frame", own, cfe, go));
            await UniTask.Yield(PlayerLoopTiming.Update);
            await UniTask.Yield(PlayerLoopTiming.Update);
            Check("Destroy, next frame: own Maybe<GameObject>.HasValue is false", !own.HasValue && !own.TryGetValue(out _), Row("next frame", own, cfe, go));
            Check("Destroy, next frame: own Maybe equals None", own == Maybe<GameObject>.None);
            Info("CFE Maybe<GameObject> of a destroyed object", "HasValue = " + cfe.HasValue + "; with Companion TryGetAlive = " + cfe.TryGetAlive(out _));
            Check("Companion TryGetAlive sees the destroyed object", !cfe.TryGetAlive(out _));
            Check("own Maybe.From(destroyed object) is None", !Maybe.From(go).HasValue);
            Info("CFE Maybe.From(destroyed object)", "HasValue = " + Cfe.Maybe<GameObject>.From(go).HasValue);
            Check("Companion AliveOrNone(destroyed object) is None", !UnityMaybe.AliveOrNone(go).HasValue);

            // Through an interface and through object, DestroyImmediate.
            var host = new GameObject("victim2");
            ProbeBehaviour behaviour = host.AddComponent<ProbeBehaviour>();
            Maybe<IProbe> viaInterface = Maybe.From<IProbe>(behaviour);
            Maybe<object> viaObject = Maybe.From<object>(behaviour);
            Cfe.Maybe<IProbe> cfeInterface = Cfe.Maybe<IProbe>.From(behaviour);
            bool before = viaInterface.HasValue && viaObject.HasValue;
            UnityEngine.Object.DestroyImmediate(host);
            Check("DestroyImmediate: own Maybe<IProbe> and Maybe<object> lose the value at once",
                before && !viaInterface.HasValue && !viaObject.HasValue,
                "own Maybe<IProbe> = " + viaInterface.HasValue + ", own Maybe<object> = " + viaObject.HasValue + ", CFE Maybe<IProbe> = " + cfeInterface.HasValue);
            Check("engine-free check agrees (interface, object, concrete)",
                UnityNullEngineFree.IsDead<IProbe>(behaviour) && UnityNullEngineFree.IsDead<object>(behaviour) && UnityNullEngineFree.IsDead(go)
                && !UnityNullEngineFree.IsDead("text") && !UnityNullEngineFree.IsDead<object>(new object()));

            // A Maybe of a plain C# object is not affected.
            Maybe<string> text = "x";
            Check("own Maybe<string> keeps its value", text.HasValue);
        }

        private sealed class Flag : IDisposable
        {
            public bool Disposed;
            public void Dispose() => Disposed = true;
        }

        private static async UniTask<Result<int, Error>> GuardWithCleanup(bool fail, Flag disposable, int[] finallyRuns)
        {
            using (disposable)
            {
                try
                {
                    await UniTask.Yield();
                    if (!(await Step(fail)).TryGetValue(out int v, out Error e)) return e.WithContext("guard with cleanup");
                    return v;
                }
                finally
                {
                    finallyRuns[0]++;
                }
            }
        }

        private static async Awaitable<Result<int, Error>> GuardWithCleanupAwaitable(bool fail, Flag disposable, int[] finallyRuns)
        {
            using (disposable)
            {
                try
                {
                    await Awaitable.NextFrameAsync();
                    if (!(await StepAwaitable(fail)).TryGetValue(out int v, out Error e)) return e;
                    return v;
                }
                finally
                {
                    finallyRuns[0]++;
                }
            }
        }

        private static async UniTask<Result<int, Error>> Step(bool fail)
        {
            await UniTask.Yield();
            if (fail) return Error.New("step.failed", null, ErrorKind.Invalid);
            return 1;
        }

        private static async Awaitable<Result<int, Error>> StepAwaitable(bool fail)
        {
            await Awaitable.NextFrameAsync();
            if (fail) return Error.New("step.failed", null, ErrorKind.Invalid);
            return 1;
        }

        private async UniTask AsyncChecks()
        {
            // The guard's early return is an ordinary return: using and finally run.
            var flag = new Flag();
            var runs = new int[1];
            Result<int, Error> r = await GuardWithCleanup(true, flag, runs);
            Check("async UniTask guard: early return disposes `using` and runs `finally`",
                r.IsFailure && flag.Disposed && runs[0] == 1, r.TryGetError(out Error ge) ? ge.ToString() : "");
            flag = new Flag();
            runs[0] = 0;
            Result<int, Error> ra = await GuardWithCleanupAwaitable(true, flag, runs);
            Check("async Awaitable guard: early return disposes `using` and runs `finally`", ra.IsFailure && flag.Disposed && runs[0] == 1);
            Result<int, Error> ok = await GuardWithCleanupAwaitable(false, new Flag(), runs);
            Check("Awaitable<Result<int, Error>> carries a success across a real suspension", ok.TryGetValue(out int one) && one == 1);

            // UniTask boundary
            Result<int, Error> faulted = await UniTaskResult.Try<int>(async () =>
            {
                await UniTask.Yield();
                throw new InvalidOperationException("late");
            });
            Check("UniTaskResult.Try: an exception after a suspension becomes a failure", faulted.TryGetError(out Error fe) && fe.Exception is InvalidOperationException);

            using (var cts = new CancellationTokenSource())
            {
                CancellationToken token = cts.Token;
                bool threw = false;
                UniTask<Result<int, Error>> pending = UniTaskResult.Try<int>(async () =>
                {
                    await UniTask.Delay(10000, cancellationToken: token);
                    return 1;
                });
                cts.Cancel();
                try { await pending; }
                catch (OperationCanceledException) { threw = true; }
                Check("UniTaskResult.Try: cancellation stays an OperationCanceledException", threw);
            }

            using (var cts = new CancellationTokenSource())
            {
                CancellationToken token = cts.Token;
                UniTask<Result<int, Error>> pending = UniTaskResult.Try<int>(async () =>
                {
                    await UniTask.Delay(10000, cancellationToken: token);
                    return 1;
                }).CancellationAsError();
                cts.Cancel();
                Result<int, Error> canceled = await pending;
                Check("CancellationAsError: the explicit opt-in returns Error.Canceled without a throw reaching the caller",
                    canceled.TryGetError(out Error ce) && ce.IsCanceled);
            }

            // Adapters that need frames
            Result<TextAsset, Error> asset = await Assets.Load<TextAsset>("proto_hello");
            Check("Assets.Load: an existing Resources asset", asset.TryGetValue(out TextAsset ta) && ta.text.Contains("hello"));
            Result<TextAsset, Error> noAsset = await Assets.Load<TextAsset>("proto_missing");
            Check("Assets.Load: a missing asset is NotFound, with the caller's line", noAsset.TryGetError(out Error ae) && ae.Kind == ErrorKind.NotFound && ae.FileName == "Correctness.cs", ae.ToString());

            string url = "file://" + Path.Combine(Application.streamingAssetsPath, "buildinfo.txt");
            Result<string, Error> http = await Http.GetText(url);
            Check("Http.GetText: file:// URL of an existing file", http.TryGetValue(out string body) && body.Contains("Unity"), http.TryGetError(out Error he) ? he.ToString() : "");
            Result<string, Error> httpMissing = await Http.GetText(url + ".missing");
            Check("Http.GetText: an unreachable URL is a failure value", httpMissing.IsFailure, httpMissing.TryGetError(out Error hm) ? Sanitize(hm.ToString()) : "");

            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                bool threw = false;
                try { await Http.GetText(url, cts.Token); }
                catch (OperationCanceledException) { threw = true; }
                Check("Http.GetText: a cancelled token is an OperationCanceledException, not a failure value", threw);
            }

            // A local listener that accepts the connection and never answers: the request stays in flight until aborted.
            var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
                using (var cts = new CancellationTokenSource())
                {
                    bool threw = false;
                    Awaitable<Result<string, Error>> request = Http.GetText("http://127.0.0.1:" + port + "/never", cts.Token);
                    await UniTask.DelayFrame(3);
                    cts.Cancel();
                    float start = Time.realtimeSinceStartup;
                    try { await request; }
                    catch (OperationCanceledException) { threw = true; }
                    Check("Http.GetText: cancelling a request in flight aborts it and throws OperationCanceledException",
                        threw && Time.realtimeSinceStartup - start < 5f, "returned " + (Time.realtimeSinceStartup - start).ToString("F2") + " s after the cancel");
                }
            }
            finally
            {
                listener.Stop();
            }
        }

        private static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return string.IsNullOrEmpty(home) ? text : text.Replace(home, "~");
        }
    }
}
