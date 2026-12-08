using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace NOPE.Tools
{
    /// <summary>Shared by the tools that start other programs (dotnet, git, tar). Linked into each of them as a source file.</summary>
    internal static class Shell
    {
        /// <summary>
        /// Runs a program and returns everything it wrote. .NET messages are forced to English, because
        /// the tools read them. <paramref name="echo"/> also prints the output while the program runs.
        /// A program that is still running after <paramref name="timeout"/> is stopped.
        /// </summary>
        public static string Execute(string file, IEnumerable<string> arguments, string directory, TimeSpan timeout, out bool timedOut, out int exitCode, bool echo = false)
        {
            var start = new ProcessStartInfo(file)
            {
                WorkingDirectory = directory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";

            var output = new StringBuilder();
            using var process = new Process { StartInfo = start };
            process.OutputDataReceived += (_, line) => Append(output, line.Data, echo);
            process.ErrorDataReceived += (_, line) => Append(output, line.Data, echo);
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            timedOut = !process.WaitForExit((int)timeout.TotalMilliseconds);
            if (timedOut) process.Kill(true);
            process.WaitForExit();
            exitCode = timedOut ? -1 : process.ExitCode;
            lock (output) return output.ToString();
        }

        /// <summary>The closest directory above the current one that contains <paramref name="marker"/> (a relative path).</summary>
        public static string FindRepositoryRoot(string marker)
        {
            for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory != null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, marker);
                if (File.Exists(candidate) || Directory.Exists(candidate)) return directory.FullName;
            }

            throw new InvalidOperationException("Run this tool inside the repository (no " + marker + " above the current directory).");
        }

        private static void Append(StringBuilder output, string line, bool echo)
        {
            if (line == null) return;
            lock (output)
            {
                output.AppendLine(line);
                if (echo) Console.WriteLine(line);
            }
        }
    }
}
