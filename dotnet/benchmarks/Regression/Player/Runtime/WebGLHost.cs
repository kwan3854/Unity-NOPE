// The link between a WebGL player and the page that runs it (#214: the head-to-head suite's WebGL players). A browser
// gives a player no command line, no file to write and no process to exit, so in a WebGL player PlayerMain and
// FrameSliced read their options, save their file, read the build's facts and end through the page instead
// (WebGLHost.jslib, which calls window.nopeHost: the page tools/headtohead.py players-run --browser serves):
// - Args: the options the page was given, as a command line would give them (PlayerMain.Arg reads both alike);
// - BuildFacts: StreamingAssets/regression-build.txt as the page fetched it before it started the player;
// - Save: the text of the file the options name (-regressionOut), which the page hands to players-run;
// - Exit: the exit code, after which the page closes;
// - UncappedFrames: the main loop runs its next frame as soon as the browser lets it (Emscripten's setImmediate
//   timing), not at the display's rate (requestAnimationFrame): the counterpart of a desktop player's frames with
//   vSync off and no target frame rate, which FrameSliced asks for from its first frame (Unity starts the loop at the
//   display's rate after OnLoad). The page records the timing the loop ran with when the work ended (Save).
// Only a WebGL player compiles this file's code; a desktop player is built as before.
#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace NOPE.Regression.Player
{
    internal static class WebGLHost
    {
        [DllImport("__Internal")]
        private static extern string NopeWebArgs();

        [DllImport("__Internal")]
        private static extern string NopeWebBuildFacts();

        [DllImport("__Internal")]
        private static extern void NopeWebSave(string path, string text);

        [DllImport("__Internal")]
        private static extern void NopeWebExit(int code);

        [DllImport("__Internal")]
        private static extern void NopeWebUncappedFrames();

        /// <summary>The page's options, one per line, after a program name, as Environment.GetCommandLineArgs gives
        /// a desktop player's.</summary>
        internal static string[] Args()
        {
            var text = NopeWebArgs() ?? "";
            return text.Length == 0 ? new[] { "player" } : ("player\n" + text).Split('\n');
        }

        /// <summary>The build's facts as the page fetched them, or null when it could not.</summary>
        internal static string BuildFacts()
        {
            return NopeWebBuildFacts();
        }

        internal static void Save(string path, string text)
        {
            NopeWebSave(path, text);
        }

        internal static void Exit(int code)
        {
            NopeWebExit(code);
        }

        internal static void UncappedFrames()
        {
            NopeWebUncappedFrames();
        }
    }
}
#endif
