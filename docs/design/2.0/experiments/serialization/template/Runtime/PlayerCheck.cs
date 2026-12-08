// Runs in a built player: prints what the scene and its ScriptableObject deserialised to, then the JSON probes.
// Launch: <player> -batchmode -nographics -serOut /absolute/path/result.tsv
using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace SerProbe
{
    public static class PlayerCheck
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            string outPath = null;
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-serOut") outPath = args[i + 1];
            if (outPath == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("# unity " + Application.unityVersion + " / " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription
                          + " / " + Backend() + " / editor=" + Application.isEditor);
            try
            {
                var go = GameObject.Find("Holder");
                var holder = go == null ? null : go.GetComponent<PlayerHolder>();
                sb.AppendLine("SCENE\tholder found\t" + (holder != null));
                if (holder != null)
                {
                    DumpFields(sb, "SCENE", holder);
                    sb.AppendLine("SCENE\tp_so\t" + Fmt.Of(holder.p_so));
                    if (holder.p_so != null) DumpFields(sb, "ASSET", holder.p_so);
                }
                JsonProbe.Run(line => sb.AppendLine(line));
            }
            catch (Exception ex) { sb.AppendLine("ERROR\t" + JsonProbe.OneLine(ex.ToString())); }
            File.WriteAllText(outPath, sb.ToString());
            Application.Quit(0);
        }

        public static void DumpFields(StringBuilder sb, string section, object o)
        {
            foreach (var f in o.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType) && f.FieldType != typeof(GameObject)) continue;
                string v;
                try { v = Fmt.Of(f.GetValue(o)); } catch (Exception e) { v = "EXC " + e.GetType().Name; }
                sb.AppendLine(section + "\t" + f.Name + "\t" + v);
            }
        }

        static string Backend()
        {
#if ENABLE_IL2CPP
            return "IL2CPP";
#elif ENABLE_MONO
            return "Mono";
#else
            return "other(CoreCLR?)";
#endif
        }
    }
}
