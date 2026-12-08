using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers
{
    /// <summary>The diagnostics of this assembly. AnalyzerReleases.Unshipped.md lists the same ids and severities.</summary>
    internal static class Rules
    {
        /// <summary>
        /// The default severity of every rule.
        ///
        /// It is Info because the rules arrive in a minor release (#146): a project that compiled with
        /// NOPE 1.5.0 must still compile, also when it treats warnings as errors. The compiler never
        /// raises an Info diagnostic to an error, and it prints one only in a build that writes an error
        /// log (-errorlog). So nothing changes for a project until it asks for the rules (a ruleset or
        /// .globalconfig line; README, "Analyzers").
        /// Changing this value is the maintainer's decision.
        /// </summary>
        public const DiagnosticSeverity DefaultSeverity = DiagnosticSeverity.Info;

        private const string Category = "Reliability";
        private const string HelpLink = "https://github.com/kwan3854/Unity-NOPE#analyzers";

        public static readonly DiagnosticDescriptor IgnoredResult = new DiagnosticDescriptor(
            "NOPE001",
            "A result is ignored",
            "The {0} from '{1}' is ignored: a failure would vanish here. Handle it, return it, or discard it explicitly with '_ ='.",
            Category,
            DefaultSeverity,
            isEnabledByDefault: true,
            description: "A call returns a NOPE Result, directly or as the result of a Task, ValueTask, UniTask or Awaitable, and the statement drops it. Nothing then notices a failure. Use the result, return it, or write '_ =' to show that dropping it is intended.",
            helpLinkUri: HelpLink);

        public static readonly DiagnosticDescriptor SwallowedCancellation = new DiagnosticDescriptor(
            "NOPE002",
            "A catch swallows cancellation",
            "This catch also catches the OperationCanceledException of the awaits in its try block, so a cancelled operation goes on as if it had failed. Catch OperationCanceledException first, or add 'when (!(e is OperationCanceledException))'.",
            Category,
            DefaultSeverity,
            isEnabledByDefault: true,
            description: "A catch of System.Exception, or a catch without a type, follows a try block that awaits. Cancelling an awaited operation throws OperationCanceledException, which this catch handles like any failure. Let cancellation pass: catch OperationCanceledException in an earlier clause, exclude it with a filter, or rethrow.",
            helpLinkUri: HelpLink);
    }
}
