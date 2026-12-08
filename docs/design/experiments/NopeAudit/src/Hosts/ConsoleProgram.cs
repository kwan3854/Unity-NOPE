using System;
using System.Runtime.InteropServices;

namespace NopeAudit
{
    public static class ConsoleProgram
    {
        // usage: NopeAudit.Console [label] [filter]
        public static int Main(string[] args)
        {
            bool mono = Type.GetType("Mono.Runtime") != null;
            string label = args.Length > 0 ? args[0] : (mono ? "mono" : "coreclr");
            string filter = args.Length > 1 ? args[1] : null;
            Console.WriteLine("# runtime: " + RuntimeInformation.FrameworkDescription + " / " + RuntimeInformation.ProcessArchitecture);
            AllCases.ReportSizes((variant, type, size) => Console.WriteLine("SIZE\t" + label + "\t" + variant + "\t" + type + "\t" + size));
            MiniHarness.RunAll(AllCases.Create(), label, line => Console.WriteLine("RESULT\t" + line), filter);
            return 0;
        }
    }
}
