using System.Collections.Concurrent;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers
{
    /// <summary>
    /// Decides what is test code, which NOPE003, NOPE004, NOPE005, NOPE007 and NOPE008 do not analyze: a test reads
    /// <c>Value</c> to say what it expects, allocates what never reaches a player, makes a Maybe of a destroyed object
    /// to show what <c>From</c> does with it, and makes a default Result or passes null to pin down what a Result
    /// does with them.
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
    /// No signal per assembly is used, because no reference or compiler option belongs to test assemblies alone.
    /// Unity 6000.0.85f2 with com.unity.test-framework 1.6.0 compiles every Editor assembly (an asmdef for the Editor
    /// only, Assembly-CSharp-Editor) against UnityEngine.TestRunner and UnityEditor.TestRunner, although their
    /// asmdefs say <c>autoReferenced: false</c>; the assemblies of a game reference UnityEditor's modules in the
    /// Editor too, and a test assembly gets the same defines and options as any other (#84, measured from the
    /// response files of Unity's compiler). So a helper or a fake without a test attribute in a test assembly is
    /// analyzed: a project that wants a rule off there sets it in a ruleset or .globalconfig of that assembly.
    /// </summary>
    internal sealed class TestCode
    {
        private static readonly string[] NUnitAttributes =
        {
            "TestAttribute", "TestCaseAttribute", "TestCaseSourceAttribute", "TheoryAttribute", "SetUpAttribute", "TearDownAttribute",
            "OneTimeSetUpAttribute", "OneTimeTearDownAttribute", "TestFixtureAttribute", "TestFixtureSourceAttribute",
        };

        private static readonly string[] UnityAttributes = { "UnityTestAttribute", "UnitySetUpAttribute", "UnityTearDownAttribute" };

        private readonly ConcurrentDictionary<INamedTypeSymbol, bool> _classes = new ConcurrentDictionary<INamedTypeSymbol, bool>(SymbolEqualityComparer.Default);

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
