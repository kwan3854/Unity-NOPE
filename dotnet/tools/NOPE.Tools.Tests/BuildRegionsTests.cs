using System;
using System.IO;
using System.Linq;
using NOPE.Tools.ApiCoverage;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    public sealed class BuildRegionsTests
    {
        [Test]
        public void OfLines_NamesTheRegionOfEveryLine()
        {
            var regions = BuildRegions.OfLines(
                "using System;\n"
                + "#if NOPE_UNITASK\n"
                + "using Cysharp.Threading.Tasks;\n"
                + "#endif\n"
                + "class C\n"
                + "{\r\n"
                + "    #if NOPE_AWAITABLE // comment\n"
                + "    void M() { }\n"
                + "    #endif // NOPE_AWAITABLE\n"
                + "}",
                "sample.cs");

            Assert.That(regions, Is.EqualTo(new[]
            {
                BuildRegions.None,
                BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask,
                BuildRegions.None, BuildRegions.None,
                BuildRegions.Awaitable, BuildRegions.Awaitable, BuildRegions.Awaitable,
                BuildRegions.None,
            }));
        }

        [Test]
        public void OfLines_PutsTheModuleConditionsInTheRegionOfTheirFlavor()
        {
            // #147: the Unity adapters depend on Unity's built-in modules, which every measured build defines.
            var regions = BuildRegions.OfLines(
                "#if NOPE_WEBREQUEST_SUPPORT\n"
                + "class A { }\n"
                + "#endif\n"
                + "#if NOPE_JSONSERIALIZE_SUPPORT\n"
                + "#endif\n"
                + "#if NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK\n"
                + "class B { }\n"
                + "#endif\n"
                + "#if NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE // comment\n"
                + "#endif",
                "sample.cs");

            Assert.That(regions, Is.EqualTo(new[]
            {
                BuildRegions.None, BuildRegions.None, BuildRegions.None,
                BuildRegions.None, BuildRegions.None,
                BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask,
                BuildRegions.Awaitable, BuildRegions.Awaitable,
            }));
        }

        [Test]
        public void OfLines_PutsBothBranchesOfTheSyncFastPathInTheEnclosingUniTaskRegion()
        {
            // #82: the fast path is compiled for Unity's Mono and IL2CPP and for the measured .NET build; the #else
            // branch is the entry as CoreCLR compiles it. Neither branch is a region of its own.
            var regions = BuildRegions.OfLines(
                "class C\n"
                + "{\n"
                + "#if NOPE_UNITASK\n"
                + "    /// <summary>Doc.</summary>\n"
                + "#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n"
                + "    public static UniTask<int> M() => MCore();\n"
                + "    private static async UniTask<int> MCore()\n"
                + "#else // CoreCLR\n"
                + "    public static async UniTask<int> M()\n"
                + "#endif\n"
                + "    {\n"
                + "        return await F();\n"
                + "    }\n"
                + "#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH // without an #else\n"
                + "    private static void Helper() { }\n"
                + "#endif\n"
                + "#endif\n"
                + "}",
                "sample.cs");

            Assert.That(regions, Is.EqualTo(new[]
            {
                BuildRegions.None, BuildRegions.None,
                BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask,
                BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask,
                BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask,
                BuildRegions.None,
            }));
        }

        [TestCase("#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#endif",
            "sample.cs(1): the condition 'ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH'")]
        [TestCase("#if NOPE_AWAITABLE\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#endif\n#endif", "sample.cs(2): a nested #if")]
        [TestCase("#if NOPE_WEBREQUEST_SUPPORT\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#endif\n#endif", "sample.cs(2): a nested #if")]
        [TestCase("#if NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#endif\n#endif", "sample.cs(2): a nested #if")]
        [TestCase("#if NOPE_UNITASK\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#endif\n#endif\n#endif",
            "sample.cs(3): a nested #if")]
        [TestCase("#if NOPE_UNITASK\n#if ENABLE_MONO || NOPE_SYNC_FAST_PATH\n#endif\n#endif", "sample.cs(2): a nested #if")]
        [TestCase("#if NOPE_UNITASK\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#else\n#else\n#endif\n#endif", "sample.cs(4): #else / #elif")]
        [TestCase("#if NOPE_UNITASK\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#elif NOPE_AWAITABLE\n#endif\n#endif", "sample.cs(3): #else / #elif")]
        [TestCase("#if NOPE_UNITASK\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#endif\n#else\n#endif", "sample.cs(4): #else / #elif")]
        [TestCase("#if NOPE_UNITASK\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#endif", "sample.cs(3): an #if without #endif")]
        public void OfLines_AllowsTheSyncFastPathOnlyOnceInsideNopeUniTask(string source, string expected)
        {
            var error = Assert.Throws<NotSupportedException>(() => BuildRegions.OfLines(source, "sample.cs"));

            Assert.That(error.Message, Does.StartWith(expected + " is not a build region this tool knows."));
        }

        [TestCase("    public static async UniTask<int> M() => await F();")]
        [TestCase("    {")]
        [TestCase("    }")]
        [TestCase("        return await F(); // a statement")]
        public void OfLines_RefusesCodeInTheElseBranchOfTheSyncFastPath(string line)
        {
            // The measured build compiles only the first branch, so code in the second would escape coverage, mutation
            // testing and the API gate; the branch holds the async signature only (#82).
            var source = "#if NOPE_UNITASK\n"
                + "#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n"
                + "    public static UniTask<int> M() => MCore();\n"
                + "#else\n"
                + "    // the signature as CoreCLR compiles it; a comment may say { anything };\n"
                + line + "\n"
                + "#endif\n"
                + "#endif";

            var error = Assert.Throws<NotSupportedException>(() => BuildRegions.OfLines(source, "sample.cs"));

            Assert.That(error.Message, Does.StartWith("sample.cs(6): code in the #else branch of #if " + BuildRegions.SyncFastPath + "."));
        }

        [Test]
        public void OfLines_PutsBothBranchesOfTheStateReadInTheRegionNone()
        {
            // #197: Unity's Mono and IL2CPP read the state of the parameter; the #else branch, which CoreCLR and the
            // measured .NET build compile, reads it from a copy. Neither branch is a region of its own.
            var regions = BuildRegions.OfLines(
                "class C\n"
                + "{\n"
                + "    static int M(R result)\n"
                + "    {\n"
                + "#if ENABLE_MONO || ENABLE_IL2CPP\n"
                + "        if (result.IsSuccess)\n"
                + "#else // CoreCLR\n"
                + "        R copy = result;\n"
                + "        if (copy.IsSuccess)\n"
                + "#endif\n"
                + "        {\n"
                + "            return 1;\n"
                + "        }\n"
                + "        return 0;\n"
                + "    }\n"
                + "#if NOPE_UNITASK\n"
                + "    static void U() { }\n"
                + "#endif\n"
                + "}",
                "sample.cs");

            Assert.That(regions, Is.EqualTo(new[]
            {
                BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None,
                BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None,
                BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None, BuildRegions.None,
                BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask,
                BuildRegions.None,
            }));
        }

        [TestCase("#if NOPE_UNITASK\n#if ENABLE_MONO || ENABLE_IL2CPP\n#else\n#endif\n#endif", "sample.cs(2): a nested #if")]
        [TestCase("#if NOPE_UNITASK\n#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH\n#if ENABLE_MONO || ENABLE_IL2CPP\n#else\n#endif\n#endif\n#endif",
            "sample.cs(3): a nested #if")]
        [TestCase("#if ENABLE_MONO || ENABLE_IL2CPP\n#if NOPE_UNITASK\n#endif\n#else\n#endif", "sample.cs(2): a nested #if")]
        [TestCase("#if ENABLE_MONO || ENABLE_IL2CPP\n#else\n#if ENABLE_MONO || ENABLE_IL2CPP\n#else\n#endif\n#endif", "sample.cs(3): a nested #if")]
        [TestCase("#if ENABLE_MONO || ENABLE_IL2CPP\n#endif", "sample.cs(2): #if ENABLE_MONO || ENABLE_IL2CPP without its #else")]
        [TestCase("#if ENABLE_MONO || ENABLE_IL2CPP\n#else\n#else\n#endif", "sample.cs(3): #else / #elif")]
        [TestCase("#if ENABLE_MONO || ENABLE_IL2CPP\n#elif NOPE_UNITASK\n#endif", "sample.cs(2): #else / #elif")]
        [TestCase("#if ENABLE_MONO || ENABLE_IL2CPP\n#else\n", "sample.cs(3): an #if without #endif")]
        [TestCase("#if ENABLE_IL2CPP || ENABLE_MONO\n#else\n#endif", "sample.cs(1): the condition 'ENABLE_IL2CPP || ENABLE_MONO'")]
        public void OfLines_AllowsTheStateReadOnlyAtTheTopLevelWithItsElse(string source, string expected)
        {
            var error = Assert.Throws<NotSupportedException>(() => BuildRegions.OfLines(source, "sample.cs"));

            Assert.That(error.Message, Does.StartWith(expected + " is not a build region this tool knows."));
        }

        [TestCase("        if (result.IsSuccess) { return 1; }")]
        [TestCase("        {")]
        [TestCase("        }")]
        [TestCase("        var copy = result; // a statement")]
        [TestCase("        if (Check(result => result.IsSuccess))")]
        public void OfLines_RefusesCodeInTheFirstBranchOfTheStateRead(string line)
        {
            // The measured build compiles only the #else branch, so code in the first would escape coverage, mutation
            // testing and the API gate; the branch holds the header of the if only (#197).
            var source = "#if ENABLE_MONO || ENABLE_IL2CPP\n"
                + "        // Mono and IL2CPP; a comment may say { anything };\n"
                + line + "\n"
                + "#else\n"
                + "        R copy = result;\n"
                + "        if (copy.IsSuccess)\n"
                + "#endif";

            var error = Assert.Throws<NotSupportedException>(() => BuildRegions.OfLines(source, "sample.cs"));

            Assert.That(error.Message, Does.StartWith("sample.cs(3): code in the first branch of #if " + BuildRegions.StateRead + "."));
        }

        [TestCase("Maybe/Maybe.Alive.cs")]
        [TestCase("Maybe/MaybeAliveExtensions.cs")]
        [TestCase("Maybe/SerializableMaybe.cs")]
        [TestCase("/repo/Packages/Unity-NOPE/Runtime/Core/Maybe/MaybeAliveExtensions.cs")]
        [TestCase(@"C:\repo\Packages\Unity-NOPE\Runtime\Core\Maybe\Maybe.Alive.cs")]
        public void OfLines_AllowsUnityRegionInAllowlistedFilesWithoutPublicMembers(string fileName)
        {
            var regions = BuildRegions.OfLines(
                "class C\n"
                + "{\n"
                + "#if UNITY_5_3_OR_NEWER\n"
                + "    internal static bool IsDead() => false;\n"
                + "#endif\n"
                + "}",
                fileName);

            Assert.That(regions, Is.EqualTo(new[]
            {
                BuildRegions.None,
                BuildRegions.None,
                BuildRegions.Unity, BuildRegions.Unity, BuildRegions.Unity,
                BuildRegions.None,
            }));
        }

        [TestCase("sample.cs")]
        [TestCase("Maybe/MaybeExtensions.TryGet.cs")]
        [TestCase("Result/Maybe/Maybe.Alive.cs")]
        [TestCase("/repo/Packages/Unity-NOPE/Runtime/Core/Maybe/MaybeExtensions.TryGet.cs")]
        [TestCase("/repo/Packages/Unity-NOPE/Runtime/Core/Result/Maybe/Maybe.Alive.cs")]
        public void OfLines_RejectsUnityRegionInUnlistedFile(string fileName)
        {
            var source = "class C\n{\n#if UNITY_5_3_OR_NEWER\n    public static void UnlistedApi() { }\n#endif\n}";

            var error = Assert.Throws<NotSupportedException>(() => BuildRegions.OfLines(source, fileName));

            Assert.That(error.Message, Does.Contain("in an unlisted file"));
        }

        [Test]
        public void OfLines_RejectsPublicDeclarationInsideUnityRegionEvenInAllowlistedFile()
        {
            var source = "class C\n{\n#if UNITY_5_3_OR_NEWER\n    public static void HiddenUnityOnlyApi() { }\n#endif\n}";

            var error = Assert.Throws<NotSupportedException>(
                () => BuildRegions.OfLines(source, "Maybe/MaybeAliveExtensions.cs"));

            Assert.That(error.Message, Does.Contain("public declaration inside #if UNITY_5_3_OR_NEWER"));
        }

        [TestCase("#if NOPE_UNITASK\n#else\n#endif", "sample.cs(2): #else / #elif")]
        [TestCase("#if NOPE_UNITASK\n#elif NOPE_AWAITABLE\n#endif", "sample.cs(2): #else / #elif")]
        [TestCase("#if NOPE_UNITASK\n#if NOPE_AWAITABLE\n#endif\n#endif", "sample.cs(2): a nested #if")]
        [TestCase("#if NOPE_WEBREQUEST_SUPPORT\n#if NOPE_UNITASK\n#endif\n#endif", "sample.cs(2): a nested #if")]
        [TestCase("#if NOPE_JSONSERIALIZE_SUPPORT\nclass C { }", "sample.cs(2): an #if without #endif")]
        [TestCase("#if NOPE_UNITASK && NOPE_WEBREQUEST_SUPPORT\n#endif", "sample.cs(1): the condition 'NOPE_UNITASK && NOPE_WEBREQUEST_SUPPORT'")]
        [TestCase("#if NOPE_UNITASK || NOPE_AWAITABLE\n#endif", "sample.cs(1): the condition 'NOPE_UNITASK || NOPE_AWAITABLE'")]
        [TestCase("#if UNITY_EDITOR\n#endif", "sample.cs(1): the condition 'UNITY_EDITOR'")]
        [TestCase("#endif", "sample.cs(1): an #endif without #if")]
        [TestCase("#if NOPE_UNITASK\nclass C { }", "sample.cs(2): an #if without #endif")]
        public void OfLines_RejectsWhatItDoesNotKnow(string source, string expected)
        {
            var error = Assert.Throws<NotSupportedException>(() => BuildRegions.OfLines(source, "sample.cs"));

            Assert.That(error.Message, Does.StartWith(expected + " is not a build region this tool knows."));
        }

        [Test]
        public void OfLines_ReadsEveryRuntimeFile_AndOnlyAllowlistedFilesUseUnityRegion()
        {
            var files = Directory.GetFiles(Repository.RuntimeSources, "*.cs", SearchOption.AllDirectories);
            Assert.That(files, Has.Length.GreaterThan(30));

            var coreRoot = Path.Combine(Repository.RuntimeSources, "Core");
            var regions = files
                .SelectMany(file => BuildRegions.OfLines(File.ReadAllText(file), file))
                .Distinct()
                .OrderBy(region => region, StringComparer.Ordinal)
                .ToArray();

            Assert.That(regions, Is.EqualTo(new[] { BuildRegions.Awaitable, BuildRegions.UniTask, BuildRegions.Unity, BuildRegions.None }));

            var unityFiles = files
                .Where(file => BuildRegions.OfLines(File.ReadAllText(file), file).Contains(BuildRegions.Unity))
                .Select(file => Path.GetRelativePath(coreRoot, file).Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            Assert.That(unityFiles, Is.EqualTo(BuildRegions.UnityRegionAllowedFiles.OrderBy(path => path, StringComparer.Ordinal).ToArray()));
        }
    }
}
