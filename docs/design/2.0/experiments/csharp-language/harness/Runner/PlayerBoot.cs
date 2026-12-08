// Player entry point: <player> -batchmode -nographics -langprobeOut /abs/path.tsv
using System;
using UnityEngine;

namespace LangProbe.RunnerHost
{
    public static class PlayerBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-langprobeOut");
            if (i < 0 || i + 1 >= args.Length) return;
            try { FeatureRunner.RunAll("player-" + LangProbeEnv.Backend, args[i + 1]); }
            catch (Exception e) { System.IO.File.AppendAllText(args[i + 1], "#\tRUNNER EXCEPTION\t" + e + "\n"); }
            Application.Quit(0);
        }
    }
}
