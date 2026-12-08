// Drives four play sessions from a batch-mode Editor started with
//   -executeMethod Lifetimes.EditorSide.Driver.Start -lifetimesLog <file>        (no -quit)
//   s1: domain reload enabled  -> matrix (a-c) -> arm d, exit play mode -> observe edit mode for 4 s
//   s2: domain reload enabled  -> observe only: what survives from s1 into the next play session?
//   s3: domain reload disabled -> matrix (a-c) -> arm e, exit play mode -> observe edit mode for 4 s
//   s4: domain reload disabled -> observe only: what survives from s3 into the next play session?
// The step survives domain reloads in SessionState.
using System;
using System.IO;
using System.Threading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lifetimes.EditorSide
{
    [InitializeOnLoad]
    public static class Driver
    {
        const string StepKey = "lifetimes.step";
        const string StepTimeKey = "lifetimes.stepTime";
        const string LastTickKey = "lifetimes.lastTick";

        static Driver()
        {
            if (!L.Enabled) return;
            L.MainThreadId = Thread.CurrentThread.ManagedThreadId;
            if (Step == "") return; // the batch Editor is still importing; Start() has not run yet
            Install();
            L.W("editor", "-", "domain-loaded", "step=" + Step + " isPlaying=" + EditorApplication.isPlaying);
        }

        static bool s_installed;

        static void Install()
        {
            if (s_installed) return;
            s_installed = true;
            L.Session = SessionState.GetString("lifetimes.session", "setup");
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += s =>
                L.W("editor", "-", "playModeStateChanged", s + " exitTokenCancelled=" + Application.exitCancellationToken.IsCancellationRequested);
            AssemblyReloadEvents.beforeAssemblyReload += () => L.W("editor", "-", "beforeAssemblyReload", "");
            AssemblyReloadEvents.afterAssemblyReload += () => L.W("editor", "-", "afterAssemblyReload", "");
            EditorApplication.quitting += () => L.W("editor", "-", "EditorApplication.quitting", "");
            Application.logMessageReceivedThreaded += (cond, stack, type) => L.W("console", type.ToString(), "log", cond);
            Conductor.ExitHook = EditorApplication.ExitPlaymode;
            Conductor.ExitHookName = "EditorApplication.ExitPlaymode()";
        }

        static string Step
        {
            get => SessionState.GetString(StepKey, "");
            set
            {
                SessionState.SetString(StepKey, value);
                SessionState.SetFloat(StepTimeKey, (float)EditorApplication.timeSinceStartup);
                L.W("editor", "-", "step", value);
            }
        }

        static double SinceStep => EditorApplication.timeSinceStartup - SessionState.GetFloat(StepTimeKey, 0f);

        static void SetSession(string s)
        {
            L.Session = s;
            SessionState.SetString("lifetimes.session", s);
        }

        public static void Start()
        {
            L.MainThreadId = Thread.CurrentThread.ManagedThreadId;
            SetSession("setup");
            L.W("editor", "-", "start",
                "unity=" + Application.unityVersion + " framework=" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            L.W("editor", "-", "project-settings-before-driver",
                "enterPlayModeOptionsEnabled=" + EditorSettings.enterPlayModeOptionsEnabled +
                " enterPlayModeOptions=" + EditorSettings.enterPlayModeOptions);
            Scenes.Ensure();
            Install();
            Step = "s1:enter";
        }

        static void Enter(string session, bool domainReload, string plan)
        {
            EditorSettings.enterPlayModeOptionsEnabled = !domainReload;
            EditorSettings.enterPlayModeOptions = domainReload ? EnterPlayModeOptions.None : EnterPlayModeOptions.DisableDomainReload;
            Environment.SetEnvironmentVariable("LIFETIMES_SESSION", session);
            Environment.SetEnvironmentVariable("LIFETIMES_PLAN", plan);
            EditorSceneManager.OpenScene(Scenes.Main);
            SetSession(session);
            L.W("editor", "-", "call", "EditorApplication.EnterPlaymode() enterPlayModeOptionsEnabled=" +
                EditorSettings.enterPlayModeOptionsEnabled + " enterPlayModeOptions=" + EditorSettings.enterPlayModeOptions);
            EditorApplication.EnterPlaymode();
        }

        static void Tick()
        {
            string step = Step;
            if (step == "") return;
            double since = SinceStep;
            if (since > 300)
            {
                L.W("editor", "-", "watchdog", "step " + step + " exceeded 300 s");
                Finish(3);
                return;
            }
            Conductor.ExitHook = EditorApplication.ExitPlaymode;
            Conductor.ExitHookName = "EditorApplication.ExitPlaymode()";
            string prefix = step.Length >= 2 ? step.Substring(0, 2) : step;

            switch (step)
            {
                case "s1:enter":
                    Step = "s1:play";
                    Enter("s1-dr-on", true, "matrix");
                    break;
                case "s2:enter":
                    Step = "s2:play";
                    Enter("s2-dr-on-observe", true, "observe");
                    break;
                case "s3:enter":
                    Step = "s3:play";
                    Enter("s3-dr-off", false, "matrix");
                    break;
                case "s4:enter":
                    Step = "s4:play";
                    Enter("s4-dr-off-observe", false, "observe");
                    break;

                case "s1:play":
                case "s3:play":
                    if (EditorApplication.isPlaying && Conductor.Phase == "matrix-done")
                    {
                        Conductor.Phase = "arming";
                        Step = prefix + ":exiting";
                        Conductor.RequestArm = prefix == "s1" ? "d-exit-dr-on" : "e-exit-dr-off";
                    }
                    break;

                case "s2:play":
                case "s4:play":
                    if (EditorApplication.isPlaying && since > 4)
                    {
                        Step = prefix + ":exiting";
                        L.W("editor", "-", "call", "EditorApplication.ExitPlaymode()");
                        EditorApplication.ExitPlaymode();
                    }
                    break;

                case "s1:exiting":
                case "s2:exiting":
                case "s3:exiting":
                case "s4:exiting":
                    if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        SetSession(prefix + "-edit");
                        SessionState.SetFloat(LastTickKey, 0f);
                        Step = prefix + ":edit";
                        L.W("editor", "-", "edit-mode", "exitTokenCancelled=" + Application.exitCancellationToken.IsCancellationRequested);
                    }
                    break;

                case "s1:edit":
                case "s2:edit":
                case "s3:edit":
                case "s4:edit":
                    if (since - SessionState.GetFloat(LastTickKey, 0f) >= 0.5)
                    {
                        SessionState.SetFloat(LastTickKey, (float)since);
                        L.W("editor", "-", "edit-tick", "since=" + since.ToString("F2") +
                            " exitTokenCancelled=" + Application.exitCancellationToken.IsCancellationRequested);
                    }
                    if (since > 4)
                    {
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                        L.W("editor", "-", "gc-done", "");
                        if (prefix == "s1") Step = "s2:enter";
                        else if (prefix == "s2") Step = "s3:enter";
                        else if (prefix == "s3") Step = "s4:enter";
                        else Finish(0);
                    }
                    break;
            }
        }

        static void Finish(int code)
        {
            Step = "done";
            EditorSettings.enterPlayModeOptionsEnabled = false;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.None;
            L.W("editor", "-", "exit", "code=" + code);
            EditorApplication.Exit(code);
        }
    }

    public static class Scenes
    {
        public const string Main = "Assets/Scenes/Main.unity";
        public const string Empty = "Assets/Scenes/Empty.unity";
        public const string Additive = "Assets/Scenes/Additive.unity";

        public static void Ensure()
        {
            Directory.CreateDirectory("Assets/Scenes");
            foreach (var path in new[] { Empty, Additive, Main })
            {
                if (File.Exists(path)) continue;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, path);
            }
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(Main, true),
                new EditorBuildSettingsScene(Empty, true),
                new EditorBuildSettingsScene(Additive, true),
            };
            AssetDatabase.SaveAssets();
        }
    }
}
