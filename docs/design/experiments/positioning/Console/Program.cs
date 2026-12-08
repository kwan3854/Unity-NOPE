using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace PositioningBench
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            string filter = null, outPath = null;
            int targetMs = 100, iterations = 15, passes = 3;
            bool affinity = true;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--filter": filter = args[++i]; break;
                    case "--out": outPath = args[++i]; break;
                    case "--ms": targetMs = int.Parse(args[++i]); break;
                    case "--iters": iterations = int.Parse(args[++i]); break;
                    case "--passes": passes = int.Parse(args[++i]); break;
                    case "--no-affinity": affinity = false; break;
                }
            }

            string runtime = DescribeRuntime();
            var sb = new StringBuilder();
            sb.AppendLine("## " + runtime);
            sb.AppendLine();
            sb.AppendLine("- OS / arch: " + RuntimeInformation.OSDescription.Trim() + " / " + RuntimeInformation.ProcessArchitecture);
            sb.AppendLine("- NOPE: package sources at this commit (1.4.1), compiled with NOPE_UNITASK");
            sb.AppendLine("- CSharpFunctionalExtensions: " + AssemblyInfo(typeof(CSharpFunctionalExtensions.Result).Assembly));
            sb.AppendLine("- UniTask: " + AssemblyInfo(typeof(Cysharp.Threading.Tasks.UniTask).Assembly));
            sb.AppendLine("- Harness: " + passes + " passes over the list, each with " + iterations + " iterations of about " + targetMs
                          + " ms per row after warm-up; median and minimum ns/op over all " + (passes * iterations)
                          + " samples of a row; B/op is the minimum of the fixed-size allocation passes.");

            sb.AppendLine("- A callback that throws on an already-completed source: " + AsyncNope.ExceptionContractCheck());

            Console.Error.WriteLine("Running on " + runtime + " ...");
            sb.Append(Harness.RunAll(BenchList.Create(), ShortRuntime(), targetMs, iterations, filter, passes));
            if (affinity && string.IsNullOrEmpty(filter)) sb.Append(ThreadAffinity.Run());

            string text = sb.ToString();
            Console.WriteLine(text);
            if (outPath != null) File.WriteAllText(outPath, text);
            return 0;
        }

        private static string AssemblyInfo(Assembly a)
        {
            var info = a.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            var tfm = a.GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>();
            return a.GetName().Name + " " + (info != null ? info.InformationalVersion : a.GetName().Version.ToString())
                   + " (" + (tfm != null ? tfm.FrameworkName : "unknown TFM") + ")";
        }

        private static string ShortRuntime()
        {
            return Type.GetType("Mono.Runtime") != null ? "Mono" : "CoreCLR";
        }

        private static string DescribeRuntime()
        {
            var mono = Type.GetType("Mono.Runtime");
            if (mono != null)
            {
                var display = mono.GetMethod("GetDisplayName", BindingFlags.NonPublic | BindingFlags.Static);
                string name = display != null ? (string)display.Invoke(null, null) : "unknown";
                return "Unity Mono (" + name + ")";
            }
            return RuntimeInformation.FrameworkDescription + " (CoreCLR)";
        }
    }
}
