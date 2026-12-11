using System;
using System.IO;
using NUnit.Framework;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// Files of the repository, found from the test's output directory. Text is read with LF line endings: the
    /// Windows leg of .NET CI checks the repository out with CRLF.
    /// </summary>
    internal static class Repo
    {
        public const string GuidePath = "Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md";
        public const string SamplePath = "Packages/Unity-NOPE/Samples~/CSharpFunctionalExtensionsInterop";
        public const string PackagePath = "Packages/Unity-NOPE";
        public const string ScenariosPath = "docs/design/experiments/positioning/Scenarios";
        public const string MigratedPath = "dotnet/migration/Tests/Migrated";

        private static string _root;

        public static string Root
        {
            get
            {
                if (_root != null) return _root;
                for (var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); dir != null; dir = dir.Parent)
                {
                    if (File.Exists(Path.Combine(dir.FullName, PackagePath, "package.json")))
                        return _root = dir.FullName;
                }

                throw new InvalidOperationException(
                    PackagePath + "/package.json not found above " + TestContext.CurrentContext.TestDirectory);
            }
        }

        public static string Full(string relative) => Path.Combine(Root, relative);

        public static string ReadText(string relative) => Normalise(File.ReadAllText(Full(relative)));

        public static string Normalise(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

        public static string[] ReadLines(string relative) => ReadText(relative).Split('\n');
    }
}
