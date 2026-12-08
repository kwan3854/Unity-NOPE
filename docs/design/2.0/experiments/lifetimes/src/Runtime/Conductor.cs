// Runs the probe groups inside a play session (Editor play mode or player).
// Editor: the driver (Editor/Driver.cs) sets LIFETIMES_SESSION / LIFETIMES_PLAN before entering play mode and
// installs ExitHook (EditorApplication.ExitPlaymode). Player: -lifetimesLog <file> on the command line; plan "player"
// runs everything and ends with Application.Quit().
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Lifetimes
{
    public sealed class Conductor : MonoBehaviour
    {
        public static volatile string Phase = "none";
        public static Action ExitHook;
        public static string ExitHookName = "none";
        public static volatile string RequestArm;
        public static int TraceFrames;

        static int s_boots;
        static bool s_staticHooks;
        static bool s_havePrevExit;
        static CancellationToken s_prevExit;
        static string s_prevExitSession;

#if ENABLE_IL2CPP
        public const string Backend = "IL2CPP";
#elif ENABLE_CORECLR
        public const string Backend = "CoreCLR";
#else
        public const string Backend = "Mono";
#endif

        static string Env(string name, string fallback)
        {
            string v = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(v) ? fallback : v;
        }

        static string ExitState()
        {
            var t = Application.exitCancellationToken;
            string same = s_havePrevExit ? (t == s_prevExit ? "same-as-" + s_prevExitSession : "new-vs-" + s_prevExitSession) : "first-seen";
            return "exitTokenCancelled=" + t.IsCancellationRequested + " exitToken=" + same;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void OnSubsystemRegistration()
        {
            L.MainThreadId = Thread.CurrentThread.ManagedThreadId;
            if (!L.Enabled) return;
            s_boots++;
            L.Session = Env("LIFETIMES_SESSION", "player");
            L.W("boot", "-", "SubsystemRegistration", "boots=" + s_boots + " phase=" + Phase + " " + ExitState());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OnBeforeSceneLoad()
        {
            if (!L.Enabled) return;
            L.W("boot", "-", "BeforeSceneLoad", ExitState());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!L.Enabled) return;
            L.W("boot", "-", "AfterSceneLoad", ExitState());
            var exit = Application.exitCancellationToken;
            s_prevExit = exit;
            s_havePrevExit = true;
            s_prevExitSession = L.Session;
            string registeredIn = L.Session;
            exit.Register(() => L.W("signal", "exit-token", "callback", "registered-in=" + registeredIn));

            if (!s_staticHooks)
            {
                s_staticHooks = true;
                Application.quitting += () => L.W("signal", "Application", "quitting", ExitState());
                Application.unloading += () => L.W("signal", "Application", "unloading", ExitState());
                Application.wantsToQuit += () =>
                {
                    L.W("signal", "Application", "wantsToQuit", ExitState());
                    return true;
                };
                TaskScheduler.UnobservedTaskException += (s, e) =>
                    L.W("signal", "TaskScheduler", "UnobservedTaskException", L.Describe(e.Exception?.InnerException ?? e.Exception));
#if !UNITY_EDITOR
                Application.logMessageReceivedThreaded += (cond, stack, type) => L.W("console", type.ToString(), "log", cond);
#endif
            }

            if (!Application.isEditor)
            {
                ExitHook = Application.Quit;
                ExitHookName = "Application.Quit()";
            }

            string plan = Env("LIFETIMES_PLAN", "player");
            var go = new GameObject("Conductor");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<Conductor>();
            c.StartCoroutine(c.Run(plan));
        }

        IEnumerator Run(string plan)
        {
            yield return null;
            yield return null;
            L.W("env", "-", "runtime",
                "unity=" + Application.unityVersion + " backend=" + Backend + " framework=" + RuntimeInformation.FrameworkDescription +
                " editor=" + Application.isEditor + " debugBuild=" + Debug.isDebugBuild + " platform=" + Application.platform +
                " unitask=" + typeof(UniTask).Assembly.GetName().Version + " plan=" + plan + " boots=" + s_boots);
            if (plan == "observe")
            {
                Phase = "observing";
                yield break;
            }
            Phase = "running";
            yield return Signals();
            yield return Api();
            yield return Group("a-destroy", "Destroy(gameObject)");
            yield return Group("a2-destroyimmediate", "DestroyImmediate(gameObject)");
            yield return Group("b-deactivate", "gameObject.SetActive(false)");
            yield return Group("c1-loadscene-single", "SceneManager.LoadScene(Empty, Single)");
            yield return Group("c2-unloadsceneasync", "SceneManager.UnloadSceneAsync(scene)");
            yield return Uncaught();
            Phase = "matrix-done";
            L.W("phase", "-", "matrix-done", "");
            if (plan == "player")
            {
                yield return WaitRealtime(0.2f);
                Arm("f-quit");
            }
        }

        void Update()
        {
            if (TraceFrames > 0) L.W("trace", "-", "Update", "");
            string req = RequestArm;
            if (req != null)
            {
                RequestArm = null;
                Arm(req);
            }
        }

        void LateUpdate()
        {
            if (TraceFrames > 0)
            {
                L.W("trace", "-", "LateUpdate", "");
                TraceFrames--;
            }
        }

        void OnApplicationQuit() => L.W("signal", "Conductor", "OnApplicationQuit", ExitState());
        void OnDisable() => L.W("signal", "Conductor", "OnDisable", ExitState());
        void OnDestroy() => L.W("signal", "Conductor", "OnDestroy", ExitState());

        static IEnumerator WaitRealtime(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        static void Collect(string group)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            L.W(group, "-", "gc-done", "");
        }

        static IEnumerable<Tok> TokensFor(Kind k)
        {
            yield return Tok.None;
            if (!Kinds.TakesToken(k)) yield break;
            yield return Tok.Destroy;
            yield return Tok.Exit;
        }

        // ---------------------------------------------------------------- pending-await matrix, events a-c

        IEnumerator Group(string g, string evt)
        {
            Scene? scene = null;
            if (g.StartsWith("c2")) scene = SceneManager.CreateScene("Probes-" + g + "-" + s_boots + "-" + L.Domain);
            var probes = new List<AwaitProbe>();
            foreach (var k in Kinds.All)
                foreach (var t in TokensFor(k))
                    probes.Add(AwaitProbe.Create(g, k, t, false, scene));
            var order = OrderProbe.Create(g, "order", scene: scene);
            L.W(g, "-", "begin", "probes=" + probes.Count);
            foreach (var p in probes) p.Begin();
            TraceFrames = 3;
            L.W(g, "-", "event-call", evt);
            switch (g.Substring(0, 2))
            {
                case "a-":
                    foreach (var p in probes) Destroy(p.gameObject);
                    Destroy(order.gameObject);
                    break;
                case "a2":
                    foreach (var p in probes) DestroyImmediate(p.gameObject);
                    DestroyImmediate(order.gameObject);
                    break;
                case "b-":
                    foreach (var p in probes) p.gameObject.SetActive(false);
                    order.gameObject.SetActive(false);
                    break;
                case "c1":
                    SceneManager.LoadScene("Empty", LoadSceneMode.Single);
                    break;
                case "c2":
                    SceneManager.UnloadSceneAsync(scene.Value);
                    break;
            }
            L.W(g, "-", "event-returned", evt);
            yield return WaitRealtime(1.2f);
            Collect(g);
            yield return null;
            L.W(g, "-", "window-end", "");

            // cleanup: nothing below is part of the measurement
            L.Session += "+cleanup";
            foreach (var p in probes)
                if (p != null) Destroy(p.gameObject);
            if (order != null) Destroy(order.gameObject);
            yield return null;
            var unload = new List<AsyncOperation>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.name == Kinds.AdditiveScene && s.isLoaded) unload.Add(SceneManager.UnloadSceneAsync(s));
            }
            foreach (var op in unload)
                while (op != null && !op.isDone) yield return null;
            yield return WaitRealtime(0.1f);
            L.Session = L.Session.Replace("+cleanup", "");
        }

        // ---------------------------------------------------------------- events d, e, f

        public void Arm(string g)
        {
            var probes = new List<AwaitProbe>();
            foreach (var k in Kinds.All)
                foreach (var t in TokensFor(k))
                    probes.Add(AwaitProbe.Create(g, k, t, false));
            foreach (var k in Kinds.LoopKinds)
                foreach (var t in TokensFor(k))
                    probes.Add(AwaitProbe.Create(g, k, t, true));
            OrderProbe.Create(g, "order", exitToken: true);
            L.W(g, "-", "begin", "probes=" + probes.Count + " " + ExitState());
            foreach (var p in probes) p.Begin();
            Phase = "armed";
            TraceFrames = 5;
            L.W(g, "-", "event-call", ExitHookName);
            ExitHook?.Invoke();
            L.W(g, "-", "event-returned", ExitHookName);
        }

        // ---------------------------------------------------------------- uncaught exceptions by return type

        IEnumerator Uncaught()
        {
            // One probe at a time, so that every Console line belongs to exactly one probe.
            const string g = "u-uncaught";
            string[] shapes = { "async-void", "async-Awaitable", "async-Task", "async-UniTaskVoid", "async-UniTask-Forget" };
            foreach (var shape in shapes)
                foreach (var tok in new[] { Tok.None, Tok.Destroy })
                {
                    string cell = shape + "/" + tok;
                    var go = new GameObject("uncaught " + cell);
                    L.W(g, cell, "window-begin", "");
                    go.AddComponent<UncaughtProbe>().Begin(shape, tok);
                    L.W(g, cell, "event-call", "Destroy(gameObject)");
                    Destroy(go);
                    L.W(g, cell, "event-returned", "");
                    yield return WaitRealtime(0.3f);
                    Collect(g);
                    yield return null;
                    yield return null;
                    L.W(g, cell, "window-end", "");
                }
        }

        // ---------------------------------------------------------------- signals

        IEnumerator Signals()
        {
            // S1: Destroy(gameObject)
            string g = "s-destroy";
            var p = OrderProbe.Create(g, "order");
            yield return null;
            TraceFrames = 2;
            L.W(g, "-", "call", "Object.Destroy(gameObject)");
            Destroy(p.gameObject);
            L.W(g, "-", "returned", "");
            yield return null;
            yield return null;

            // S2: DestroyImmediate(gameObject)
            g = "s-destroyimmediate";
            p = OrderProbe.Create(g, "order");
            yield return null;
            L.W(g, "-", "call", "Object.DestroyImmediate(gameObject)");
            DestroyImmediate(p.gameObject);
            L.W(g, "-", "returned", "");
            yield return null;

            // S2b: Destroy(component) only
            g = "s-destroy-component";
            p = OrderProbe.Create(g, "order");
            var keep = p.gameObject;
            yield return null;
            TraceFrames = 2;
            L.W(g, "-", "call", "Object.Destroy(component)");
            Destroy(p);
            L.W(g, "-", "returned", "");
            yield return null;
            yield return null;
            L.W(g, "-", "then", "Object.Destroy(gameObject) of the remaining GameObject");
            Destroy(keep);
            yield return null;
            yield return null;

            // S3: disable, deactivate
            g = "s-disable";
            p = OrderProbe.Create(g, "order");
            yield return null;
            p.enabled = false;
            yield return null;
            yield return null;
            L.W(g, "-", "after-enabled-false", "dctCancelled=" + p.Dct.IsCancellationRequested + " callbackRan=" + p.DctCallbackRan);
            p.enabled = true;
            p.gameObject.SetActive(false);
            yield return null;
            yield return null;
            L.W(g, "-", "after-SetActive-false", "dctCancelled=" + p.Dct.IsCancellationRequested + " callbackRan=" + p.DctCallbackRan);
            p.gameObject.SetActive(true);
            yield return null;
            Destroy(p.gameObject);
            yield return null;
            L.W(g, "-", "after-destroy", "dctCancelled=" + p.Dct.IsCancellationRequested + " callbackRan=" + p.DctCallbackRan);

            // S4: first access after the object was destroyed
            g = "s-access-after-destroy";
            p = OrderProbe.Create(g, "order", accessInAwake: false, uniTask: false);
            yield return null;
            Destroy(p.gameObject);
            yield return null;
            try
            {
                var t = p.destroyCancellationToken;
                L.W(g, "-", "access-ok", "cancelled=" + t.IsCancellationRequested + " canBeCanceled=" + t.CanBeCanceled);
            }
            catch (Exception e)
            {
                L.W(g, "-", "access-threw", L.Describe(e));
            }

            // S4b / S4c: first access inside OnDestroy / inside OnDisable during destruction
            foreach (var where in new[] { "OnDestroy", "OnDisable" })
            {
                g = "s-access-in-" + where.ToLowerInvariant();
                p = OrderProbe.Create(g, "order", accessInAwake: false, uniTask: false,
                    accessInOnDestroy: where == "OnDestroy", accessInOnDisable: where == "OnDisable");
                yield return null;
                L.W(g, "-", "call", "Object.Destroy(gameObject)");
                Destroy(p.gameObject);
                yield return null;
                yield return null;
                L.W(g, "-", "after", "have=" + p.HaveDct + " cancelled=" + (p.HaveDct && p.Dct.IsCancellationRequested) + " callbackRan=" + p.DctCallbackRan);
            }

            // S5: first access from a thread-pool thread
            g = "s-bg-first-access";
            p = OrderProbe.Create(g, "order", accessInAwake: false, uniTask: false);
            yield return null;
            var probe = p;
            string g5 = g;
            var task = Task.Run(() =>
            {
                try
                {
                    var t = probe.destroyCancellationToken;
                    probe.Dct = t;
                    probe.HaveDct = true;
                    L.W(g5, "-", "access-ok", "cancelled=" + t.IsCancellationRequested);
                    t.Register(() =>
                    {
                        probe.DctCallbackRan = true;
                        L.W(g5, "-", "dct-callback", "");
                    });
                }
                catch (Exception e)
                {
                    L.W(g5, "-", "access-threw", L.Describe(e));
                }
            });
            float until = Time.realtimeSinceStartup + 2f;
            while (!task.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
            L.W(g, "-", "task", "completed=" + task.IsCompleted);
            Destroy(p.gameObject);
            yield return null;
            yield return null;
            L.W(g, "-", "after-destroy", "have=" + p.HaveDct + " cancelled=" + (p.HaveDct && p.Dct.IsCancellationRequested) + " callbackRan=" + p.DctCallbackRan);

            // S6: component on a GameObject that was never active (no Awake, no OnDestroy)
            g = "s-never-active";
            p = OrderProbe.Create(g, "order", accessInAwake: false, uniTask: false, active: false);
            p.Hook("conductor, GameObject never active");
            p.HookUniTask();
            yield return null;
            L.W(g, "-", "call", "Object.Destroy(gameObject)");
            TraceFrames = 3;
            Destroy(p.gameObject);
            L.W(g, "-", "returned", "");
            yield return WaitRealtime(0.5f);
            L.W(g, "-", "after", "dctCancelled=" + p.Dct.IsCancellationRequested + " callbackRan=" + p.DctCallbackRan);
            yield return null;
        }

        // ---------------------------------------------------------------- Awaitable API

        static readonly string[] Factories =
            { "NextFrameAsync", "WaitForSecondsAsync(0.3)", "EndOfFrameAsync", "FixedUpdateAsync", "FromAsyncOperation(UnityWebRequest)" };

        static Awaitable Make(int f, CancellationToken ct, List<UnityWebRequest> reqs)
        {
            switch (f)
            {
                case 0: return Awaitable.NextFrameAsync(ct);
                case 1: return Awaitable.WaitForSecondsAsync(0.3f, ct);
                case 2: return Awaitable.EndOfFrameAsync(ct);
                case 3: return Awaitable.FixedUpdateAsync(ct);
                default:
                    var r = UnityWebRequest.Get(Kinds.Url);
                    reqs.Add(r);
                    return Awaitable.FromAsyncOperation(r.SendWebRequest(), ct);
            }
        }

        static string Ctx()
        {
            var c = SynchronizationContext.Current;
            return "ctx=" + (c == null ? "null" : c.GetType().Name);
        }

        static async void Waiter(Awaitable aw, string g, string c, bool[] done)
        {
            L.W(g, c, "await", "");
            try
            {
                await aw;
                L.W(g, c, "resumed", Ctx());
            }
            catch (Exception e)
            {
                L.W(g, c, "threw", L.Describe(e) + " " + Ctx());
            }
            done[0] = true;
        }

        IEnumerator Api()
        {
            const string g = "api";
            string[] modes = { "no-token", "pre-cancelled", "cancel-main", "Awaitable.Cancel", "cancel-threadpool" };
            for (int f = 0; f < Factories.Length; f++)
                foreach (var mode in modes)
                    yield return ApiCase(g, Factories[f] + "/" + mode, mode, f);

            var done = new bool[1];
            ThreadHop(done);
            float until = Time.realtimeSinceStartup + 2f;
            while (!done[0] && Time.realtimeSinceStartup < until) yield return null;
            if (!done[0]) L.W(g, "thread-hop", "no-continuation", "within 2 s");

            done[0] = false;
            DoubleSequential(done);
            until = Time.realtimeSinceStartup + 2f;
            while (!done[0] && Time.realtimeSinceStartup < until) yield return null;
            if (!done[0]) L.W(g, "double-await-sequential", "no-continuation", "within 2 s");

            done[0] = false;
            StaleAfterReuse(done);
            until = Time.realtimeSinceStartup + 2f;
            while (!done[0] && Time.realtimeSinceStartup < until) yield return null;
            if (!done[0]) L.W(g, "stale-await-after-reuse", "no-continuation", "within 2 s");

            var d1 = new bool[1];
            var d2 = new bool[1];
            var shared = Awaitable.WaitForSecondsAsync(0.2f);
            Waiter(shared, g, "double-await-concurrent/waiter-1", d1);
            Waiter(shared, g, "double-await-concurrent/waiter-2", d2);
            yield return WaitRealtime(1.0f);
            L.W(g, "double-await-concurrent", "after-1s", "waiter1Done=" + d1[0] + " waiter2Done=" + d2[0]);
        }

        IEnumerator ApiCase(string g, string c, string mode, int f)
        {
            var done = new bool[1];
            var cts = new CancellationTokenSource();
            var reqs = new List<UnityWebRequest>();
            Awaitable aw = null;
            if (mode == "pre-cancelled") cts.Cancel();
            L.W(g, c, "factory-call", "");
            try
            {
                aw = Make(f, mode == "no-token" ? CancellationToken.None : cts.Token, reqs);
                L.W(g, c, "factory-returned", "isCompleted=" + aw.IsCompleted);
            }
            catch (Exception e)
            {
                L.W(g, c, "factory-threw", L.Describe(e));
                done[0] = true;
            }
            if (aw != null) Waiter(aw, g, c, done);
            if (aw != null && !done[0])
            {
                switch (mode)
                {
                    case "cancel-main":
                        L.W(g, c, "cancel-call", "cts.Cancel() on main thread");
                        cts.Cancel();
                        L.W(g, c, "cancel-returned", "");
                        break;
                    case "Awaitable.Cancel":
                        L.W(g, c, "cancel-call", "awaitable.Cancel()");
                        try { aw.Cancel(); }
                        catch (Exception e) { L.W(g, c, "cancel-threw", L.Describe(e)); }
                        L.W(g, c, "cancel-returned", "");
                        break;
                    case "cancel-threadpool":
                        // The main thread blocks until the cancel has run, so the await is still pending when it is cancelled.
                        var source = cts;
                        bool finished = Task.Run(() =>
                        {
                            L.W(g, c, "cancel-call", "cts.Cancel() on a thread-pool thread");
                            source.Cancel();
                            L.W(g, c, "cancel-returned", "");
                        }).Wait(2000);
                        L.W(g, c, "main-thread-unblocked", "cancelFinished=" + finished);
                        break;
                }
            }
            float until = Time.realtimeSinceStartup + 1.5f;
            while (!done[0] && Time.realtimeSinceStartup < until) yield return null;
            if (!done[0]) L.W(g, c, "no-continuation", "within 1.5 s");
            foreach (var r in reqs) r.Dispose();
            yield return null;
        }

        static async void ThreadHop(bool[] done)
        {
            const string g = "api", c = "thread-hop";
            L.W(g, c, "start", Ctx());
            await Awaitable.BackgroundThreadAsync();
            L.W(g, c, "after-BackgroundThreadAsync", Ctx());
            await Awaitable.BackgroundThreadAsync();
            L.W(g, c, "after-BackgroundThreadAsync-again", Ctx());
            await Awaitable.MainThreadAsync();
            L.W(g, c, "after-MainThreadAsync", Ctx());
            await Awaitable.MainThreadAsync();
            L.W(g, c, "after-MainThreadAsync-on-main", Ctx());
            done[0] = true;
        }

        static async void DoubleSequential(bool[] done)
        {
            const string g = "api", c = "double-await-sequential";
            try
            {
                var a = Awaitable.NextFrameAsync();
                await a;
                L.W(g, c, "first-await-returned", "");
                try
                {
                    await a;
                    L.W(g, c, "second-await-returned", "");
                }
                catch (Exception e)
                {
                    L.W(g, c, "second-await-threw", L.Describe(e));
                }
            }
            catch (Exception e)
            {
                L.W(g, c, "threw", L.Describe(e));
            }
            done[0] = true;
        }

        static async void StaleAfterReuse(bool[] done)
        {
            const string g = "api", c = "stale-await-after-reuse";
            try
            {
                var a = Awaitable.NextFrameAsync();
                await a;
                var b = Awaitable.WaitForSecondsAsync(0.3f);
                L.W(g, c, "b-created", "sameInstanceAsA=" + ReferenceEquals(a, b) + " t=" + Time.realtimeSinceStartup.ToString("F3"));
                try
                {
                    await a;
                    L.W(g, c, "stale-await-a-returned", "t=" + Time.realtimeSinceStartup.ToString("F3"));
                }
                catch (Exception e)
                {
                    L.W(g, c, "stale-await-a-threw", L.Describe(e));
                }
                try
                {
                    await b;
                    L.W(g, c, "await-b-returned", "t=" + Time.realtimeSinceStartup.ToString("F3"));
                }
                catch (Exception e)
                {
                    L.W(g, c, "await-b-threw", L.Describe(e));
                }
            }
            catch (Exception e)
            {
                L.W(g, c, "threw", L.Describe(e));
            }
            done[0] = true;
        }
    }
}
