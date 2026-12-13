// What the Unity job of the package's samples checks once the project compiled (#216, #108, #88, #295,
// .github/workflows/unity-samples.yml). Before the run, .github/scripts/prepare_sample_project.py copies every sample
// from Packages/Unity-NOPE/Samples~ to Assets/Samples, where the Package Manager imports it, and the netstandard2.0
// CSharpFunctionalExtensions.dll of the version dotnet/migration pins to Assets/Plugins, and sets the configuration's
// packages and defines: as committed (UniTask, NOPE_UNITASK, VContainer and MessagePipe), plain (none of them),
// awaitable (VContainer at the samples' floor and NOPE_AWAITABLE, no UniTask) and floors (MessagePipe at its floor,
// VContainer below its floor, UniTask and NOPE_UNITASK).
//
// A compiler error stops the run before these tests (the job also reads the Editor log). They check what compiled:
// that Unity built each sample's assembly from its asmdef, with the references the asmdef names, exactly in the
// configurations whose dependencies the sample has (the define constraints of Basics, Async with UniTask, NOPE with
// VContainer from its floor, and NOPE with MessagePipe from its floor), and that the CSharpFunctionalExtensions
// sample's Task bridge is in it exactly when NOPE_UNITASK is defined. Two things are told apart here: the UniTask
// package being installed decides which references of an asmdef resolve (Unity drops a missing one), and NOPE_UNITASK
// being defined decides what NOPE and the samples compile; a project may install UniTask and leave NOPE_UNITASK out.
// The checks find the samples by name instead of referencing them, so an asmdef that Unity skips fails here with a
// message. The tests that run the samples (SampleBehaviourTests, EditorUniTask/AsyncSampleTests,
// EditorVContainer/VContainerSampleTests, EditorMessagePipe/MessagePipeSampleTests) reference them: a skipped sample
// shows there as CS0246 in the Editor log.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.Compilation;

namespace NOPE.Migration.SampleChecks
{
    public sealed class SampleAssemblyTests
    {
        private const string Basics = "NOPE.Samples.Basics";
        private const string AsyncUniTask = "NOPE.Samples.AsyncUniTask";
        private const string VContainerSample = "NOPE.Samples.VContainer";
        private const string MessagePipeSample = "NOPE.Samples.MessagePipe";
        private const string CfeSample = "NOPE.Samples.CSharpFunctionalExtensionsInterop";
        private const string Cfe = "CSharpFunctionalExtensions";
        private const string UniTask = "UniTask";
        private const string VContainer = "VContainer";
        private const string MessagePipe = "MessagePipe";

        // Not a constant: one of the branches below would be unreachable code (CS0162).
#if NOPE_UNITASK
        private static readonly bool NopeUniTask = true;
#else
        private static readonly bool NopeUniTask = false;
#endif
#if NOPE_AWAITABLE
        private static readonly bool NopeAwaitable = true;
#else
        private static readonly bool NopeAwaitable = false;
#endif
        // This assembly's version define on com.cysharp.unitask (any version): the package is installed.
#if NOPE_SAMPLE_CHECKS_UNITASK
        private static readonly bool UniTaskInstalled = true;
#else
        private static readonly bool UniTaskInstalled = false;
#endif
#if NOPE_SAMPLES_VCONTAINER
        private static readonly bool WithVContainer = true;
#else
        private static readonly bool WithVContainer = false;
#endif
#if NOPE_SAMPLES_MESSAGEPIPE
        private static readonly bool WithMessagePipe = true;
#else
        private static readonly bool WithMessagePipe = false;
#endif

        /// <summary>What each sample's asmdef promises: when it compiles, what it references, what it defines.</summary>
        private static (bool built, string[] references, string precompiled, string[] versionDefines) Expected(string sample)
        {
            switch (sample)
            {
                // Basics names UniTask too: with NOPE_UNITASK, NOPE's overloads mention UniTask, and the compiler
                // needs its assembly to choose among them (CS0012). The reference resolves whenever UniTask is
                // installed, NOPE_UNITASK or not; without UniTask, Unity drops it.
                case Basics:
                    return (true, WithUniTaskIfInstalled("NOPE.Runtime"), null, new[] { "NOPE_1_7_OR_NEWER" });
                case AsyncUniTask:
                    return (NopeUniTask, new[] { "NOPE.Runtime", UniTask }, null, new[] { "NOPE_INSTALLED" });
                case VContainerSample:
                    return (WithVContainer, WithUniTaskIfInstalled("NOPE.Runtime", VContainer),
                        null, new[] { "NOPE_1_7_OR_NEWER", "NOPE_SAMPLES_VCONTAINER" });
                case MessagePipeSample:
                    return (NopeUniTask && WithMessagePipe, new[] { "NOPE.Runtime", UniTask, MessagePipe },
                        null, new[] { "NOPE_INSTALLED", "NOPE_SAMPLES_MESSAGEPIPE" });
                case CfeSample:
                    // No define constraint (#87, D-C): CSharpFunctionalExtensions comes as a DLL, not a package.
                    return (true, WithUniTaskIfInstalled("NOPE.Runtime"), Cfe + ".dll", Array.Empty<string>());
                default:
                    throw new ArgumentException(sample);
            }
        }

        [TestCase(Basics)]
        [TestCase(AsyncUniTask)]
        [TestCase(VContainerSample)]
        [TestCase(MessagePipeSample)]
        [TestCase(CfeSample)]
        public void Unity_CompilesEachSample_FromItsAsmdef_ExactlyWhenItsDependenciesAreThere(string sample)
        {
            var (built, expectedReferences, precompiled, versionDefines) = Expected(sample);
            var asmdefs = Directory.GetFiles("Assets/Samples", sample + ".asmdef", SearchOption.AllDirectories);
            Assert.That(asmdefs, Has.Length.EqualTo(1), "the imported asmdef of " + sample);
            var compiled = CompilationPipeline.GetAssemblies(AssembliesType.Editor).SingleOrDefault(a => a.name == sample);
            // The Editor's list also holds Editor-only assemblies: an asmdef limited to the Editor would pass the
            // checks on it and still be left out of every player.
            var player = CompilationPipeline.GetAssemblies(AssembliesType.Player).SingleOrDefault(a => a.name == sample);

            if (!built)
            {
                Assert.That(compiled, Is.Null, sample + " is compiled without its dependencies (its define constraints?)");
                Assert.That(player, Is.Null, sample + " is compiled into players without its dependencies");
                Assert.That(File.Exists("Library/ScriptAssemblies/" + sample + ".dll"), Is.False, sample + ".dll");
                return;
            }

            Assert.That(compiled, Is.Not.Null, "Unity compiled no assembly " + sample + " (is the asmdef skipped?)");
            Assert.That(CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(sample), Is.EqualTo(Slashes(asmdefs[0])));
            var folder = Path.GetDirectoryName(asmdefs[0]);
            var sources = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).Select(Slashes);
            Assert.That(compiled.sourceFiles.Select(Slashes), Is.EquivalentTo(sources), "every .cs file of " + folder);
            Assert.That(File.Exists(compiled.outputPath), Is.True, compiled.outputPath);

            var references = compiled.assemblyReferences.Select(a => a.name).ToArray();
            Assert.That(references, Is.EquivalentTo(expectedReferences), "the assemblies " + sample + " references");
            // Only the CSharpFunctionalExtensions sample names a DLL. The others may get it too, as auto-referenced.
            if (precompiled != null)
                Assert.That(compiled.compiledAssemblyReferences.Select(Slashes),
                    Has.Some.EndsWith("Assets/Plugins/" + precompiled), "precompiledReferences: " + precompiled);
            Assert.That(compiled.defines.Contains("NOPE_UNITASK"), Is.EqualTo(NopeUniTask), "NOPE_UNITASK defined");
            Assert.That(compiled.defines.Contains("NOPE_AWAITABLE"), Is.EqualTo(NopeAwaitable), "NOPE_AWAITABLE defined");
            foreach (var versionDefine in versionDefines)
                Assert.That(compiled.defines, Does.Contain(versionDefine), "the version define " + versionDefine);

            Assert.That(player, Is.Not.Null, sample + " is not compiled into players (an Editor-only asmdef?)");
            Assert.That(player.defines.Contains("NOPE_UNITASK"), Is.EqualTo(NopeUniTask), "NOPE_UNITASK defined in players");
            Assert.That(player.defines.Contains("NOPE_AWAITABLE"), Is.EqualTo(NopeAwaitable), "NOPE_AWAITABLE defined in players");
        }

        [Test]
        public void TheCfeSampleAssembly_HoldsTheConversions_AndTheTaskBridgeExactlyWithNopeUniTask()
        {
            var loaded = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == CfeSample);
            Assert.That(loaded, Is.Not.Null, CfeSample + " is not loaded in the Editor");

            var references = loaded.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            Assert.That(references, Does.Contain(Cfe).And.Contain("NOPE.Runtime"));
            // The compiler keeps only the references the code uses: UniTask is there through the bridge alone, so
            // NOPE_UNITASK decides, not the installed package.
            Assert.That(references.Contains(UniTask), Is.EqualTo(NopeUniTask), "UniTask among " + string.Join(", ", references));

            var methods = loaded.GetExportedTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .ToArray();
            Assert.That(methods.Where(m => Mentions(m, Cfe)), Is.Not.Empty, "conversions from or to " + Cfe);
            var bridge = methods.Where(m => Mentions(m, UniTask)).Select(m => m.DeclaringType.Name + "." + m.Name);
            if (NopeUniTask)
            {
                Assert.That(bridge, Is.Not.Empty, "with NOPE_UNITASK, the Task bridge (ToNope() of a Task, to UniTask)");
            }
            else
            {
                Assert.That(bridge, Is.Empty, "without NOPE_UNITASK, nothing of the sample uses UniTask");
            }
        }

        private static string[] WithUniTaskIfInstalled(params string[] references) =>
            UniTaskInstalled ? references.Concat(new[] { UniTask }).ToArray() : references;

        private static string Slashes(string path) => path.Replace('\\', '/');

        private static bool Mentions(MethodInfo method, string assembly) =>
            Mentions(method.ReturnType, assembly) || method.GetParameters().Any(p => Mentions(p.ParameterType, assembly));

        private static bool Mentions(Type type, string assembly)
        {
            if (type.HasElementType)
            {
                return Mentions(type.GetElementType(), assembly);
            }

            if (type.IsGenericParameter)
            {
                return false;
            }

            return type.Assembly.GetName().Name == assembly
                || (type.IsGenericType && type.GetGenericArguments().Any(t => Mentions(t, assembly)));
        }
    }
}
