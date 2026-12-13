using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers
{
    /// <summary>The diagnostics of this assembly. AnalyzerReleases.Shipped.md lists the same ids and severities (release 1.6.0).</summary>
    internal static class Rules
    {
        /// <summary>
        /// The category of both rules, and theirs alone. A project that raises a whole category of
        /// analyzer diagnostics (dotnet_analyzer_diagnostic.category-Reliability.severity = error, for the
        /// CA2xxx rules) does not raise these rules with it.
        /// </summary>
        public const string Category = "NOPE";

        /// <summary>
        /// NOPE001 is a warning: an ignored result is almost always a bug, and it should show without any
        /// configuration (maintainer's decision, #146). The price is stated in the CHANGELOG: an assembly
        /// that treats warnings as errors and ignores a result no longer compiles. So does one whose
        /// .globalconfig raises every analyzer diagnostic (dotnet_analyzer_diagnostic.severity = error).
        /// </summary>
        public const DiagnosticSeverity IgnoredResultSeverity = DiagnosticSeverity.Warning;

        /// <summary>
        /// NOPE002 is off until a project asks for it by its id (a ruleset or .globalconfig line; README,
        /// "Analyzers"), and then it is Info unless the line says otherwise. It is broader than NOPE001: it
        /// reports a catch of everything after an await in every assembly that references NOPE.Runtime,
        /// with or without a Result in sight. A rule that is not enabled by default is not raised by the
        /// bulk settings either (dotnet_analyzer_diagnostic.severity), so nothing but its own id turns it on.
        /// </summary>
        public const DiagnosticSeverity SwallowedCancellationSeverity = DiagnosticSeverity.Info;

        /// <summary>See <see cref="SwallowedCancellationSeverity"/>.</summary>
        public const bool SwallowedCancellationEnabledByDefault = false;

        private const string HelpLink = "https://github.com/kwan3854/Unity-NOPE#analyzers";

        public static readonly DiagnosticDescriptor IgnoredResult = new DiagnosticDescriptor(
            "NOPE001",
            "A result is ignored",
            "The {0} from '{1}' is ignored: a failure would vanish here. Handle it, return it, or discard it explicitly with '_ ='.",
            Category,
            IgnoredResultSeverity,
            isEnabledByDefault: true,
            description: "A call returns a NOPE Result, directly or as the result of a Task, ValueTask, UniTask or Awaitable, and the statement drops it. Nothing then notices a failure. Use the result, return it, or write '_ =' to show that dropping it is intended.",
            helpLinkUri: HelpLink);

        public static readonly DiagnosticDescriptor SwallowedCancellation = new DiagnosticDescriptor(
            "NOPE002",
            "A catch swallows cancellation",
            "This catch also catches the OperationCanceledException of the awaits in its try block, so a cancelled operation goes on as if it had failed. Catch OperationCanceledException first, or add 'when (!(e is OperationCanceledException))'.",
            Category,
            SwallowedCancellationSeverity,
            isEnabledByDefault: SwallowedCancellationEnabledByDefault,
            description: "A catch of System.Exception or System.SystemException, or a catch without a type, follows a try block that awaits. Cancelling an awaited operation throws OperationCanceledException, which this catch handles like any failure. Let cancellation pass: catch OperationCanceledException in an earlier clause, exclude it with a filter, or rethrow.",
            helpLinkUri: HelpLink);
    }
}
