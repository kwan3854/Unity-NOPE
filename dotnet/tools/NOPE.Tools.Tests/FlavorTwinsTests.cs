using System.IO;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    public sealed class FlavorTwinsTests
    {
        [Test]
        public void Generate_WritesTheAwaitableTwin()
        {
            const string source =
                "#if NOPE_UNITASK\r\n"
                + "using System;\n"
                + "using Cysharp.Threading.Tasks;\n"
                + "using NOPE.TestKit;\n"
                + "\n"
                + "public sealed class UniTaskSampleTests\n"
                + "{\n"
                + "    public UniTask<int> Task => ManualUniTask<int>.Completed(1);\n"
                + "}\n"
                + "#endif\n";

            const string expected =
                "// Generated from UniTaskSampleTests.cs by dotnet/tools/FlavorTwins. Do not edit: change that file and run the tool with `write`.\n"
                + "#if NOPE_AWAITABLE\n"
                + "using System;\n"
                + "using NOPE.TestKit;\n"
                + "using UnityEngine;\n"
                + "\n"
                + "public sealed class AwaitableSampleTests\n"
                + "{\n"
                + "    public Awaitable<int> Task => ManualAwaitable<int>.Completed(1);\n"
                + "}\n"
                + "#endif\n";

            Assert.That(FlavorTwins.Program.Generate(source, "UniTaskSampleTests.cs"), Is.EqualTo(expected));
        }

        [Test]
        public void SameText_IgnoresTheLineEndingsOfTheCheckout()
        {
            Assert.That(FlavorTwins.Program.SameText("a\r\nb\n", "a\nb\n"), Is.True, "CRLF checkout of an LF twin");
            Assert.That(FlavorTwins.Program.SameText("a\nb\n", "a\nb\n"), Is.True);
            Assert.That(FlavorTwins.Program.SameText("a\r\nc\n", "a\nb\n"), Is.False, "different text");
            Assert.That(FlavorTwins.Program.SameText(null, "a\n"), Is.False, "missing twin");
        }

        [Test]
        public void Check_EveryTwinInTheRepositoryIsUpToDate()
        {
            var previous = Directory.GetCurrentDirectory();
            try
            {
                Directory.SetCurrentDirectory(Repository.Root);

                Assert.That(FlavorTwins.Program.Main(new[] { "check" }), Is.EqualTo(0), "run: dotnet run -c Release --project dotnet/tools/FlavorTwins -- write");
            }
            finally
            {
                Directory.SetCurrentDirectory(previous);
            }
        }
    }
}
