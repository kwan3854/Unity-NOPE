// What the Unity job of the CSharpFunctionalExtensions interop sample checks once the project compiled (#216,
// .github/workflows/unity-samples.yml). Before the run, .github/scripts/prepare_sample_project.py copies the sample
// from Packages/Unity-NOPE/Samples~ to Assets/Samples, where the Package Manager imports it, and the netstandard2.0
// CSharpFunctionalExtensions.dll of the version dotnet/migration pins to Assets/Plugins. The job runs twice: with
// UniTask and NOPE_UNITASK (as this project is committed), and without both.
//
// A compiler error stops the run before these tests (the job also reads the Editor log). They check what compiled:
// that Unity built the sample's assembly from its asmdef, with the references the asmdef names, and that the Task
// bridge is in it exactly when NOPE_UNITASK is defined. They find the sample by name instead of referencing it, so an
// asmdef that Unity skips (a define constraint, an excluded platform) fails here with a message, not with CS0246.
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
        private const string Sample = "NOPE.Samples.CSharpFunctionalExtensionsInterop";
        private const string Cfe = "CSharpFunctionalExtensions";
        private const string UniTask = "UniTask";

        // Not a constant: one of the branches below would be unreachable code (CS0162).
#if NOPE_UNITASK
        private static readonly bool WithUniTask = true;
#else
        private static readonly bool WithUniTask = false;
#endif

        [Test]
        public void Unity_CompilesTheSampleFromItsAsmdef_WithTheReferencesItNames()
        {
            var compiled = CompilationPipeline.GetAssemblies(AssembliesType.Editor).SingleOrDefault(a => a.name == Sample);
            Assert.That(compiled, Is.Not.Null, "Unity compiled no assembly " + Sample + " (is the asmdef skipped?)");

            var asmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(Sample);
            Assert.That(asmdef, Does.StartWith("Assets/Samples/"), "the sample's asmdef");
            var folder = Path.GetDirectoryName(asmdef);
            var sources = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).Select(Slashes);
            Assert.That(compiled.sourceFiles.Select(Slashes), Is.EquivalentTo(sources), "every .cs file of " + folder);
            Assert.That(File.Exists(compiled.outputPath), Is.True, compiled.outputPath);

            Assert.That(compiled.compiledAssemblyReferences.Select(Slashes),
                Has.Some.EndsWith("Assets/Plugins/" + Cfe + ".dll"), "precompiledReferences: " + Cfe + ".dll");
            var references = compiled.assemblyReferences.Select(a => a.name).ToArray();
            Assert.That(references, Does.Contain("NOPE.Runtime"));
            Assert.That(references.Contains(UniTask), Is.EqualTo(WithUniTask), "UniTask among " + string.Join(", ", references));
            Assert.That(compiled.defines.Contains("NOPE_UNITASK"), Is.EqualTo(WithUniTask), "NOPE_UNITASK defined");

            // The Editor's list also holds Editor-only assemblies: an asmdef limited to the Editor would pass the checks
            // above and still be left out of every player.
            var player = CompilationPipeline.GetAssemblies(AssembliesType.Player).SingleOrDefault(a => a.name == Sample);
            Assert.That(player, Is.Not.Null, Sample + " is not compiled into players (an Editor-only asmdef?)");
            Assert.That(player.defines.Contains("NOPE_UNITASK"), Is.EqualTo(WithUniTask), "NOPE_UNITASK defined in players");
        }

        [Test]
        public void TheSampleAssembly_HoldsTheConversions_AndTheTaskBridgeExactlyWithNopeUniTask()
        {
            var loaded = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == Sample);
            Assert.That(loaded, Is.Not.Null, Sample + " is not loaded in the Editor");

            var references = loaded.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            Assert.That(references, Does.Contain(Cfe).And.Contain("NOPE.Runtime"));
            Assert.That(references.Contains(UniTask), Is.EqualTo(WithUniTask), "UniTask among " + string.Join(", ", references));

            var methods = loaded.GetExportedTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .ToArray();
            Assert.That(methods.Where(m => Mentions(m, Cfe)), Is.Not.Empty, "conversions from or to " + Cfe);
            var bridge = methods.Where(m => Mentions(m, UniTask)).Select(m => m.DeclaringType.Name + "." + m.Name);
            if (WithUniTask)
            {
                Assert.That(bridge, Is.Not.Empty, "with NOPE_UNITASK, the Task bridge (ToNope() of a Task, to UniTask)");
            }
            else
            {
                Assert.That(bridge, Is.Empty, "without NOPE_UNITASK, nothing of the sample uses UniTask");
            }
        }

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
