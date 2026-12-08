// Probe components. Each one logs what its pending await observes.
using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Cysharp.Threading.Tasks.Triggers;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Lifetimes
{
    public enum Tok { None, Destroy, Exit }

    public enum Kind
    {
        Coroutine,      // yield return null (baseline, no token)
        AwNextFrame,    // Awaitable.NextFrameAsync(ct)
        AwSeconds,      // Awaitable.WaitForSecondsAsync(0.25f, ct)
        AwWebRequest,   // Awaitable.FromAsyncOperation(UnityWebRequest.SendWebRequest(), ct)
        AwLoadScene,    // Awaitable.FromAsyncOperation(SceneManager.LoadSceneAsync(additive), ct)
        UtYield,        // UniTask.Yield(ct)
        UtNextFrame,    // UniTask.NextFrame(ct)
        UtDelay,        // UniTask.Delay(250, cancellationToken: ct)
        UtDelayImm,     // UniTask.Delay(250, cancellationToken: ct, cancelImmediately: true)
        UtWebRequest,   // UnityWebRequest.SendWebRequest().ToUniTask(cancellationToken: ct)
        UtLoadScene,    // SceneManager.LoadSceneAsync(additive).ToUniTask(cancellationToken: ct)
        TaskYield,      // Task.Yield() (no token parameter exists)
        TaskDelay,      // Task.Delay(250, ct)
    }

    public static class Kinds
    {
        public const string Url = "http://127.0.0.1:9/lifetimes"; // discard port: nothing listens, the connection is refused
        public const string AdditiveScene = "Additive";
        public const float Seconds = 0.25f;
        public const int Ms = 250;
        public const float LoopSeconds = 0.05f;
        public const int LoopMs = 50;

        public static readonly Kind[] All = (Kind[])Enum.GetValues(typeof(Kind));
        public static readonly Kind[] LoopKinds =
            { Kind.Coroutine, Kind.AwNextFrame, Kind.AwSeconds, Kind.UtYield, Kind.UtDelay, Kind.TaskYield, Kind.TaskDelay };

        public static bool TakesToken(Kind k) => k != Kind.Coroutine && k != Kind.TaskYield;

        public static CancellationToken TokenFor(Tok tok, MonoBehaviour owner)
        {
            switch (tok)
            {
                case Tok.Destroy: return owner.destroyCancellationToken;
                case Tok.Exit: return Application.exitCancellationToken;
                default: return CancellationToken.None;
            }
        }

        public static string Here(UnityEngine.Object self)
        {
            string ctx = SynchronizationContext.Current == null ? "null" : SynchronizationContext.Current.GetType().Name;
            if (!L.OnMain) return "destroyed=n/a(bg) ctx=" + ctx;
            bool destroyed = self == null; // Unity's overloaded == (main thread only)
            return "destroyed=" + destroyed + " ctx=" + ctx;
        }
    }

    /// <summary>One pending await (or one await loop) on its own GameObject.</summary>
    public sealed class AwaitProbe : MonoBehaviour
    {
        public string Group, Cell;
        public Kind Kind;
        public Tok Tok;
        public bool Loop;
        CancellationToken _ct;

        public static AwaitProbe Create(string group, Kind kind, Tok tok, bool loop, Scene? scene = null)
        {
            var go = new GameObject("probe " + group + " " + kind + "/" + tok + (loop ? " loop" : ""));
            if (scene.HasValue) SceneManager.MoveGameObjectToScene(go, scene.Value);
            var p = go.AddComponent<AwaitProbe>();
            p.Group = group;
            p.Kind = kind;
            p.Tok = tok;
            p.Loop = loop;
            p.Cell = (loop ? "loop:" : "") + kind + "/" + tok;
            return p;
        }

        public void Begin()
        {
            _ct = Kinds.TokenFor(Tok, this);
            if (Kind == Kind.Coroutine)
            {
                StartCoroutine(Loop ? CoLoop() : CoOnce());
                return;
            }
            if (Loop) LoopAsync(_ct);
            else OnceAsync(_ct);
        }

        void OnDestroy()
        {
            L.W(Group, Cell, "OnDestroy", "tokenCancelled=" + _ct.IsCancellationRequested);
        }

        void Touch()
        {
            try
            {
                string n = gameObject.name;
                L.W(Group, Cell, "touch-ok", "");
            }
            catch (Exception e)
            {
                L.W(Group, Cell, "touch-threw", L.Describe(e));
            }
        }

        async void OnceAsync(CancellationToken ct)
        {
            var sentinel = new Sentinel(Group, Cell);
            UnityWebRequest req = null;
            string extra = "";
            L.W(Group, Cell, "await-start", "");
            try
            {
                switch (Kind)
                {
                    case Kind.AwNextFrame: await Awaitable.NextFrameAsync(ct); break;
                    case Kind.AwSeconds: await Awaitable.WaitForSecondsAsync(Kinds.Seconds, ct); break;
                    case Kind.AwWebRequest:
                        req = UnityWebRequest.Get(Kinds.Url);
                        await Awaitable.FromAsyncOperation(req.SendWebRequest(), ct);
                        extra = "request=" + req.result + " ";
                        break;
                    case Kind.AwLoadScene:
                        await Awaitable.FromAsyncOperation(SceneManager.LoadSceneAsync(Kinds.AdditiveScene, LoadSceneMode.Additive), ct);
                        break;
                    case Kind.UtYield: await UniTask.Yield(ct); break;
                    case Kind.UtNextFrame: await UniTask.NextFrame(ct); break;
                    case Kind.UtDelay: await UniTask.Delay(Kinds.Ms, cancellationToken: ct); break;
                    case Kind.UtDelayImm: await UniTask.Delay(Kinds.Ms, cancellationToken: ct, cancelImmediately: true); break;
                    case Kind.UtWebRequest:
                        req = UnityWebRequest.Get(Kinds.Url);
                        await req.SendWebRequest().ToUniTask(cancellationToken: ct);
                        extra = "request=" + req.result + " ";
                        break;
                    case Kind.UtLoadScene:
                        await SceneManager.LoadSceneAsync(Kinds.AdditiveScene, LoadSceneMode.Additive).ToUniTask(cancellationToken: ct);
                        break;
                    case Kind.TaskYield: await Task.Yield(); break;
                    case Kind.TaskDelay: await Task.Delay(Kinds.Ms, ct); break;
                }
            }
            catch (Exception e)
            {
                L.W(Group, Cell, "threw", L.Describe(e) + " | " + Kinds.Here(this));
                Dispose(req);
                GC.KeepAlive(sentinel);
                return;
            }
            L.W(Group, Cell, "resumed", extra + Kinds.Here(this));
            Touch();
            Dispose(req);
            GC.KeepAlive(sentinel);
        }

        static void Dispose(UnityWebRequest req)
        {
            if (req == null) return;
            try { req.Dispose(); }
            catch (Exception e) { L.W("probe", "-", "dispose-threw", L.Describe(e)); }
        }

        static bool LogIteration(long i) =>
            i == 1 || i == 2 || i == 10 || i == 100 || i == 1000 || i == 10000 || i == 100000;

        string StateKey()
        {
            string where = L.OnMain ? (Application.isPlaying ? "play" : "edit") : "bg";
            return L.Session + "|" + L.Domain + "|" + where;
        }

        async void LoopAsync(CancellationToken ct)
        {
            var sentinel = new Sentinel(Group, Cell);
            long i = 0;
            string last = null;
            L.W(Group, Cell, "loop-start", "");
            try
            {
                while (i < 10_000_000)
                {
                    switch (Kind)
                    {
                        case Kind.AwNextFrame: await Awaitable.NextFrameAsync(ct); break;
                        case Kind.AwSeconds: await Awaitable.WaitForSecondsAsync(Kinds.LoopSeconds, ct); break;
                        case Kind.UtYield: await UniTask.Yield(ct); break;
                        case Kind.UtDelay: await UniTask.Delay(Kinds.LoopMs, cancellationToken: ct); break;
                        case Kind.TaskYield: await Task.Yield(); break;
                        case Kind.TaskDelay: await Task.Delay(Kinds.LoopMs, ct); break;
                        default: throw new NotSupportedException(Kind.ToString());
                    }
                    i++;
                    string state = StateKey();
                    if (state != last || LogIteration(i))
                    {
                        L.W(Group, Cell, "loop-iter", "i=" + i + " " + Kinds.Here(this));
                        last = state;
                    }
                }
            }
            catch (Exception e)
            {
                L.W(Group, Cell, "loop-threw", "i=" + i + " " + L.Describe(e) + " | " + Kinds.Here(this));
            }
            GC.KeepAlive(sentinel);
        }

        IEnumerator CoOnce()
        {
            L.W(Group, Cell, "await-start", "");
            yield return null;
            L.W(Group, Cell, "resumed", Kinds.Here(this));
            Touch();
        }

        IEnumerator CoLoop()
        {
            long i = 0;
            string last = null;
            L.W(Group, Cell, "loop-start", "");
            while (true)
            {
                yield return null;
                i++;
                string state = StateKey();
                if (state != last || LogIteration(i))
                {
                    L.W(Group, Cell, "loop-iter", "i=" + i + " " + Kinds.Here(this));
                    last = state;
                }
            }
        }
    }

    /// <summary>Logs the callback order of a MonoBehaviour and of every token tied to its lifetime.</summary>
    public sealed class OrderProbe : MonoBehaviour
    {
        // Awake runs inside AddComponent, before the caller can set fields: configuration goes through statics.
        public static string NextGroup = "order", NextCell = "order";
        public static bool NextAccessInAwake = true, NextAccessInOnDisable, NextAccessInOnDestroy, NextUniTask = true, NextExitToken;

        public string Group, Cell;
        public bool AccessInAwake, AccessInOnDisable, AccessInOnDestroy, UniTaskTokens, ExitToken;
        public CancellationToken Dct;
        public bool HaveDct;
        public bool DctCallbackRan;
        bool _configured;

        public static OrderProbe Create(string group, string cell, bool accessInAwake = true, bool uniTask = true,
            bool exitToken = false, bool accessInOnDisable = false, bool accessInOnDestroy = false, bool active = true,
            Scene? scene = null)
        {
            NextGroup = group; NextCell = cell; NextAccessInAwake = accessInAwake; NextUniTask = uniTask;
            NextExitToken = exitToken; NextAccessInOnDisable = accessInOnDisable; NextAccessInOnDestroy = accessInOnDestroy;
            var go = new GameObject("order " + group + " " + cell);
            if (!active) go.SetActive(false);
            if (scene.HasValue) SceneManager.MoveGameObjectToScene(go, scene.Value);
            var p = go.AddComponent<OrderProbe>();
            p.Configure();
            return p;
        }

        void Configure()
        {
            if (_configured) return;
            _configured = true;
            Group = NextGroup; Cell = NextCell; AccessInAwake = NextAccessInAwake; UniTaskTokens = NextUniTask;
            ExitToken = NextExitToken; AccessInOnDisable = NextAccessInOnDisable; AccessInOnDestroy = NextAccessInOnDestroy;
        }

        void Awake()
        {
            Configure();
            L.W(Group, Cell, "Awake", "");
            if (AccessInAwake) Hook("Awake");
            if (UniTaskTokens) HookUniTask();
            if (ExitToken)
            {
                var exit = Application.exitCancellationToken;
                L.W(Group, Cell, "exit-token-access", "cancelled=" + exit.IsCancellationRequested);
                exit.Register(() => L.W(Group, Cell, "exit-callback", Kinds.Here(this)));
            }
        }

        public void Hook(string where)
        {
            try
            {
                Dct = destroyCancellationToken;
                HaveDct = true;
                L.W(Group, Cell, "dct-access", where + " cancelled=" + Dct.IsCancellationRequested);
                Dct.Register(() =>
                {
                    DctCallbackRan = true;
                    L.W(Group, Cell, "dct-callback", "registered-in=" + where + " " + Kinds.Here(this));
                });
            }
            catch (Exception e)
            {
                L.W(Group, Cell, "dct-access-threw", where + " " + L.Describe(e));
            }
        }

        public void HookUniTask()
        {
            Reg("ut-gameobject", () => gameObject.GetCancellationTokenOnDestroy());
            Reg("ut-transform", () => transform.GetCancellationTokenOnDestroy());
            Reg("ut-component-typed", () => ((Component)this).GetCancellationTokenOnDestroy());
            Reg("ut-monobehaviour", () => this.GetCancellationTokenOnDestroy());
        }

        void Reg(string name, Func<CancellationToken> get)
        {
            try
            {
                var t = get();
                L.W(Group, Cell, name + "-access", "cancelled=" + t.IsCancellationRequested + " sameAsDct=" + (HaveDct && t == Dct));
                t.Register(() => L.W(Group, Cell, name + "-callback", Kinds.Here(this)));
            }
            catch (Exception e)
            {
                L.W(Group, Cell, name + "-threw", L.Describe(e));
            }
        }

        void OnEnable() => L.W(Group, Cell, "OnEnable", State());
        void Start() => L.W(Group, Cell, "Start", State());

        void OnDisable()
        {
            L.W(Group, Cell, "OnDisable", State());
            if (AccessInOnDisable && !HaveDct) Hook("OnDisable");
        }

        void OnDestroy()
        {
            L.W(Group, Cell, "OnDestroy", State());
            if (AccessInOnDestroy && !HaveDct) Hook("OnDestroy");
        }

        void OnApplicationQuit() => L.W(Group, Cell, "OnApplicationQuit", State());

        string State() => HaveDct ? "dctCancelled=" + Dct.IsCancellationRequested : "dct=not-accessed";
    }

    /// <summary>Async methods of every return type that leave the exception uncaught, to see what the Console shows.</summary>
    public sealed class UncaughtProbe : MonoBehaviour
    {
        public string Group, Cell;

        public void Begin(string shape, Tok tok)
        {
            Group = "u-uncaught";
            Cell = shape + "/" + tok;
            CancellationToken ct = Kinds.TokenFor(tok, this);
            L.W(Group, Cell, "await-start", "");
            switch (shape)
            {
                case "async-void": AsyncVoid(ct); break;
                case "async-Awaitable": _ = AsyncAwaitable(ct); break;
                case "async-Task": _ = AsyncTask(ct); break;
                case "async-UniTaskVoid": AsyncUniTaskVoid(ct).Forget(); break;
                case "async-UniTask-Forget": AsyncUniTask(ct).Forget(); break;
            }
        }

        async void AsyncVoid(CancellationToken ct)
        {
            await Awaitable.NextFrameAsync(ct);
            L.W(Group, Cell, "resumed", Kinds.Here(this));
            transform.position = Vector3.one;
            L.W(Group, Cell, "touch-ok", "");
        }

        async Awaitable AsyncAwaitable(CancellationToken ct)
        {
            await Awaitable.NextFrameAsync(ct);
            L.W(Group, Cell, "resumed", Kinds.Here(this));
            transform.position = Vector3.one;
            L.W(Group, Cell, "touch-ok", "");
        }

        async Task AsyncTask(CancellationToken ct)
        {
            await Awaitable.NextFrameAsync(ct);
            L.W(Group, Cell, "resumed", Kinds.Here(this));
            transform.position = Vector3.one;
            L.W(Group, Cell, "touch-ok", "");
        }

        async UniTaskVoid AsyncUniTaskVoid(CancellationToken ct)
        {
            await UniTask.NextFrame(ct);
            L.W(Group, Cell, "resumed", Kinds.Here(this));
            transform.position = Vector3.one;
            L.W(Group, Cell, "touch-ok", "");
        }

        async UniTask AsyncUniTask(CancellationToken ct)
        {
            await UniTask.NextFrame(ct);
            L.W(Group, Cell, "resumed", Kinds.Here(this));
            transform.position = Vector3.one;
            L.W(Group, Cell, "touch-ok", "");
        }
    }
}
