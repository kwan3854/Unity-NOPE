using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace NOPE.Analyzers
{
    /// <summary>
    /// NOPE003: <c>Value</c> or <c>Error</c> is read where it can throw: <c>Value</c> of a Result that
    /// may be a failure, <c>Error</c> of one that may be a success, <c>Value</c> of a Maybe that may be
    /// empty.
    ///
    /// Reported, in each function (a method, a lambda, a local function): a read whose receiver is a fresh
    /// value (a call or an await that returns a Result or a Maybe, kept in a local or read at once) that a
    /// path reaches without a check; and a read that every path reaches with the wrong state, such as
    /// <c>Value</c> in the branch where <c>IsFailure</c> was true.
    ///
    /// Not reported, because the rule would guess: a value from a parameter, a field or a property; a
    /// local that a lambda or a local function captures, that is passed by <c>ref</c> into a ref local or
    /// is used in a finally block; a value after any use other than the read (passed to a method, which
    /// may have checked it); a read where the paths disagree (a success on one, a failure on another).
    /// A read in a lambda that becomes an expression tree is not reported either: it is never run.
    ///
    /// Test classes are not analyzed (<see cref="TestCode"/>), whatever the assembly references. In a test a read that
    /// throws fails the test, and that is how a test says what it expects:
    /// <c>Assert.That(Parse("1").Value, Is.EqualTo(1))</c>. NOPE's own suite has 82 such reads (#84), all of them
    /// in assertions or in code that a test runs.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class UncheckedValueAnalyzer : DiagnosticAnalyzer
    {
        /// <summary>
        /// The property of a diagnostic whose read a path reaches without a check. The code fix (#305) guards such a
        /// read; a read that every path reaches in the wrong state has no guard that would be right, and no property.
        /// </summary>
        internal const string UncheckedProperty = "Unchecked";

        private const int LongestShownRead = 60;

        private static readonly ImmutableDictionary<string, string> Unchecked = ImmutableDictionary<string, string>.Empty.Add(UncheckedProperty, "true");

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rules.UncheckedValue);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var result = NopeRuntime.FindResult(start.Compilation);
                if (result == null) return;
                var types = new StateTypes(result, NopeRuntime.FindMaybe(result));
                var tests = new TestCode();
                start.RegisterOperationBlockAction(block => Analyze(block, types, tests));
            });
        }

        private static void Analyze(OperationBlockAnalysisContext context, StateTypes types, TestCode tests)
        {
            foreach (var root in context.OperationBlocks)
            {
                // A graph costs more than a walk of the operations: one is built only where a read is, and a
                // lambda's or a local function's only where it holds one. Whether the code is a test is asked there too.
                var scan = new Scan(types);
                scan.Visit(root);
                if (!scan.Reads) continue;
                if (tests.Contains(context.OwningSymbol)) return;
                scan.FindCaptured(root);
                Analyze(context, context.GetControlFlowGraph(root), types, scan);
            }
        }

        /// <summary>Reports the reads of <paramref name="graph"/>'s function, and goes on into its lambdas and local functions that hold a read.</summary>
        private static void Analyze(OperationBlockAnalysisContext context, ControlFlowGraph graph, StateTypes types, Scan scan)
        {
            var declared = new List<ILocalSymbol>();
            Declare(graph.Root, declared);
            var unfollowed = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
            var lambdas = new List<IFlowAnonymousFunctionOperation>();
            foreach (var block in graph.Blocks)
            {
                var inFinally = InFinally(block);
                foreach (var operation in BlockOperations(block))
                {
                    foreach (var descendant in operation.DescendantsAndSelf())
                    {
                        switch (descendant)
                        {
                            // A finally block runs on the way out of its try, and the graph does not put it on
                            // those paths. A ref local is another name for the variable.
                            case ILocalReferenceOperation reference when inFinally || IsRefTaken(reference):
                                unfollowed.Add(reference.Local);
                                break;
                            case IFlowAnonymousFunctionOperation lambda when scan.Functions.Contains(lambda.Symbol):
                                lambdas.Add(lambda);
                                break;
                        }
                    }
                }
            }

            var followed = new List<ILocalSymbol>();
            foreach (var local in declared)
            {
                if (local.RefKind != RefKind.None || !types.IsState(local.Type)) continue;
                if (scan.Captured.Contains(local) || unfollowed.Contains(local)) continue;
                followed.Add(local);
            }

            foreach (var read in StateFlow.Run(graph, types, followed)) Report(context, read);
            foreach (var lambda in lambdas) Analyze(context, graph.GetAnonymousFunctionControlFlowGraph(lambda), types, scan);
            foreach (var local in graph.LocalFunctions)
            {
                if (scan.Functions.Contains(local)) Analyze(context, graph.GetLocalFunctionControlFlowGraph(local), types, scan);
            }
        }

        private static void Declare(ControlFlowRegion region, List<ILocalSymbol> declared)
        {
            declared.AddRange(region.Locals);
            foreach (var nested in region.NestedRegions) Declare(nested, declared);
        }

        private static IEnumerable<IOperation> BlockOperations(BasicBlock block)
        {
            foreach (var operation in block.Operations) yield return operation;
            if (block.BranchValue != null) yield return block.BranchValue;
        }

        private static bool InFinally(BasicBlock block)
        {
            for (var region = block.EnclosingRegion; region != null; region = region.EnclosingRegion)
            {
                if (region.Kind == ControlFlowRegionKind.Finally) return true;
            }

            return false;
        }

        private static bool IsRefTaken(ILocalReferenceOperation reference)
        {
            return reference.Parent is ISimpleAssignmentOperation assignment && assignment.IsRef && assignment.Value == reference;
        }

        private static void Report(OperationBlockAnalysisContext context, StateRead read)
        {
            var reason = Reason(read);
            if (reason == null) return;

            var syntax = read.Operation.Syntax;
            var location = syntax is MemberAccessExpressionSyntax member ? member.Name.GetLocation() : syntax.GetLocation();
            var properties = (read.Facts & StateFlow.Unchecked) != 0 ? Unchecked : ImmutableDictionary<string, string>.Empty;
            context.ReportDiagnostic(Diagnostic.Create(Rules.UncheckedValue, location, properties, Shown(syntax), reason));
        }

        /// <summary>The second argument of the message, or null when the read is not reported.</summary>
        private static string Reason(StateRead read)
        {
            if ((read.Facts & StateFlow.Unchecked) != 0)
            {
                switch (read.Access)
                {
                    case StateAccess.ResultValue:
                        return "a path reaches it without a check of IsSuccess or IsFailure, and it throws on a failure. Check first, or use TryGetValue, Match or GetValueOrDefault";
                    case StateAccess.ResultError:
                        return "a path reaches it without a check of IsSuccess or IsFailure, and it throws on a success. Check first, or use TryGetError or Match";
                    default:
                        return "a path reaches it without a check of HasValue or HasNoValue, and it throws on an empty Maybe. Check first, or use TryGetValue, Match or GetValueOrDefault";
                }
            }

            switch (read.Access)
            {
                case StateAccess.ResultValue when read.Facts == StateFlow.Failure:
                    return "on every path to it the result is a failure, so it throws";
                case StateAccess.ResultError when read.Facts == StateFlow.Success:
                    return "on every path to it the result is a success, so it throws";
                case StateAccess.MaybeValue when read.Facts == StateFlow.Failure:
                    return "on every path to it the Maybe is empty, so it throws";
                default:
                    return null;
            }
        }

        /// <summary>
        /// The read as the message shows it: on one line, and only its end when it is long. The text of a
        /// node has no trivia before or after it, so it starts and ends with a token.
        /// </summary>
        private static string Shown(SyntaxNode syntax)
        {
            var text = new StringBuilder();
            var space = false;
            foreach (var c in syntax.ToString())
            {
                if (char.IsWhiteSpace(c))
                {
                    space = true;
                    continue;
                }

                if (space) text.Append(' ');
                space = false;
                text.Append(c);
            }

            return text.Length <= LongestShownRead ? text.ToString() : "..." + text.ToString(text.Length - LongestShownRead + 3, LongestShownRead - 3);
        }

        /// <summary>
        /// One look at a block's operations: whether it holds a read the rule may report, the lambdas and
        /// local functions that hold one (or a function that does), and the locals that a lambda or a local
        /// function captures.
        /// </summary>
        private sealed class Scan
        {
            private readonly StateTypes _types;

            public Scan(StateTypes types)
            {
                _types = types;
            }

            public bool Reads;

            public readonly HashSet<ISymbol> Functions = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

            public readonly HashSet<ILocalSymbol> Captured = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);

            /// <summary>Finds the reads. Most bodies have none (in NOPE's own tests, 97 in 100), and nothing more is looked at in those.</summary>
            public void Visit(IOperation root)
            {
                foreach (var operation in root.DescendantsAndSelf())
                {
                    if (operation is IPropertyReferenceOperation property && _types.Access(property.Property) != StateAccess.None) Read(property);
                }
            }

            /// <summary>Finds the locals that a lambda or a local function uses from outside it.</summary>
            public void FindCaptured(IOperation root)
            {
                foreach (var reference in root.DescendantsAndSelf().OfType<ILocalReferenceOperation>())
                {
                    var function = Enclosing(reference);
                    if (function != null && !SymbolEqualityComparer.Default.Equals(reference.Local.ContainingSymbol, SymbolOf(function))) Captured.Add(reference.Local);
                }
            }

            /// <summary>
            /// Marks the functions around a read. A read in <c>nameof</c> is not run, and neither is one in a
            /// lambda that becomes an expression tree.
            /// </summary>
            private void Read(IOperation read)
            {
                var around = new List<ISymbol>();
                for (var current = read.Parent; current != null; current = current.Parent)
                {
                    switch (current)
                    {
                        case INameOfOperation _:
                            return;
                        case IAnonymousFunctionOperation lambda when NopeRuntime.IsInNamespace(lambda.Parent?.Type, "System", "Linq", "Expressions"):
                            return;
                        case IAnonymousFunctionOperation _:
                        case ILocalFunctionOperation _:
                            around.Add(SymbolOf(current));
                            break;
                    }
                }

                Reads = true;
                Functions.UnionWith(around);
            }

            private static IOperation Enclosing(IOperation operation)
            {
                for (var current = operation.Parent; current != null; current = current.Parent)
                {
                    if (current is IAnonymousFunctionOperation || current is ILocalFunctionOperation) return current;
                }

                return null;
            }

            private static ISymbol SymbolOf(IOperation function) => function is IAnonymousFunctionOperation lambda ? lambda.Symbol : ((ILocalFunctionOperation)function).Symbol;
        }
    }
}
