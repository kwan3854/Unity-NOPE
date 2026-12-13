using System.Collections.Concurrent;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers
{
    /// <summary>
    /// Decides what is test code, which NOPE003, NOPE004 and NOPE005 do not analyze: a test reads <c>Value</c> to
    /// say what it expects, allocates what never reaches a player, and makes a Maybe of a destroyed object to show
    /// what <c>From</c> does with it.
    ///
    /// A reference to NUnit says nothing. Unity's built-in com.unity.ext.nunit (2.0.5 in Unity 6) imports
    /// nunit.framework.dll as auto-referenced, so every assembly that does not override its references sees the
    /// namespace NUnit.Framework, Assembly-CSharp and the asmdefs of a game included. Test code is decided per
    /// symbol instead, as NUnit finds tests: every member of a test class. A class is a test class when
    /// <list type="bullet">
    /// <item>it carries <c>TestFixture</c> or <c>TestFixtureSource</c>,</item>
    /// <item>it declares a method that carries one of NUnit's <c>Test</c>, <c>TestCase</c>, <c>TestCaseSource</c>,
    /// <c>Theory</c>, <c>SetUp</c>, <c>TearDown</c>, <c>OneTimeSetUp</c>, <c>OneTimeTearDown</c>, or one of Unity's
    /// <c>UnityTest</c>, <c>UnitySetUp</c>, <c>UnityTearDown</c> (NUnit runs such a class without <c>TestFixture</c>),</item>
    /// <item>it derives from a test class, or is nested in one.</item>
    /// </list>
    /// An attribute counts by its namespace and name, so every build of NUnit does (Unity's Test Framework brings its
    /// own), and so does an attribute that derives from one.
    ///
    /// One signal per assembly is kept, because only test assemblies have it: a reference to UnityEngine.TestRunner,
    /// the assembly of Unity's Test Framework. Its asmdef says <c>autoReferenced: false</c>, so an assembly references
    /// it only by naming it, as a test assembly does (the Test Framework's template, <c>optionalUnityReferences:
    /// TestAssemblies</c>). There the helpers, fakes and builders that carry no attribute are test code too. A .NET
    /// test project has no such signal (its NUnit reference is all NUnit gives), so there test classes count alone.
    /// </summary>
    internal sealed class TestCode
    {
        private const string TestRunnerAssemblyName = "UnityEngine.TestRunner";

        private static readonly string[] NUnitAttributes =
        {
            "TestAttribute", "TestCaseAttribute", "TestCaseSourceAttribute", "TheoryAttribute", "SetUpAttribute", "TearDownAttribute",
            "OneTimeSetUpAttribute", "OneTimeTearDownAttribute", "TestFixtureAttribute", "TestFixtureSourceAttribute",
        };

        private static readonly string[] UnityAttributes = { "UnityTestAttribute", "UnitySetUpAttribute", "UnityTearDownAttribute" };

        private readonly ConcurrentDictionary<INamedTypeSymbol, bool> _classes = new ConcurrentDictionary<INamedTypeSymbol, bool>(SymbolEqualityComparer.Default);

        /// <summary>True when the compilation references UnityEngine.TestRunner: a test assembly of Unity's Test Framework, all of it test code.</summary>
        public static bool IsTestAssembly(Compilation compilation) => compilation.ReferencedAssemblyNames.Any(assembly => assembly.Name == TestRunnerAssemblyName);

        /// <summary>True when <paramref name="member"/>, the member that holds the analyzed code, is in a test class.</summary>
        public bool Contains(ISymbol member)
        {
            for (var type = member.ContainingType; type != null; type = type.ContainingType)
            {
                if (IsTestClass(type)) return true;
            }

            return false;
        }

        private bool IsTestClass(INamedTypeSymbol type) => _classes.GetOrAdd(type.OriginalDefinition, Find);

        private bool Find(INamedTypeSymbol type)
        {
            if (CarriesTestAttribute(type) || type.GetMembers().Any(member => member is IMethodSymbol && CarriesTestAttribute(member))) return true;
            return type.BaseType != null && IsTestClass(type.BaseType);
        }

        private static bool CarriesTestAttribute(ISymbol symbol) => symbol.GetAttributes().Any(attribute => IsTestAttribute(attribute.AttributeClass));

        private static bool IsTestAttribute(INamedTypeSymbol attribute)
        {
            for (var current = attribute; current != null; current = current.BaseType)
            {
                if (NopeRuntime.IsInNamespace(current, "NUnit", "Framework") && NUnitAttributes.Contains(current.Name)) return true;
                if (NopeRuntime.IsInNamespace(current, "UnityEngine", "TestTools") && UnityAttributes.Contains(current.Name)) return true;
            }

            return false;
        }
    }
}
