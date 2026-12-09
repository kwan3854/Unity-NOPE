using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The harness against cases that must fail. A harness that stops comparing would pass every rule test;
    /// these tests are what notices.
    /// </summary>
    [TestFixture]
    public class HarnessTests
    {
        [Test]
        public void Harness_MarkerWithoutFinding_Fails()
        {
            var failure = Assert.Throws<AssertionException>(() => Check.Members(@"
    void M()
    {
        _ = Save(); // expect NOPE001
    }"));

            StringAssert.Contains("The reported lines differ", failure.Message);
        }

        [Test]
        public void Harness_FindingWithoutMarker_Fails()
        {
            var failure = Assert.Throws<AssertionException>(() => Check.Members(@"
    void M()
    {
        Save();
    }"));

            StringAssert.Contains("The reported lines differ", failure.Message);
            StringAssert.Contains("NOPE001", failure.Message);
        }

        [Test]
        public void Harness_FindingOnAnotherLineThanTheMarker_Fails()
        {
            Assert.Throws<AssertionException>(() => Check.Members(@"
    void M()
    {
        // expect NOPE001
        Save();
    }"));
        }

        [Test]
        public void Harness_WrongRuleOnTheLine_Fails()
        {
            Assert.Throws<AssertionException>(() => Check.Members(@"
    void M()
    {
        Save(); // expect NOPE002
    }"));
        }

        [Test]
        public void Harness_TwoFindingsOnOneLine_NeedTwoMarkers()
        {
            Assert.Throws<AssertionException>(() => Check.Members(@"
    void M()
    {
        Save(); Save(); // expect NOPE001
    }"));

            Check.Members(@"
    void M()
    {
        Save(); Save(); // expect NOPE001 NOPE001
    }");
        }

        [Test]
        public void Harness_CodeThatDoesNotCompile_Fails()
        {
            var failure = Assert.Throws<AssertionException>(() => Check.Members(@"
    void M()
    {
        Missing();
    }"));

            StringAssert.Contains("does not compile", failure.Message);
            StringAssert.Contains("CS0103", failure.Message);
        }

        [Test]
        public void Harness_AnalyzerThatThrows_Fails()
        {
            var failure = Assert.Throws<AssertionException>(() => AnalyzerCase.Of("class C { }").AnalyzedBy(new ThrowingAnalyzer()).Run());

            StringAssert.Contains("An analyzer threw", failure.Message);
            StringAssert.Contains("harness self-test", failure.Message);
        }

        [Test]
        public void Harness_DiagnosticOfAnotherRule_Fails()
        {
            var failure = Assert.Throws<AssertionException>(() => AnalyzerCase.Of("class C { }").AnalyzedBy(new ForeignAnalyzer()).Run());

            StringAssert.Contains("not a NOPE rule", failure.Message);
            StringAssert.Contains("OTHER001", failure.Message);
        }

        [Test]
        public void Harness_MarkerInADisabledBranch_DoesNotCount()
        {
            const string source = World.Usings + @"
public class C
{
    Result<int, string> Save() => throw null;
    void M()
    {
#if PROBE
        Save(); // expect NOPE001
#endif
    }
}";

            AnalyzerCase.Of(source).Verify();
            Assert.AreEqual(1, AnalyzerCase.Of(source).Defining("PROBE").Verify().Findings.Count);
        }

        [Test]
        public void Harness_Finding_PrintsTheCompilerLine()
        {
            var finding = Check.Source(World.Usings + @"
public class C
{
    Result<int, string> Save() => throw null;
    void M()
    {
        Save(); // expect NOPE001
    }
}").Single();

            Assert.AreEqual("Game.cs(8,9): warning NOPE001: " + finding.Message, finding.ToString());
        }

        [DiagnosticAnalyzer(LanguageNames.CSharp)]
        private sealed class ThrowingAnalyzer : DiagnosticAnalyzer
        {
            private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor("NOPE999", "Throws", "Throws", "Test", DiagnosticSeverity.Warning, isEnabledByDefault: true);

            public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rule);

            public override void Initialize(AnalysisContext context)
            {
                context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
                context.EnableConcurrentExecution();
                context.RegisterSyntaxNodeAction(node => throw new System.InvalidOperationException("harness self-test"), SyntaxKind.ClassDeclaration);
            }
        }

        [DiagnosticAnalyzer(LanguageNames.CSharp)]
        private sealed class ForeignAnalyzer : DiagnosticAnalyzer
        {
            private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor("OTHER001", "Other", "Other", "Test", DiagnosticSeverity.Warning, isEnabledByDefault: true);

            public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rule);

            public override void Initialize(AnalysisContext context)
            {
                context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
                context.EnableConcurrentExecution();
                context.RegisterSyntaxNodeAction(node => node.ReportDiagnostic(Diagnostic.Create(Rule, node.Node.GetLocation())), SyntaxKind.ClassDeclaration);
            }
        }
    }
}
