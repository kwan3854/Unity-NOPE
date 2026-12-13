using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Coexistence.Tests
{
    /// <summary>
    /// The Unity half of the coexistence smoke test (#109, dotnet/tests/NOPE.Coexistence/README.md). Compiling
    /// AllNamespaces.cs with the four libraries is most of the test; these tests run what it holds and check that
    /// it imports every namespace of the libraries.
    /// </summary>
    public sealed class CoexistenceTests
    {
        /// <summary>The runtime assemblies of UniTask, R3, MessagePipe and VContainer that must be loaded: a check of nothing fails.</summary>
        private static readonly string[] Expected =
        {
            "MemoryPack.Core", "MemoryPack.Unity", "MessagePipe", "MessagePipe.VContainer", "R3", "R3.Unity", "UniTask", "UniTask.Linq", "VContainer",
        };

        private static readonly Regex Using = new Regex(@"^\s*using\s+(?!static\b)([\w.]+)\s*;", RegexOptions.CultureInvariant);

        [Test]
        public void Scenario_RunsTheFourLibrariesWithNope()
        {
            Assert.That(
                AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name),
                Does.Contain("NOPE.R3"),
                "NOPE.R3 must compile automatically when com.cysharp.r3 is installed");

            Assert.That(
                AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name),
                Does.Contain("NOPE.MemoryPack"),
                "NOPE.MemoryPack must compile automatically when com.cysharp.memorypack is installed");

            var (sum, errors) = Scenario.Run("1", "2", "x", "-3");

            Assert.That(sum, Is.EqualTo(30), "1 and 2, each times 10, through VContainer, MessagePipe, R3 and NOPE");
            Assert.That(errors, Is.EqualTo("not a number: x, negative: -3"));
        }

        [Test]
        public void AllNamespaces_ImportsEveryNamespaceOfTheLibraries()
        {
            var libraries = AppDomain.CurrentDomain.GetAssemblies()
                .Where(assembly => IsLibrary(assembly.GetName().Name))
                .OrderBy(assembly => assembly.GetName().Name, StringComparer.Ordinal)
                .ToList();
            Assert.That(libraries.Select(assembly => assembly.GetName().Name), Is.SupersetOf(Expected));

            var namespaces = libraries
                .SelectMany(assembly => assembly.GetExportedTypes())
                .Select(type => type.Namespace)
                .Where(name => !string.IsNullOrEmpty(name) && !IsUnder(name, "System") && !IsUnder(name, "Microsoft"))
                .Distinct()
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
            var imported = Imported(Path.Combine(Application.dataPath, "Coexistence", "AllNamespaces.cs"));
            TestContext.WriteLine("assemblies: " + string.Join(", ", libraries.Select(assembly => assembly.GetName().Name)));
            TestContext.WriteLine("namespaces: " + string.Join(", ", namespaces));

            Assert.That(namespaces.Where(name => !imported.Contains(name)), Is.Empty, "namespaces with public types that AllNamespaces.cs does not import");
        }

        /// <summary>A runtime assembly of one of the four libraries: not an Editor or a code-generation assembly.</summary>
        private static bool IsLibrary(string name)
        {
            return new[] { "MemoryPack", "MessagePipe", "R3", "UniTask", "VContainer" }.Any(prefix => IsUnder(name, prefix))
                && !name.Contains(".Editor") && !name.Contains("CodeGen") && !name.Contains("Tests");
        }

        private static bool IsUnder(string name, string prefix)
        {
            return name == prefix || name.StartsWith(prefix + ".", StringComparison.Ordinal);
        }

        private static HashSet<string> Imported(string path)
        {
            var imported = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in File.ReadAllLines(path))
            {
                var match = Using.Match(line);
                if (match.Success) imported.Add(match.Groups[1].Value);
            }

            return imported;
        }
    }
}
