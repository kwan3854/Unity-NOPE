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
        public void OfLines_ReadsEveryRuntimeFile()
        {
            var files = Directory.GetFiles(Repository.RuntimeSources, "*.cs", SearchOption.AllDirectories);
            Assert.That(files, Has.Length.GreaterThan(30));

            var regions = files.SelectMany(file => BuildRegions.OfLines(File.ReadAllText(file), file)).Distinct().OrderBy(region => region, StringComparer.Ordinal);

            Assert.That(regions, Is.EqualTo(new[] { BuildRegions.Awaitable, BuildRegions.UniTask, BuildRegions.None }));
        }
    }
}
