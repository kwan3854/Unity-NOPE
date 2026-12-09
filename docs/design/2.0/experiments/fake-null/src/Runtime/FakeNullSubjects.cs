// The subjects (rows). Probes.All is an iterator so that the same code runs
//   - in a player and in Editor play mode, driven as a coroutine (frames really pass between yields), and
//   - in Editor edit mode, driven by a plain MoveNext loop (the play-only rows are recorded as "n/a").
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FakeNull
{
    public sealed class Fallbacks
    {
        public GameObject Go;
        public Transform Tf;
        public ProbeBehaviour Pb;
        public ConcreteProbe Concrete;
        public Rigidbody Rb;
        public Camera Cam;
        public ProbeSO So;
        public Texture2D Tex;
        public Material Mat;
    }

    public static class Probes
    {
        public const string MainScenePath = "Assets/FakeNull/Generated/FakeNullMain.unity";
        public const string SecondScenePath = "Assets/FakeNull/Generated/FakeNullSecond.unity";
        public const string SecondSceneName = "FakeNullSecond";
        public const string PrefabResource = "FakeNullHolder";

        public static IEnumerator All(Recorder r, bool play)
        {
            var sceneHolderGo = GameObject.Find("SceneHolder");
            RefHolder sceneHolder = sceneHolderGo != null ? sceneHolderGo.GetComponent<RefHolder>() : null;

            var fbGo = new GameObject("Fallback");
            var fb = new Fallbacks
            {
                Go = fbGo,
                Tf = fbGo.transform,
                Pb = fbGo.AddComponent<ProbeBehaviour>(),
                Concrete = fbGo.AddComponent<ConcreteProbe>(),
                Rb = fbGo.AddComponent<Rigidbody>(),
                Cam = fbGo.AddComponent<Camera>(),
                So = ScriptableObject.CreateInstance<ProbeSO>(),
                Tex = new Texture2D(2, 2),
            };
            fb.Mat = sceneHolder != null && sceneHolder.materialTemplate != null ? new Material(sceneHolder.materialTemplate) : null;

            // ---------------- 9. controls ----------------
            const string g9 = "9 control";
            r.Begin(g9, "genuine null", "GameObject"); Views.Unity<GameObject>(r, null, fb.Go);
            r.Begin(g9, "genuine null", "GameObject (non-generic)"); Views.ConcreteGameObject(r, null, fb.Go);
            r.Begin(g9, "genuine null", "ProbeBehaviour"); Views.Unity<ProbeBehaviour>(r, null, fb.Pb);
            r.Begin(g9, "genuine null", "IProbe"); Views.AsInterface(r, null, fb.Pb);
            r.Begin(g9, "genuine null", "object"); Views.AsObject(r, null, fb.Pb);
            r.Begin(g9, "genuine null", "generic T (no constraint)"); Views.Unconstrained<ProbeBehaviour>(r, null, fb.Pb);
            var liveGo = new GameObject("LiveControl");
            var livePb = liveGo.AddComponent<ProbeBehaviour>();
            r.Begin(g9, "live object", "GameObject"); Views.Unity(r, liveGo, fb.Go);
            r.Begin(g9, "live object", "ProbeBehaviour"); Views.Unity(r, livePb, fb.Pb);
            r.Begin(g9, "live object", "IProbe"); Views.AsInterface(r, livePb, fb.Pb);
            r.Begin(g9, "live object", "generic T (no constraint)"); Views.Unconstrained(r, livePb, fb.Pb);

            // ---------------- 1. DestroyImmediate ----------------
            const string g1 = "1 DestroyImmediate";
            var go1 = new GameObject("DestroyedImmediate");
            Object.DestroyImmediate(go1);
            r.Begin(g1, "GameObject after DestroyImmediate", "GameObject"); Views.Unity(r, go1, fb.Go);
            r.Begin(g1, "GameObject after DestroyImmediate", "GameObject (non-generic)"); Views.ConcreteGameObject(r, go1, fb.Go);

            // ---------------- 3. destroyed components and assets ----------------
            const string g3 = "3 destroyed component/asset";
            var host = new GameObject("ComponentHost");
            var pb = host.AddComponent<ProbeBehaviour>();
            Object.DestroyImmediate(pb);
            r.Begin(g3, "MonoBehaviour after DestroyImmediate(component)", "ProbeBehaviour"); Views.Unity(r, pb, fb.Pb);
            r.Begin(g3, "MonoBehaviour after DestroyImmediate(component)", "ProbeBehaviour (non-generic)"); Views.ConcreteBehaviour(r, pb, fb.Pb);

            var pbTok = host.AddComponent<ProbeBehaviour>();
            var tokenBefore = pbTok.destroyCancellationToken;
            Object.DestroyImmediate(pbTok);
            r.Begin(g3, "MonoBehaviour after DestroyImmediate, destroyCancellationToken read before", "ProbeBehaviour");
            r.Note("token read before destroy: IsCancellationRequested now", Fmt.B(tokenBefore.IsCancellationRequested));
            Views.Unity(r, pbTok, fb.Pb);

            var host2 = new GameObject("HostDestroyed");
            var pbOnGo = host2.AddComponent<ProbeBehaviour>();
            Object.DestroyImmediate(host2);
            r.Begin(g3, "MonoBehaviour whose GameObject was DestroyImmediate'd", "ProbeBehaviour"); Views.Unity(r, pbOnGo, fb.Pb);

            var rb = host.AddComponent<Rigidbody>();
            Object.DestroyImmediate(rb);
            r.Begin(g3, "Rigidbody after DestroyImmediate", "Rigidbody"); Views.Unity(r, rb, fb.Rb);

            var cam = host.AddComponent<Camera>();
            Object.DestroyImmediate(cam);
            r.Begin(g3, "Camera after DestroyImmediate", "Camera"); Views.Unity(r, cam, fb.Cam);

            var so = ScriptableObject.CreateInstance<ProbeSO>();
            Object.DestroyImmediate(so);
            r.Begin(g3, "ScriptableObject instance after DestroyImmediate", "ProbeSO"); Views.Unity(r, so, fb.So);

            var tex = new Texture2D(2, 2);
            Object.DestroyImmediate(tex);
            r.Begin(g3, "Texture2D after DestroyImmediate", "Texture2D"); Views.Unity(r, tex, fb.Tex);

            if (fb.Mat != null)
            {
                var mat = new Material(fb.Mat);
                Object.DestroyImmediate(mat);
                r.Begin(g3, "Material after DestroyImmediate", "Material"); Views.Unity(r, mat, fb.Mat);
            }
            else
            {
                r.Begin(g3, "Material after DestroyImmediate", "Material"); r.Note("(setup)", "no material template found");
            }

            // ---------------- 4. missing components and failed lookups ----------------
            const string g4 = "4 missing/failed lookup";
            var bare = new GameObject("Bare");
            new GameObject("BareChild").transform.SetParent(bare.transform);

            r.Begin(g4, "GetComponent<Rigidbody>() miss", "Rigidbody"); Views.Unity(r, bare.GetComponent<Rigidbody>(), fb.Rb);
            r.Begin(g4, "GetComponent<Camera>() miss", "Camera"); Views.Unity(r, bare.GetComponent<Camera>(), fb.Cam);
            r.Begin(g4, "GetComponent<ProbeBehaviour>() miss (user MonoBehaviour)", "ProbeBehaviour"); Views.Unity(r, bare.GetComponent<ProbeBehaviour>(), fb.Pb);
            r.Begin(g4, "GetComponent<IProbe>() miss (interface)", "IProbe"); Views.AsInterface(r, bare.GetComponent<IProbe>(), fb.Pb);
            r.Begin(g4, "GetComponent<AbstractProbeBase>() miss (abstract base)", "AbstractProbeBase"); Views.Unity(r, bare.GetComponent<AbstractProbeBase>(), fb.Concrete);
            r.Begin(g4, "GetComponent(typeof(Rigidbody)) miss", "Component"); Views.Unity<Component>(r, bare.GetComponent(typeof(Rigidbody)), fb.Rb);
            r.Begin(g4, "GetComponent(typeof(ProbeBehaviour)) miss", "Component"); Views.Unity<Component>(r, bare.GetComponent(typeof(ProbeBehaviour)), fb.Pb);
            r.Begin(g4, "GetComponentInChildren<Rigidbody>() miss", "Rigidbody"); Views.Unity(r, bare.GetComponentInChildren<Rigidbody>(), fb.Rb);
            r.Begin(g4, "GetComponentInChildren<ProbeBehaviour>() miss", "ProbeBehaviour"); Views.Unity(r, bare.GetComponentInChildren<ProbeBehaviour>(), fb.Pb);
            bool tryRet = bare.TryGetComponent<Rigidbody>(out var tryRb);
            r.Begin(g4, "TryGetComponent<Rigidbody>(out c) miss: c", "Rigidbody");
            r.Note("TryGetComponent return value", Fmt.B(tryRet));
            Views.Unity(r, tryRb, fb.Rb);
            bool tryRet2 = bare.TryGetComponent<ProbeBehaviour>(out var tryPb);
            r.Begin(g4, "TryGetComponent<ProbeBehaviour>(out c) miss: c", "ProbeBehaviour");
            r.Note("TryGetComponent return value", Fmt.B(tryRet2));
            Views.Unity(r, tryPb, fb.Pb);
            r.Begin(g4, "GameObject.Find miss", "GameObject"); Views.Unity(r, GameObject.Find("DoesNotExist_FakeNull"), fb.Go);
            r.Begin(g4, "Resources.Load<Texture2D> miss", "Texture2D"); Views.Unity(r, Resources.Load<Texture2D>("DoesNotExist_FakeNull"), fb.Tex);
#pragma warning disable CS0618 // FindFirstObjectByType is obsolete (warning) on Unity 7
            var firstMiss = Object.FindFirstObjectByType<MissingProbeBehaviour>();
#pragma warning restore CS0618
            var anyMiss = Object.FindAnyObjectByType<MissingProbeBehaviour>();
            var fbMissingGo = new GameObject("FallbackMissing");
            var fbMissing = fbMissingGo.AddComponent<MissingProbeBehaviour>(); // created after the lookups
            r.Begin(g4, "FindFirstObjectByType<T>() miss", "MissingProbeBehaviour"); Views.Unity(r, firstMiss, fbMissing);
            r.Begin(g4, "FindAnyObjectByType<T>() miss", "MissingProbeBehaviour"); Views.Unity(r, anyMiss, fbMissing);
            Object.DestroyImmediate(fbMissingGo);

            // ---------------- 5. serialized references loaded from a scene / prefab asset ----------------
            const string g5 = "5 serialized (loaded)";
            Serialized(r, g5, "scene", sceneHolder, fb, true);
            var prefab = Resources.Load<GameObject>(PrefabResource);
            RefHolder prefabAssetHolder = prefab != null ? prefab.GetComponent<RefHolder>() : null;
            Serialized(r, g5, "prefab asset (not instantiated)", prefabAssetHolder, fb, true);
            RefHolder prefabInstanceHolder = null;
            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab);
                prefabInstanceHolder = inst.GetComponent<RefHolder>();
            }
            Serialized(r, g5, "prefab instance (Instantiate)", prefabInstanceHolder, fb, true);

            // ---------------- 6. AddComponent at run time ----------------
            const string g6 = "6 AddComponent";
            var added = new GameObject("AddedHolder").AddComponent<RefHolder>();
            Serialized(r, g6, "AddComponent", added, fb, false);

            // ---------------- 7. the destroyed MonoBehaviour through other static types ----------------
            const string g7 = "7 views of destroyed MonoBehaviour";
            const string s7 = "MonoBehaviour after DestroyImmediate(component)";
            r.Begin(g7, s7, "IProbe (interface variable)"); Views.AsInterface(r, pb, fb.Pb);
            r.Begin(g7, s7, "object"); Views.AsObject(r, pb, fb.Pb);
            r.Begin(g7, s7, "UnityEngine.Object"); Views.Unity<Object>(r, pb, fb.Pb);
            r.Begin(g7, s7, "Component"); Views.Unity<Component>(r, pb, fb.Pb);
            r.Begin(g7, s7, "MonoBehaviour"); Views.Unity<MonoBehaviour>(r, pb, fb.Pb);
            r.Begin(g7, s7, "generic T (no constraint), T=ProbeBehaviour"); Views.Unconstrained(r, pb, fb.Pb);
            r.Begin(g7, s7, "generic T (no constraint), T=IProbe"); Views.Unconstrained<IProbe>(r, pb, fb.Pb);
            r.Begin(g7, s7, "generic T (no constraint), T=object"); Views.Unconstrained<object>(r, pb, fb.Pb);
            r.Begin(g7, s7, "generic T where T : class"); Views.ClassConstrained(r, pb, fb.Pb);
            r.Begin(g7, s7, "generic T where T : UnityEngine.Object"); Views.Unity(r, pb, fb.Pb);
            r.Begin(g7, s7, "generic T where T : IProbe"); Views.InterfaceConstrained(r, pb, fb.Pb);
            r.Begin(g7, "GetComponent<ProbeBehaviour>() miss", "generic T (no constraint)"); Views.Unconstrained(r, bare.GetComponent<ProbeBehaviour>(), fb.Pb);
            r.Begin(g7, "GetComponent<ProbeBehaviour>() miss", "IProbe (interface variable)"); Views.AsInterface(r, bare.GetComponent<ProbeBehaviour>(), fb.Pb);

            // ---------------- library check without a UnityEngine reference ----------------
            const string gl = "L library check";
            r.Begin(gl, "live GameObject", "T=GameObject"); Lib.Semantics(r, liveGo);
            r.Begin(gl, "GameObject after DestroyImmediate", "T=GameObject"); Lib.Semantics(r, go1);
            r.Begin(gl, "GameObject after DestroyImmediate", "T=object"); Lib.Semantics<object>(r, go1);
            r.Begin(gl, "MonoBehaviour after DestroyImmediate(component)", "T=IProbe"); Lib.Semantics<IProbe>(r, pb);
            r.Begin(gl, "GetComponent<Rigidbody>() miss", "T=Rigidbody"); Lib.Semantics(r, bare.GetComponent<Rigidbody>());
            r.Begin(gl, "scene: public GameObject never assigned", "T=GameObject"); Lib.Semantics(r, sceneHolder != null ? sceneHolder.unassignedGo : null);
            r.Begin(gl, "scene: GameObject field, target deleted before save", "T=GameObject"); Lib.Semantics(r, sceneHolder != null ? sceneHolder.missingGo : null);
            r.Begin(gl, "genuine null", "T=GameObject"); Lib.Semantics<GameObject>(r, null);
            r.Begin(gl, "non-Unity class", "T=PlainClass"); Lib.Semantics(r, new PlainClass());
            r.Begin(gl, "non-Unity class, null", "T=PlainClass"); Lib.Semantics<PlainClass>(r, null);
            r.Begin(gl, "struct", "T=PlainStruct"); Lib.Semantics(r, new PlainStruct());
            r.Begin(gl, "struct", "T=int"); Lib.Semantics(r, 0);
            r.Begin(gl, "nullable struct, null", "T=int?"); Lib.Semantics<int?>(r, null);
            r.Begin(gl, "string", "T=string"); Lib.Semantics(r, "abc");
            r.Begin(gl, "string, null", "T=string"); Lib.Semantics<string>(r, null);
            r.Begin(gl, "interface holding a non-Unity object", "T=IProbe"); Lib.Semantics<IProbe>(r, new PlainProbe());
            r.Begin(gl, "interface holding a live MonoBehaviour", "T=IProbe"); Lib.Semantics<IProbe>(r, livePb);
            r.Begin(gl, "Equals(null) throws", "T=ThrowingEquals"); Lib.Semantics(r, new ThrowingEquals());
            r.Begin(gl, "Equals(null) returns true", "T=TrueEquals"); Lib.Semantics(r, new TrueEquals());

            // ---------------- 2. Destroy (deferred) ----------------
            const string g2 = "2 Destroy";
            var go2 = new GameObject("Destroyed");
            var pb2 = go2.AddComponent<ProbeBehaviour>();
            int frame0 = Time.frameCount;
            string destroyCall;
            try { Object.Destroy(go2); destroyCall = "returned"; }
            catch (Exception e) { destroyCall = "throws " + e.GetType().Name + ": " + Recorder.FirstLine(e.Message); }
            r.Begin(g2, "GameObject after Destroy, same frame", "GameObject");
            r.Note("Destroy(go) call", destroyCall);
            Views.Unity(r, go2, fb.Go);
            r.Begin(g2, "MonoBehaviour on it, same frame", "ProbeBehaviour"); Views.Unity(r, pb2, fb.Pb);
            if (play)
            {
                yield return null;
                r.Begin(g2, "GameObject after Destroy, next frame", "GameObject");
                r.Note("frames advanced", (Time.frameCount - frame0).ToString());
                Views.Unity(r, go2, fb.Go);
                r.Begin(g2, "MonoBehaviour on it, next frame", "ProbeBehaviour"); Views.Unity(r, pb2, fb.Pb);
            }
            else
            {
                r.Begin(g2, "GameObject after Destroy, next frame", "GameObject"); r.Note("(setup)", "n/a: edit mode has no frames");
                r.Begin(g2, "MonoBehaviour on it, next frame", "ProbeBehaviour"); r.Note("(setup)", "n/a: edit mode has no frames");
            }

            // ---------------- 8. scene unload and DontDestroyOnLoad ----------------
            const string g8 = "8 scene unload";
            GameObject doomed = null, survivor = null;
            ProbeBehaviour doomedPb = null;
            string loadNote, ddolNote, unloadNote;
            if (play)
            {
                AsyncOperation load = null;
                try { load = SceneManager.LoadSceneAsync(SecondSceneName, LoadSceneMode.Additive); loadNote = load != null ? "ok" : "returned null"; }
                catch (Exception e) { loadNote = "throws " + e.GetType().Name + ": " + Recorder.FirstLine(e.Message); }
                if (load != null) yield return load;
                FindSecondSceneRoots(out doomed, out survivor);
                doomedPb = doomed != null ? doomed.GetComponent<ProbeBehaviour>() : null;
                ddolNote = Try(() => { Object.DontDestroyOnLoad(survivor); return "ok"; });
                AsyncOperation unload = null;
                Scene second = SceneManager.GetSceneByName(SecondSceneName);
                try { unload = SceneManager.UnloadSceneAsync(second); unloadNote = unload != null ? "ok" : "returned null"; }
                catch (Exception e) { unloadNote = "throws " + e.GetType().Name + ": " + Recorder.FirstLine(e.Message); }
                if (unload != null) yield return unload;
                yield return null;
            }
            else
            {
#if UNITY_EDITOR
                loadNote = Try(() =>
                {
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(SecondScenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    return "EditorSceneManager.OpenScene(Additive) ok";
                });
                FindSecondSceneRoots(out doomed, out survivor);
                doomedPb = doomed != null ? doomed.GetComponent<ProbeBehaviour>() : null;
                ddolNote = Try(() => { Object.DontDestroyOnLoad(survivor); return "ok"; });
                // Edit mode has no frames to complete SceneManager.UnloadSceneAsync, so the edit-mode equivalent is used.
                Scene second = SceneManager.GetSceneByPath(SecondScenePath);
                unloadNote = Try(() =>
                    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(second, true)
                        ? "EditorSceneManager.CloseScene(removeScene: true) returned true"
                        : "EditorSceneManager.CloseScene(removeScene: true) returned false");
#else
                loadNote = ddolNote = unloadNote = "n/a";
#endif
            }
            r.Begin(g8, "object in an unloaded scene", "GameObject");
            r.Note("load scene", loadNote);
            r.Note("unload scene", unloadNote);
            Views.Unity(r, doomed, fb.Go);
            r.Begin(g8, "MonoBehaviour in an unloaded scene", "ProbeBehaviour"); Views.Unity(r, doomedPb, fb.Pb);
            r.Begin(g8, "object moved by DontDestroyOnLoad, then its scene unloaded", "GameObject");
            r.Note("DontDestroyOnLoad(survivor)", ddolNote);
            Views.Unity(r, survivor, fb.Go);
        }

        private static string Try(Func<string> f)
        {
            try { return f(); }
            catch (Exception e) { return "throws " + e.GetType().Name + ": " + Recorder.FirstLine(e.Message); }
        }

        private static void FindSecondSceneRoots(out GameObject doomed, out GameObject survivor)
        {
            doomed = survivor = null;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (s.name != SecondSceneName || !s.isLoaded) continue;
                foreach (var root in s.GetRootGameObjects())
                {
                    if (root.name == "Doomed") doomed = root;
                    if (root.name == "Survivor") survivor = root;
                }
            }
        }

        private static void Serialized(Recorder r, string g, string src, RefHolder h, Fallbacks fb, bool loaded)
        {
            if ((object)h == null || h == null)
            {
                r.Begin(g, src, "-"); r.Note("(setup)", "holder not found: " + ((object)h == null ? "null" : "dead"));
                return;
            }
            r.Begin(g, src + ": public GameObject never assigned", "GameObject"); Views.Unity(r, h.unassignedGo, fb.Go);
            r.Begin(g, src + ": [SerializeField] private Transform never assigned", "Transform"); Views.Unity(r, h.UnassignedTf, fb.Tf);
            r.Begin(g, src + ": ProbeBehaviour field never assigned", "ProbeBehaviour"); Views.Unity(r, h.unassignedMb, fb.Pb);
            r.Begin(g, src + ": ProbeBehaviour field never assigned", "IProbe (interface variable)"); Views.AsInterface(r, h.unassignedMb, fb.Pb);
            r.Begin(g, src + ": ProbeBehaviour field never assigned", "generic T (no constraint)"); Views.Unconstrained(r, h.unassignedMb, fb.Pb);
            r.Begin(g, src + ": ProbeSO field never assigned", "ProbeSO"); Views.Unity(r, h.unassignedSo, fb.So);
            if (loaded)
            {
                r.Begin(g, src + ": GameObject field, target deleted before save", "GameObject"); Views.Unity(r, h.missingGo, fb.Go);
                r.Begin(g, src + ": ProbeBehaviour field, target deleted before save", "ProbeBehaviour"); Views.Unity(r, h.missingMb, fb.Pb);
                r.Begin(g, src + ": ProbeSO field, asset deleted from the project", "ProbeSO"); Views.Unity(r, h.missingSo, fb.So);
                r.Begin(g, src + ": GameObject field, dangling local fileID", "GameObject"); Views.Unity(r, h.danglingGo, fb.Go);
                r.Begin(g, src + ": GameObject field, live target", "GameObject"); Views.Unity(r, h.liveGo, fb.Go);
            }
            string[] what = { "live target", "target deleted before save", "never assigned" };
            r.Begin(g, src + ": List<GameObject>", "List<GameObject>");
            r.Cell("list is null", () => Fmt.B(h.goList is null));
            r.Cell("list.Count", () => h.goList.Count.ToString());
            if (h.goList != null)
                for (int i = 0; i < h.goList.Count && i < 3; i++)
                {
                    r.Begin(g, src + ": List<GameObject>[" + i + "] (" + what[i] + ")", "GameObject"); Views.Unity(r, h.goList[i], fb.Go);
                }
            r.Begin(g, src + ": GameObject[]", "GameObject[]");
            r.Cell("array is null", () => Fmt.B(h.goArray is null));
            r.Cell("array.Length", () => h.goArray.Length.ToString());
            if (h.goArray != null)
                for (int i = 0; i < h.goArray.Length && i < 3; i++)
                {
                    r.Begin(g, src + ": GameObject[" + i + "] (" + what[i] + ")", "GameObject"); Views.Unity(r, h.goArray[i], fb.Go);
                }
        }
    }
}
