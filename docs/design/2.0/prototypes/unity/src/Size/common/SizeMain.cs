// Entry point of the code-size variants. Every variant compiles the same feature ("boot the profile": read the save
// file or download the defaults, parse, validate, load an asset, read an optional setting, grant a reward, save)
// written in its own style in Game.cs, and this file runs it once so that the code is really used.
// Command line: -sizeOut <file>
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace SizeGame
{
    [Serializable]
    public sealed class Profile
    {
        public string name;
        public int level;
        public int gold;
    }

    public static class Ui
    {
        public static string Welcome(Profile p, int fps, int iconChars) => "Welcome " + p.name + " (Lv " + p.level + ", " + p.gold + " G, " + fps + " fps, icon " + iconChars + ")";
        public const string Offline = "Check your connection.";
        public const string Corrupt = "Your save data is damaged.";
        public const string Invalid = "Your profile is not valid.";
        public const string MissingAsset = "The game files are incomplete.";
        public const string WalletFull = "Your wallet is full.";
        public const string Unexpected = "Something went wrong.";
        public const int DefaultFps = 60;
        public const int MaxGold = 9999;
    }

    public sealed class SizeMain : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-sizeOut");
            if (i < 0 || i + 1 >= args.Length) return;
            Run(args[i + 1]).Forget();
        }

        private static async UniTaskVoid Run(string outPath)
        {
            var lines = new List<string>();
            try
            {
                string dir = Path.Combine(Application.temporaryCachePath, "nope-proto-size");
                Directory.CreateDirectory(dir);
                string save = Path.Combine(dir, "profile.json");
                string defaults = "file://" + Path.Combine(Application.streamingAssetsPath, "defaults.json");
                var settings = new Dictionary<string, string> { ["fps"] = "30" };
                var empty = new Dictionary<string, string>();

                if (File.Exists(save)) File.Delete(save);
                lines.Add("first boot (no save, defaults downloaded): " + await Game.Boot(save, defaults, settings, "proto_hello", CancellationToken.None));
                lines.Add("second boot (save exists): " + await Game.Boot(save, defaults, empty, "proto_hello", CancellationToken.None));
                File.WriteAllText(save, "{\"name\":");
                lines.Add("damaged save: " + await Game.Boot(save, defaults, empty, "proto_hello", CancellationToken.None));
                File.Delete(save);
                lines.Add("no save, defaults unreachable: " + await Game.Boot(save, defaults + ".missing", empty, "proto_hello", CancellationToken.None));
                lines.Add("missing asset: " + await Game.Boot(save, defaults, empty, "proto_missing", CancellationToken.None));
                File.WriteAllText(save, "{\"name\":\"\",\"level\":0,\"gold\":0}");
                lines.Add("invalid profile: " + await Game.Boot(save, defaults, empty, "proto_hello", CancellationToken.None));
                File.WriteAllText(save, "{\"name\":\"Rich\",\"level\":9,\"gold\":9990}");
                lines.Add("wallet full: " + await Game.Boot(save, defaults, empty, "proto_hello", CancellationToken.None));
            }
            catch (Exception e)
            {
                lines.Add("UNHANDLED " + e.GetType().Name + ": " + e.Message);
            }
            File.WriteAllText(outPath, Game.Style + "\n" + string.Join("\n", lines) + "\n");
            Application.Quit(0);
        }
    }
}
