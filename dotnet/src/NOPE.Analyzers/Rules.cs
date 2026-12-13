using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers
{
    /// <summary>The diagnostics of this assembly. AnalyzerReleases.Shipped.md lists the same ids and severities (release 1.6.0).</summary>
    internal static class Rules
    {
        /// <summary>
        /// The category of every rule here, and theirs alone. A project that raises a whole category of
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

        /// <summary>
        /// NOPE003 is off until a project asks for it by its id, like NOPE002, and Info when on. Code can
        /// know a result's state without a check the rule sees (a test that asserts it, a helper that
        /// validated it), so the rule asks to be chosen. Turning a rule on by default is the maintainer's
        /// decision (CONTRIBUTING.md).
        /// </summary>
        public const DiagnosticSeverity UncheckedValueSeverity = DiagnosticSeverity.Info;

        /// <summary>See <see cref="UncheckedValueSeverity"/>.</summary>
        public const bool UncheckedValueEnabledByDefault = false;

        /// <summary>
        /// NOPE004 is off until a project asks for it by its id, and Info when on. It is about allocation, not
        /// correctness: a capturing lambda is right, only slower, and most code does not run often enough for
        /// it to matter. A project that measures its hot paths turns it on there.
        /// </summary>
        public const DiagnosticSeverity CapturingLambdaSeverity = DiagnosticSeverity.Info;

        /// <summary>See <see cref="CapturingLambdaSeverity"/>.</summary>
        public const bool CapturingLambdaEnabledByDefault = false;

        /// <summary>
        /// NOPE005 is off until a project asks for it by its id, and Info when on. A Maybe of an object that is
        /// alive when it is made is right with From too, and code often knows that it is: the rule cannot, so a
        /// project chooses it.
        /// </summary>
        public const DiagnosticSeverity MaybeOfUnityObjectSeverity = DiagnosticSeverity.Info;

        /// <summary>See <see cref="MaybeOfUnityObjectSeverity"/>.</summary>
        public const bool MaybeOfUnityObjectEnabledByDefault = false;

        /// <summary>
        /// NOPE006, NOPE007 and NOPE008 (#306) are off until a project asks for them by their ids, like
        /// NOPE002, and Info when on. The audit of #84 asked for NOPE006 at Warning; turning a rule on, or
        /// making it a warning, by default is the maintainer's decision (CONTRIBUTING.md), so a project
        /// chooses both: a line such as dotnet_diagnostic.NOPE006.severity = warning.
        /// </summary>
        public const DiagnosticSeverity AsyncCallbackSeverity = DiagnosticSeverity.Info;

        /// <summary>See <see cref="AsyncCallbackSeverity"/>.</summary>
        public const DiagnosticSeverity DefaultResultSeverity = DiagnosticSeverity.Info;

        /// <summary>See <see cref="AsyncCallbackSeverity"/>.</summary>
        public const DiagnosticSeverity NullArgumentSeverity = DiagnosticSeverity.Info;

        /// <summary>See <see cref="AsyncCallbackSeverity"/>.</summary>
        public const bool AsyncCallbackEnabledByDefault = false;

        /// <summary>See <see cref="AsyncCallbackSeverity"/>.</summary>
        public const bool DefaultResultEnabledByDefault = false;

        /// <summary>See <see cref="AsyncCallbackSeverity"/>.</summary>
        public const bool NullArgumentEnabledByDefault = false;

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

        public static readonly DiagnosticDescriptor UncheckedValue = new DiagnosticDescriptor(
            "NOPE003",
            "Value or Error is read without a check",
            "'{0}' can throw: {1}",
            Category,
            UncheckedValueSeverity,
            isEnabledByDefault: UncheckedValueEnabledByDefault,
            description: "Value throws on a failed Result and on an empty Maybe, and Error throws on a successful Result. The rule follows the Results and Maybes that a method gets from calls and awaits, and reports a read that a path reaches without a check of IsSuccess, IsFailure, HasValue or HasNoValue, or that every path reaches in the wrong state. Values from parameters, fields and properties, and values the code has passed on, are not followed.",
            helpLinkUri: HelpLink);

        public static readonly DiagnosticDescriptor CapturingLambda = new DiagnosticDescriptor(
            "NOPE004",
            "A capturing lambda where a state can be passed",
            "The lambda captures {0}, so each call allocates a closure and a delegate. '{1}' has an overload that passes a state to the lambda: pass '{2}' as the state, and the lambda captures nothing.",
            Category,
            CapturingLambdaSeverity,
            isEnabledByDefault: CapturingLambdaEnabledByDefault,
            description: "A lambda that uses a local, a parameter or 'this' of the code around it captures it: each time the lambda is created, the compiler allocates a closure and a new delegate. Map, Bind, Tap, Ensure, Match and other methods of NOPE have an overload that takes a value as a state and passes it to the lambda as its last parameter. A lambda that reads only its parameters captures nothing, and the compiler creates it once. The rule reports a capturing lambda only where such an overload exists for the same call.",
            helpLinkUri: HelpLink);

        public static readonly DiagnosticDescriptor MaybeOfUnityObject = new DiagnosticDescriptor(
            "NOPE005",
            "Maybe.From of a UnityEngine.Object",
            "{0} keeps a destroyed {1} as a value, because a destroyed UnityEngine.Object is not null in C#. Use '{2}.FromAlive', which makes it None.",
            Category,
            MaybeOfUnityObjectSeverity,
            isEnabledByDefault: MaybeOfUnityObjectEnabledByDefault,
            description: "Unity's == says that a destroyed UnityEngine.Object is null, but Maybe<T>.From and the conversion to Maybe<T> compare with null as C# does: a destroyed object becomes a Maybe with a value, whose HasValue is true. Maybe<T>.FromAlive asks Unity, and makes a destroyed object None. The rule reports From and the conversion of a value whose type derives from UnityEngine.Object. Like any Unity API, FromAlive belongs on the main thread.",
            helpLinkUri: HelpLink);

        public static readonly DiagnosticDescriptor AsyncCallback = new DiagnosticDescriptor(
            "NOPE006",
            "An async lambda is passed as a synchronous callback",
            "'{0}' takes this async lambda as a synchronous callback: {1}. Use an async overload (NOPE_UNITASK or NOPE_AWAITABLE), or do the asynchronous work before or after the call.",
            Category,
            AsyncCallbackSeverity,
            isEnabledByDefault: AsyncCallbackEnabledByDefault,
            description: "An async lambda or anonymous method is passed to a NOPE method whose parameter is a synchronous delegate. With an Action parameter, the lambda runs as async void: the chain goes on before the lambda ends, and an exception in it goes to the synchronization context instead of into the Result. With a Func parameter whose return type becomes the type argument of the returned Result or Maybe (Map, Select, MapError), the returned value holds a task that nothing awaits. This happens where no async overload of the operator fits, for example in a project without NOPE_UNITASK or NOPE_AWAITABLE.",
            helpLinkUri: HelpLink);

        public static readonly DiagnosticDescriptor DefaultResult = new DiagnosticDescriptor(
            "NOPE007",
            "A Result is created as default",
            "'{0}' is a failure whose error is {1}: no code chose this outcome, and code that reads Error gets {1}. Create the Result with Success or Failure.",
            Category,
            DefaultResultSeverity,
            isEnabledByDefault: DefaultResultEnabledByDefault,
            description: "default(Result<T, E>) and new Result<T, E>() make a failed Result whose error is default(E), null for a reference type. Nothing in the code chose that failure, and a handler that reads the error (Match, TapError, MapError) fails far from where the value was made. Test code is not analyzed: a test builds such a value on purpose.",
            helpLinkUri: HelpLink);

        public static readonly DiagnosticDescriptor NullArgument = new DiagnosticDescriptor(
            "NOPE008",
            "A Result is created with a constant null",
            "The {0} of this {1} is a constant null: Result does not check its arguments, so {2}",
            Category,
            NullArgumentSeverity,
            isEnabledByDefault: NullArgumentEnabledByDefault,
            description: "Result<T, E>.Failure(null), Result<T, E>.Success(null), or a constant null converted to a Result. The runtime does not check these arguments on purpose (the cost would be paid on every call), so the null goes on to whatever reads Error or Value. A type argument declared nullable (string?, int?) says that null is meant, and is not reported. Test code is not analyzed: a test builds such a value on purpose.",
            helpLinkUri: HelpLink);
    }
}
