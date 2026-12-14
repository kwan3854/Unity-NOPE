using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The runtime compiles under its <c>#nullable enable</c> without a warning (#107), on the compiler of this project:
    /// Roslyn 3.8, 4.3 (Unity 2022.3 and 6000.0) and 5.6 (Unity 7). The .NET build compiles the runtime with the SDK's
    /// compiler and warnings as errors, but neither with the older compilers, whose nullable analysis differs, nor with the
    /// symbols only Unity defines: <c>UNITY_5_3_OR_NEWER</c> compiles the checks of destroyed Unity objects in
    /// <c>Maybe.FromAlive</c>, <c>WhereAlive</c> and <c>TryGetAlive</c>, and <c>ENABLE_MONO</c>, <c>ENABLE_IL2CPP</c> or
    /// <c>ENABLE_CORECLR</c> picks the form of #82's fast path. Each case is one define set Unity or the .NET build uses,
    /// at C# 9, against the references a Unity assembly has: the class library, UniTask, the stubs of
    /// <c>UnityEngine.Awaitable</c> and of the built-in modules, and for the Unity sets stubs of <c>UnityEngine.Object</c> and
    /// of <c>UnityEngine.SerializeField</c> (the fields of <c>SerializableMaybe&lt;T&gt;</c>, #85).
    /// The class library is the netstandard2.1 reference assembly (Unity's .NET Standard 2.1 profile), or for Unity 7 the
    /// net10.0 reference pack its CoreCLR compiles against. Only the latter is annotated for nullability, so only those cases
    /// see a callback whose parameter the class library declares <c>object?</c> (<c>SendOrPostCallback</c>,
    /// <c>CancellationToken.Register</c>). The stubs are oblivious to nullability, as Unity's engine assemblies are.
    /// </summary>
    [TestFixture]
    public class RuntimeNullableTests
    {
        private const string UnityObjectStub = @"
namespace UnityEngine
{
    public class Object
    {
        public static bool operator ==(Object x, Object y) => ReferenceEquals(x, y);

        public static bool operator !=(Object x, Object y) => !ReferenceEquals(x, y);

        public override bool Equals(object other) => ReferenceEquals(this, other);

        public override int GetHashCode() => 0;
    }

    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class SerializeField : System.Attribute
    {
    }
}
";

        private static readonly Lazy<MetadataReference> UnityObject = new Lazy<MetadataReference>(() =>
        {
            var stub = CSharpCompilation.Create("UnityEngine.CoreModule",
                new[] { CSharpSyntaxTree.ParseText(UnityObjectStub, new CSharpParseOptions(LanguageVersion.CSharp9)) },
                new[] { References.NetStandard }, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var errors = stub.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
            if (errors.Count != 0) Assert.Fail("The UnityEngine.Object stub does not compile:\n" + string.Join("\n", errors));
            return stub.ToMetadataReference();
        });

        // The .NET builds (build/NOPE.Runtime.targets), then Unity's: the Editor and a Mono player, an IL2CPP player, each
        // with both backends and the module adapters, as a project with UniTask on Unity 6 has them; then Unity 7, whose
        // CoreCLR Editor and IL2CPP player compile against the annotated net10.0 class library.
        [TestCase("NOPE_UNITASK;NOPE_SYNC_FAST_PATH;NOPE_WEBREQUEST_SUPPORT;NOPE_JSONSERIALIZE_SUPPORT", false, TestName = "Runtime_NoNullableWarning(NOPE.Runtime)")]
        [TestCase("NOPE_UNITASK;NOPE_WEBREQUEST_SUPPORT;NOPE_JSONSERIALIZE_SUPPORT", false, TestName = "Runtime_NoNullableWarning(NoFastPath)")]
        [TestCase("NOPE_AWAITABLE;NOPE_WEBREQUEST_SUPPORT;NOPE_JSONSERIALIZE_SUPPORT", false, TestName = "Runtime_NoNullableWarning(Awaitable)")]
        [TestCase("", false, TestName = "Runtime_NoNullableWarning(Plain)")]
        [TestCase("UNITY_5_3_OR_NEWER;ENABLE_MONO;NOPE_UNITASK;NOPE_AWAITABLE;NOPE_WEBREQUEST_SUPPORT;NOPE_JSONSERIALIZE_SUPPORT", false, TestName = "Runtime_NoNullableWarning(Unity Mono)")]
        [TestCase("UNITY_5_3_OR_NEWER;ENABLE_IL2CPP;NOPE_UNITASK;NOPE_AWAITABLE;NOPE_WEBREQUEST_SUPPORT;NOPE_JSONSERIALIZE_SUPPORT", false, TestName = "Runtime_NoNullableWarning(Unity IL2CPP)")]
        [TestCase("UNITY_5_3_OR_NEWER;ENABLE_CORECLR;NOPE_UNITASK;NOPE_AWAITABLE;NOPE_WEBREQUEST_SUPPORT;NOPE_JSONSERIALIZE_SUPPORT", true, TestName = "Runtime_NoNullableWarning(Unity 7 CoreCLR)")]
        [TestCase("UNITY_5_3_OR_NEWER;ENABLE_IL2CPP;NOPE_UNITASK;NOPE_AWAITABLE;NOPE_WEBREQUEST_SUPPORT;NOPE_JSONSERIALIZE_SUPPORT", true, TestName = "Runtime_NoNullableWarning(Unity 7 IL2CPP)")]
        [TestCase("UNITY_5_3_OR_NEWER;ENABLE_CORECLR", true, TestName = "Runtime_NoNullableWarning(Unity 7 CoreCLR, no adapters)")]
        public void Runtime_CompilesWithoutAWarning(string defines, bool coreClr)
        {
            var compilation = Compile(defines, coreClr);

            var problems = compilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
                .Select(AnalyzerCase.Invariant)
                .ToList();

            Assert.That(problems, Is.Empty, "The runtime with " + (defines.Length == 0 ? "no defines" : defines)
                + (coreClr ? ", against net10.0" : ", against netstandard2.1"));
        }

        [Test]
        public void CoreClrCase_SeesTheAnnotationsOfTheClassLibrary()
        {
            // Without this, a reference pack that lost its annotations (or a netstandard.dll in its place) would let the
            // Unity 7 cases pass for the wrong reason: the same callback must warn against net10.0 and not against netstandard.
            const string Callback = @"#nullable enable
using System.Threading;
static class C
{
    static void OnPosted(object state) { }
    static readonly SendOrPostCallback Posted = OnPosted;
}
";
            var tree = CSharpSyntaxTree.ParseText(Callback, new CSharpParseOptions(LanguageVersion.CSharp9));
            string[] Warnings(IEnumerable<MetadataReference> references) => CSharpCompilation.Create("Probe", new[] { tree }, references,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
                .GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).Select(diagnostic => diagnostic.Id).ToArray();

            Assert.That(Warnings(References.CoreClr), Is.EqualTo(new[] { "CS8622" }), "net10.0");
            Assert.That(Warnings(new[] { References.NetStandard }), Is.Empty, "netstandard2.1");
        }

        [Test]
        public void Runtime_EveryFileEnablesNullable_OnItsFirstLine()
        {
            // Unity compiles the package without a nullable option, so a file without the directive would be oblivious there.
            // The first line, whatever the line ending: a Windows checkout has CRLF.
            var missing = Sources().Where(file => FirstLine(File.ReadAllText(file)) != "#nullable enable")
                .Select(file => Path.GetFileName(file))
                .ToList();

            Assert.That(Sources(), Is.Not.Empty);
            Assert.That(missing, Is.Empty, "Runtime files whose first line is not #nullable enable");
        }

        internal static string FirstLine(string text)
        {
            var end = text.IndexOfAny(new[] { '\r', '\n' });
            return end < 0 ? text : text.Substring(0, end);
        }

        private static IReadOnlyList<string> Sources()
        {
            return Directory.GetFiles(References.OutputPath("Runtime"), "*.cs", SearchOption.AllDirectories)
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
        }

        private static CSharpCompilation Compile(string defines, bool coreClr)
        {
            var symbols = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: symbols);
            var trees = Sources().Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), parse, file)).ToList();

            var references = coreClr ? new List<MetadataReference>(References.CoreClr) : new List<MetadataReference> { References.NetStandard };
            if (symbols.Contains("NOPE_UNITASK")) references.Add(References.UniTask);
            if (symbols.Contains("NOPE_AWAITABLE")) references.Add(References.Unity);
            if (symbols.Contains("NOPE_WEBREQUEST_SUPPORT")) references.Add(References.ModuleDoubles);
            if (symbols.Contains("UNITY_5_3_OR_NEWER")) references.Add(UnityObject.Value);

            // As Unity compiles a package: no nullable option (the files enable it), warnings at the default level.
            return CSharpCompilation.Create("NOPE.Runtime", trees, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: false));
        }
    }
}
