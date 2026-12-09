using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// What each analyzer asks of the compiler when it is loaded. A Unity project compiles many assemblies
    /// on every script change, so an analyzer that blocks concurrent analysis, or that reads generated
    /// code, is paid for in every one of them.
    /// </summary>
    [TestFixture]
    public class InitializeTests
    {
        [Test]
        public void Initialize_EveryAnalyzer_RunsConcurrently()
        {
            foreach (var analyzer in Shipped.Analyzers())
            {
                var context = new Recording();
                analyzer.Initialize(context);

                Assert.IsTrue(context.Concurrent, analyzer.GetType().Name);
            }
        }

        [Test]
        public void Initialize_EveryAnalyzer_LeavesGeneratedCodeAlone()
        {
            foreach (var analyzer in Shipped.Analyzers())
            {
                var context = new Recording();
                analyzer.Initialize(context);

                Assert.AreEqual(GeneratedCodeAnalysisFlags.None, context.GeneratedCode, analyzer.GetType().Name);
            }
        }

        [Test]
        public void Initialize_EveryAnalyzer_RegistersOnlyACompilationStart()
        {
            // Everything else is registered per compilation, after the check for the NOPE.Runtime reference (ReachTests).
            foreach (var analyzer in Shipped.Analyzers())
            {
                var context = new Recording();
                analyzer.Initialize(context);

                Assert.AreEqual(1, context.CompilationStarts, analyzer.GetType().Name);
                Assert.AreEqual(0, context.Others, analyzer.GetType().Name);
            }
        }

        /// <summary>An analysis context that only counts what is asked of it.</summary>
        private sealed class Recording : AnalysisContext
        {
            public bool Concurrent { get; private set; }

            public GeneratedCodeAnalysisFlags? GeneratedCode { get; private set; }

            public int CompilationStarts { get; private set; }

            public int Others { get; private set; }

            public override void EnableConcurrentExecution() => Concurrent = true;

            public override void ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags analysisMode) => GeneratedCode = analysisMode;

            public override void RegisterCompilationStartAction(Action<CompilationStartAnalysisContext> action) => CompilationStarts++;

            public override void RegisterCompilationAction(Action<CompilationAnalysisContext> action) => Others++;

            public override void RegisterSemanticModelAction(Action<SemanticModelAnalysisContext> action) => Others++;

            public override void RegisterSymbolAction(Action<SymbolAnalysisContext> action, ImmutableArray<SymbolKind> symbolKinds) => Others++;

            public override void RegisterCodeBlockStartAction<TLanguageKindEnum>(Action<CodeBlockStartAnalysisContext<TLanguageKindEnum>> action) => Others++;

            public override void RegisterCodeBlockAction(Action<CodeBlockAnalysisContext> action) => Others++;

            public override void RegisterSyntaxTreeAction(Action<SyntaxTreeAnalysisContext> action) => Others++;

            public override void RegisterSyntaxNodeAction<TLanguageKindEnum>(Action<SyntaxNodeAnalysisContext> action, ImmutableArray<TLanguageKindEnum> syntaxKinds) => Others++;

            public override void RegisterOperationAction(Action<OperationAnalysisContext> action, ImmutableArray<OperationKind> operationKinds) => Others++;

            public override void RegisterOperationBlockAction(Action<OperationBlockAnalysisContext> action) => Others++;

            public override void RegisterOperationBlockStartAction(Action<OperationBlockStartAnalysisContext> action) => Others++;

            public override void RegisterSymbolStartAction(Action<SymbolStartAnalysisContext> action, SymbolKind symbolKind) => Others++;
        }
    }
}
