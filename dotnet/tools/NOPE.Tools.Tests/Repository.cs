using System;
using System.IO;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    internal static class Repository
    {
        /// <summary>The repository root: the tests run from an output directory inside it.</summary>
        public static string Root
        {
            get
            {
                for (var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); directory != null; directory = directory.Parent)
                {
                    if (File.Exists(Path.Combine(directory.FullName, "dotnet", "NOPE.sln"))) return directory.FullName;
                }

                throw new InvalidOperationException("The tests must run inside the repository.");
            }
        }

        public static string RuntimeSources => Path.Combine(Root, "Packages", "Unity-NOPE", "Runtime");

        /// <summary>The runtime assembly (NOPE_UNITASK build) next to this test assembly.</summary>
        public static string RuntimeAssembly => Path.Combine(TestContext.CurrentContext.TestDirectory, "NOPE.Runtime.dll");

        public static string TestAssembly => typeof(Repository).Assembly.Location;
    }
}
