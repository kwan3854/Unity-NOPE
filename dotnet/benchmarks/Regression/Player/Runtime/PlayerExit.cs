// How the regression players quit (#192): a few frames after their file is written, never in the frame that measured.
//
// The tight loop runs a whole verify or mixed pass inside PlayerMain.OnLoad (a RuntimeInitializeOnLoadMethod after the
// scene loads), before the player loop has run a frame, and the players used to call Application.Quit right there. Then
// about one process in ten on IL2CPP, and one in twenty on Mono, crashed while the player shut down, after its file was
// complete and its last line printed: "Received signal SIGSEGV (11) - code:1 errno:0 addr:0x20" on IL2CPP, "Got a
// SIGSEGV while executing native code" on Mono, on a thread of UnityPlayer.so other than the main one (libc's thread
// start at the bottom of the stack), with the same frames every time. That was 225 of 2,782 processes in 58
// benchmark-players runs (2026-12-09 to 12-12), in both roles, in verify and mixed processes, in every configuration.
// The exit code said little: mostly 0, sometimes -11. The frame-sliced players, which quit from a coroutine after
// frames have run, never crashed (0 of 168).
//
// So every launch now ends here: the player loop runs QuitFrames more frames, in which nothing is measured, and only then
// does the player quit with its code. The file is written before, as it was, so what is measured does not change. A
// Linux player that runs frames needs an X display even with -nographics, so players.py run starts the players under
// xvfb-run on Linux without one (#298; README, "Frame-sliced mode"). A WebGL player (#214) ends the same way, through
// the page that hosts it (Now).
using System;
using System.Collections;
using UnityEngine;

namespace NOPE.Regression.Player
{
    internal static class PlayerExit
    {
        /// <summary>Frames the player loop runs between the end of the work and Application.Quit. Any number of frames
        /// takes the quit out of the measuring frame; ten is a margin (more than the four frames a TempJob allocation may
        /// live) that costs milliseconds.</summary>
        internal const int QuitFrames = 10;

        /// <summary>Quits the player with <paramref name="code"/> after <see cref="QuitFrames"/> frames (at once if no
        /// coroutine can be started, so that the player never stays up).</summary>
        internal static void Later(int code)
        {
            try
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                var host = new GameObject("NOPE.Regression.Player (exit " + code + ")").AddComponent<Host>();
                UnityEngine.Object.DontDestroyOnLoad(host.gameObject);
                host.StartCoroutine(host.Quit(code));
            }
            catch (Exception e)
            {
                Debug.LogError("NOPE.Regression.Player: cannot quit later, quitting now: " + e);
                Now(code);
            }
        }

        /// <summary>Ends the player with <paramref name="code"/> now: Application.Quit, or in a WebGL player the page's
        /// exit (WebGLHost.cs, #214), as a browser has no process to quit.</summary>
        internal static void Now(int code)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLHost.Exit(code);
#else
            Application.Quit(code);
#endif
        }

        private sealed class Host : MonoBehaviour
        {
            internal IEnumerator Quit(int code)
            {
                for (var i = 0; i < QuitFrames; i++) yield return null;
                Now(code);
            }
        }
    }
}
