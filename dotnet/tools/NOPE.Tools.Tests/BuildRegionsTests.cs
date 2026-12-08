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
                + "    #if UNITY_5_3_OR_NEWER\n"
                + "    void U() { }\n"
                + "    #endif\n"
                + "}",
                "sample.cs");

            Assert.That(regions, Is.EqualTo(new[]
            {
                BuildRegions.None,
                BuildRegions.UniTask, BuildRegions.UniTask, BuildRegions.UniTask,
                BuildRegions.None, BuildRegions.None,
                BuildRegions.Awaitable, BuildRegions.Awaitable, BuildRegions.Awaitable,
                BuildRegions.Unity, BuildRegions.Unity, BuildRegions.Unity,
                BuildRegions.None,
            }));
        }

        [TestCase("#if NOPE_UNITASK\n#else\n#endif", "sample.cs(2): #else / #elif")]
        [TestCase("#if NOPE_UNITASK\n#elif NOPE_AWAITABLE\n#endif", "sample.cs(2): #else / #elif")]
        [TestCase("#if NOPE_UNITASK\n#if NOPE_AWAITABLE\n#endif\n#endif", "sample.cs(2): a nested #if")]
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

            Assert.That(regions, Is.EqualTo(new[] { BuildRegions.Awaitable, BuildRegions.UniTask, BuildRegions.Unity, BuildRegions.None }));
        }
    }
}
