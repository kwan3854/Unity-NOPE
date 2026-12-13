#!/usr/bin/env python3
"""Source gates of the test suite (docs/testing/test-architecture.md, section 10): gates 7, 8 and 14.

  check_suite_sources.py shape [--root DIR]
      Gate 7, the part a compiler cannot see. BannedApiAnalyzers (dotnet/build/NOPE.BannedApis.targets) checks
      the APIs that .NET compiles; this checks every source of Assets/Tests/Suite and Assets/Tests/TestKit
      as text, including code that only Unity compiles (#if UNITY_5_3_OR_NEWER):
        - no asynchronous test or fixture lifecycle method: a [Test], [TestCase], [TestCaseSource], [Theory],
          [UnityTest], [SetUp], [TearDown], [OneTimeSetUp], [OneTimeTearDown], [UnitySetUp] or [UnityTearDown] method
          that is `async` or returns Task, ValueTask, UniTask, UniTaskVoid or Awaitable (#161);
        - [UnityTest], [UnitySetUp] and [UnityTearDown] only in Suite/UnitySmoke (the smoke set, section 3);
        - none of the waits that only exist in Unity (UniTask.Delay, DelayFrame, NextFrame, ...;
          Awaitable.NextFrameAsync, WaitForSecondsAsync, ...) and none of the banned names of
          BannedSymbols.txt, outside Suite/UnitySmoke;
        - nothing that hands work to another thread (#179, #181), outside Suite/UnitySmoke: Task.Run, Task.Factory,
          Factory.StartNew, TaskFactory, ThreadPool.QueueUserWorkItem, UnsafeQueueUserWorkItem,
          UnsafeQueueNativeOverlapped, (Unsafe)RegisterWaitForSingleObject, Parallel.For, ForEach, Invoke,
          ForAsync, ForEachAsync, TaskScheduler.Default, new Task(...), LongRunning, new Thread(...), Timer,
          TimeProvider, ITimer, PeriodicTimer, Task.Yield, YieldAwaitable, Task.ContinueWith,
          CancellationTokenSource.CancelAfter and delayed CancellationTokenSource(...) constructors,
          Task.WaitAsync, PLINQ (ParallelEnumerable, ParallelQuery, .AsParallel), BackgroundWorker,
          SynchronizationContext.Post / new SynchronizationContext(...), RunContinuationsAsynchronously, and
          typeof(Thread) / typeof(Timer).
          Work on another thread races the test, and a branch that only some runs take makes the coverage of gate 4
          differ between runs. The patterns read the code with no '@' before a name (Task.@Run is Task.Run), and the
          tokens of Task<...>.Run, Task<...>.Factory, Task<...>.Delay, Task<...>.Yield and new Task<...>(...) are
          matched one by one, so the type arguments hide nothing and every name inside them is still read (Task<Random>);
        - no conditional preprocessor directive (#if/#elif/#else/#endif) splitting a member access (., ?., ::), `new`
          or `typeof(...)`, and no type declaration deriving from a banned type (such as Task, TaskScheduler, Thread,
          Timer, Time or Assert), outside Suite/UnitySmoke (#181);
        - no target-typed new(...), outside Suite/UnitySmoke: it hides the type it creates (`Thread t = new(body);`,
          an argument whose parameter another file declares); the one exception is the constructor constraint of
          a type parameter, `where T : ..., new()` with nothing between the parentheses;
        - no using static or alias directive that names Task, Parallel, ThreadPool, Thread, Timer, TaskScheduler,
          TaskFactory, TimeProvider, ITimer, PeriodicTimer, YieldAwaitable, YieldAwaiter, CancellationTokenSource,
          ParallelEnumerable, ParallelQuery, BackgroundWorker, SynchronizationContext, TaskCreationOptions,
          TaskContinuationOptions, Stopwatch, DateTime, Random, UniTask, Awaitable, Time or Assert: it hides the
          type's name from the patterns (`using static System.Threading.Tasks.Task;`, then Run(...));
        - THREAD_HOPS (docs/testing/thread-hops.txt) allows one statement per line for a test whose purpose is the
          thread hop: the file, Namespace.Type.Method, pragma or unity-only, the statement, #issue and reason. The
          method must be the only declaration of its name in the file (no overload, no other or nested type of
          that name, no constructor, no partial type, not in both branches of an #if); the statement must occur
          once in it, token by token, hold a thread hop and no body ('{', '=>', delegate); a pragma line's
          statement stands alone between `#pragma warning disable RS0030` and `#pragma warning restore RS0030`
          (nothing else between, no directive). A rule of BANNED is never allowed, and a line that matches
          nothing fails: the list only shrinks;
        - nothing else switches the banned-API analyzer (RS0030) off for the suite (#133, #161): no `#pragma warning
          disable` that names RS0030 or names nothing, in Suite, TestKit, Regression and dotnet/tests, but the pair of
          a line of THREAD_HOPS, and no pragma of another shape than `#pragma warning disable|restore <names> //
          <comment>` (a /* */ comment on the line, a name with '@' or a \\u escape, another token or pragma: the
          compiler may read RS0030 there); no SuppressMessage or UnconditionalSuppressMessage that names RS0030, whose
          diagnostic is not a string literal, or whose diagnostic string contains a backslash escape (\\u / \\x), in
          any tracked *.cs file outside docs/ (an assembly-level one compiled into a test project reaches the whole
          project; docs/ holds documentation and audit templates that no project compiles); no
          .editorconfig but the one at the root, no .globalconfig outside
          dotnet/build/NOPE.Runtime.globalconfig and Assets/Tests/AnalyzerProbe/, and no *.ruleset or *.rsp outside
          Assets/Tests/AnalyzerProbe/ and docs/.
      The legacy folders are exempt until they are deleted (section 12).

  check_suite_sources.py skips [--root DIR] [--repo OWNER/REPO] [--offline]
      Gate 8: every [Ignore], [Explicit], [Platform], [UnityPlatform], Ignore = / IgnoreReason = / Explicit = /
      ExcludePlatform = / IncludePlatform = of a test attribute, .Ignore( / .Explicit( of a TestCaseData,
      Assert.Ignore, Assert.Inconclusive and Assume.That names an issue as #<number>, and that issue is open
      (GitHub REST API through `gh api`; GH_TOKEN in CI; #161). A kit helper that skips with the issue of its
      caller (SKIP_HELPERS) is checked at its call sites, which must pass the issue as a number. Scope: every *.cs
      under Assets/Tests, dotnet/tests and dotnet/tools. --offline checks the reasons but not the issue states.
      For every construct except [UnityPlatform], the reason is the text of the string literals of the skip's own
      argument: of Ignore = or IgnoreReason =, of Reason = for Explicit =, [Platform], ExcludePlatform = and
      IncludePlatform = (Explicit = false is no skip), and of the message argument for Assume.That; never a comment
      or another argument. UnityPlatformAttribute has no Reason property, so [UnityPlatform] must carry #<number> in
      a comment on the attribute's line or the line directly above it (for example `// #73`). The gate cannot see
      types, so it reads every .Ignore( and .Explicit( call as a TestCaseData one; a method of another type with
      that name needs an issue in its argument as well (none exists today).

  Gates 7 and 8 read the sources with cs_source.py, a C# lexer and declaration parser (interpolated, verbatim
  and raw strings, directives, attribute targets and arguments). A source it cannot read fails the gate:
  a construct it does not know is a problem, never code it skips.

  check_suite_sources.py exclusions [--root DIR] [--repo OWNER/REPO] [--offline]
      Gates 2 to 4, what the measurement cannot see: no source of Packages/Unity-NOPE/Runtime hides code from
      mutation or coverage, unless docs/testing/measurement-exclusions.txt lists the file with an open issue
      (`<path>  #<issue> <reason>`). Hiding is:
        - a comment that Stryker.NET reads as its own: STRYKER_COMMENT is the pattern of its CommentParser
          (4.16.0, the version dotnet/.config/dotnet-tools.json pins), so `//Strykerdisable all` counts as
          much as `// Stryker disable all`; and, wider than Stryker, `Stryker` then `disable` or `restore`
          anywhere in a comment;
        - a mark of generated code: `<auto-generated` or `<autogenerated` in a comment (Stryker skips such a
          file), a file name that ends in .designer.cs (Stryker skips it too);
        - any #line directive (`#line hidden` hides lines from coverlet, `#line 5 "x.cs"` moves them);
        - any `#if` / `#elif` referencing `UNITY_5_3_OR_NEWER` in a runtime file not allowlisted by exact path under
          Packages/Unity-NOPE/Runtime/Core/ in dotnet/tools/ApiCoverage/BuildRegions.cs (`UnityRegionAllowedFiles`,
          watched by Ratchet; #150/#161), or any `public` declaration inside a `#if UNITY_5_3_OR_NEWER` block;
        - ExcludeFromCodeCoverage, ExcludeFromCoverage, GeneratedCode or CompilerGenerated, as an attribute
          or any other use of the name.
      A listed file that has no such exclusion any more fails too: the list only shrinks. An exclusion removes
      mutants or lines from both sides of a ratio, so the ratio of baseline.json could rise while a survivor
      is hidden (#133 reviews).

  check_suite_sources.py linq [--root DIR]
      #100: no source of Packages/Unity-NOPE/Runtime uses System.Linq. LINQ allocates an iterator and a buffer
      and calls a delegate for every element, in code that every player runs (docs/design/01-runtime-performance.md,
      P-6). The gate fails on the name Linq anywhere in the code: a using directive (using static and an alias
      too), a qualified name (System.Linq.Enumerable.ToArray(x), global::System.Linq), `Linq.Enumerable` inside
      namespace System. Without one of those, no LINQ method or query expression compiles in C# 9 (no global
      using). Comments and string literals are not code; code in an interpolation hole is. A source the reader
      cannot read (a \\u escape in a name, say) fails, as in the gates above. There is no list of exceptions.

  check_suite_sources.py meta [--root DIR]
      Gate 14: every file and folder under Assets/Tests that git tracks has a .meta next to it, and every
      .meta belongs to a tracked file or folder. Names Unity ignores (a leading '.', a trailing '~') need none.

Exit code 0 when the gate passes, 1 when it fails, 2 for a wrong command line. Standard library only.
"""
import argparse
import json
import os
import re
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cs_source  # noqa: E402

SUITE_DIRS = ("Assets/Tests/Suite/", "Assets/Tests/TestKit/")
SMOKE_DIR = "Assets/Tests/Suite/UnitySmoke/"
SKIP_SCOPE = ("Assets/Tests/", "dotnet/tests/", "dotnet/tools/")
RUNTIME_DIR = "Packages/Unity-NOPE/Runtime/"
RUNTIME_CORE_PREFIX = "Packages/Unity-NOPE/Runtime/Core/"
EXCLUSIONS = "docs/testing/measurement-exclusions.txt"
EXCLUDING_NAMES = ("ExcludeFromCodeCoverage", "ExcludeFromCoverage", "GeneratedCode", "CompilerGenerated")
# Stryker.NET 4.16.0, Stryker.Core/Mutants/CsharpNodeOrchestrators/CommentParser.cs: the pattern a comment must match
# for Stryker to read it as one of its own (RegexOptions.IgnoreCase), applied, as there, to the comment's text with
# its // or /* */. Python's re reads it the same way (`.` stops at a line break, `$` also before a final one).
STRYKER_COMMENT = re.compile(r"^\s*(\/\/\s*Stryker(.*))|(\/\*\s*Stryker(.*[^\*][^\\])\*\/\s*)$", re.IGNORECASE)
STRYKER_WORDS = re.compile(r"Stryker\s*(?:disable|restore)", re.IGNORECASE)
# Stryker 4.16.0, GeneratedCodeFilterExtension.cs: a file is generated when its name ends in .designer.cs or a comment
# of its header contains <auto-generated or <autogenerated (any comment, and any case, here).
GENERATED_MARK = re.compile(r"<\s*auto-?generated", re.IGNORECASE)
GENERATED_NAME = re.compile(r"\.designer\.cs$", re.IGNORECASE)
LINE_DIRECTIVE = re.compile(r"^#\s*line\b")
IF_DIRECTIVE = re.compile(r"^#\s*if\b")
ELIF_DIRECTIVE = re.compile(r"^#\s*elif\b")
ELSE_DIRECTIVE = re.compile(r"^#\s*else\b")
ENDIF_DIRECTIVE = re.compile(r"^#\s*endif\b")
UNITY_DIRECTIVE = re.compile(r"^#\s*(?:if|elif)\b.*\bUNITY_5_3_OR_NEWER\b")
BUILD_REGIONS = "dotnet/tools/ApiCoverage/BuildRegions.cs"
META_ROOT = "Assets/Tests"

# Kit methods that skip a test with an issue their caller passes (Assert.Ignore("... #" + issue)): the call
# must pass the issue as an integer literal. The kit's self-tests of a helper (Suite/Kit) call it to check
# the skip itself and catch it; they are not skipped.
SKIP_HELPERS = ("RequireOptimizedCode",)
SKIP_HELPER_SELF_TESTS = "Assets/Tests/Suite/Kit/"

TEST_ATTRIBUTES = ("Test", "TestCase", "TestCaseSource", "Theory", "UnityTest")
LIFECYCLE_ATTRIBUTES = ("SetUp", "TearDown", "OneTimeSetUp", "OneTimeTearDown", "UnitySetUp", "UnityTearDown")
SMOKE_ONLY_ATTRIBUTES = ("UnityTest", "UnitySetUp", "UnityTearDown")

# Waits, clocks and schedulers (section 3). BannedApiAnalyzers checks what .NET compiles; this list also
# covers Unity-only APIs (UniTask's PlayerLoop methods, UnityEngine.Awaitable's frame methods) and code
# that only Unity compiles.
QUALIFIER = r"(?:\w+\s*(?:\.|::)\s*)*"  # System.Threading., global::System.Threading.Tasks.
WAIT = "a test never waits; complete a kit source instead"
TIME_PROVIDER = "TimeProvider is a clock and creates thread-pool timers (#181); complete a kit source instead"
TIMER_181 = "a timer is a wait that fires on the thread pool (#181); complete a kit source instead"
YIELD_181 = ("Task.Yield schedules a continuation on the thread pool or a context (#181); complete a kit source on "
             "the test's thread instead")
CANCEL_AFTER = "delayed cancellation fires on a timer on the thread pool (#181); cancel synchronously on the test's thread instead"
WAIT_ASYNC = "Task.WaitAsync uses an internal timer or detaches from a pending task (#181); complete a kit source on the test's thread instead"
REFLECTION_THREAD = ("typeof(Thread) and typeof(Timer) can construct a thread or timer through reflection (#181); "
                     "complete a kit source on the test's thread instead")
SYNC_POST = ("SynchronizationContext.Post on the base class queues to the thread pool (#181); complete a kit source "
             "on the test's thread instead")
CONFIGURE_AWAIT_OPTIONS = ("ConfigureAwaitOptions (such as ForceYielding) can dispatch continuations to the thread "
                           "pool (#181); complete a kit source inline on the test's thread instead")
OPTION_CAST = ("casting to TaskCreationOptions or TaskContinuationOptions can pass RunContinuationsAsynchronously or "
               "LongRunning by value (#181); complete a kit source inline on the test's thread instead")
SYNC_CONTEXT_REQUIRED_OVERRIDES = ("Post", "Send", "CreateCopy")
BANNED = [
    (re.compile(r"\bUniTask\s*\.\s*(Delay|DelayFrame|NextFrame|Yield|WaitForEndOfFrame|WaitForFixedUpdate|"
                r"WaitForSeconds|WaitUntil|WaitWhile|WaitUntilValueChanged|WaitUntilCanceled|Run|RunOnThreadPool|"
                r"SwitchToThreadPool|SwitchToTaskPool|SwitchToMainThread|SwitchToSynchronizationContext|"
                r"ReturnToMainThread|ReturnToSynchronizationContext|ReturnToCurrentSynchronizationContext)\b"),
     "a frame, a delay or a thread switch is a wait; complete a ManualUniTask instead"),
    (re.compile(r"\bAwaitable\s*\.\s*(NextFrameAsync|WaitForSecondsAsync|FixedUpdateAsync|EndOfFrameAsync|"
                r"BackgroundThreadAsync|MainThreadAsync|FromAsyncOperation)\b"),
     "a frame, a delay or a thread switch is a wait; complete a ManualAwaitable instead"),
    (re.compile(r"\bTask\s*\.\s*Delay\b|\bThread\s*\.\s*Sleep\b|\bWaitForSeconds(?:Realtime)?\b"), WAIT),
    (re.compile(r"\bStopwatch\b|\bDateTime\s*\.\s*(?:Now|UtcNow)\b|\bTime\s*\.\s*(?:time|deltaTime|frameCount|"
                r"realtimeSinceStartup|unscaledTime)\b"),
     "a test never reads a clock or a frame counter"),
    (re.compile(r"\bRandom\b"), "use the kit's Rng (a fixed seed)"),
    (re.compile(r"\bAssert\s*\.\s*(?:ThrowsAsync|CatchAsync|DoesNotThrowAsync)\b"),
     "no asynchronous assertions; read the outcome through a probe"),
    (re.compile(r"\bTimeProvider\b|\.\s*CreateTimer\b"), TIME_PROVIDER),
    (re.compile(r"\bPeriodicTimer\b|\bITimer\b"), TIMER_181),
    (re.compile(r"\bTask\s*\.\s*Yield\b|\bYieldAwaitable\b|\bYieldAwaiter\b"), YIELD_181),
    (re.compile(r"\.\s*CancelAfter\b|\bnew\s+" + QUALIFIER + r"CancellationTokenSource\s*\(\s*[^)\s]"), CANCEL_AFTER),
    (re.compile(r"\.\s*WaitAsync\b"), WAIT_ASYNC),
    (re.compile(r"\btypeof\s*\(\s*" + QUALIFIER + r"(?:Thread|Timer)\s*\)"), REFLECTION_THREAD),
    (re.compile(r"\bConfigureAwaitOptions\b"), CONFIGURE_AWAIT_OPTIONS),
]

# The thread hops of the BCL (#179, #181), the same APIs as BannedSymbols.txt. Work that another thread runs races the test,
# and a branch that only some runs take (an `await` that finds its task completed in one run and pending in the next)
# makes the coverage of gate 4 differ between runs. A line of THREAD_HOPS may allow one of these in one statement, never
# a rule of BANNED. BANNED and HOPS read scan_view (no '@' before a name); generic_task_sites finds the forms that the
# type arguments of Task<...> hide from them (Task<(int, int)>.Run, new Task<int>(...)).
THREAD_HOPS = "docs/testing/thread-hops.txt"
POOL = "work on the thread pool races the test and the coverage (#179); complete a kit source on the test's thread instead"
THREAD = ("a thread of the test's own races the test and the coverage (#179); complete a kit source on the test's thread, "
          "or, for a test whose purpose is the thread hop, list the statement in " + THREAD_HOPS)
TASK = ("a task the test creates runs on the thread pool when it is started, and LongRunning gives it a thread of its own "
        "(#179); complete a kit source on the test's thread instead")
HOPS = [
    (re.compile(r"\bTask\s*\.\s*(?:Run|Factory)\b|\bFactory\s*\.\s*StartNew\b|\bTaskFactory\b|"
                r"\bThreadPool\s*\.\s*(?:QueueUserWorkItem|UnsafeQueueUserWorkItem|UnsafeQueueNativeOverlapped|"
                r"RegisterWaitForSingleObject|UnsafeRegisterWaitForSingleObject)\b|"
                r"\bParallel\s*\.\s*(?:For|ForEach|Invoke|ForAsync|ForEachAsync)\b"), POOL),
    (re.compile(r"\bnew\s+" + QUALIFIER + r"Task\s*\(|\bLongRunning\b"), TASK),
    (re.compile(r"\bTaskScheduler\s*\.\s*Default\b"),
     "TaskScheduler.Default is the thread pool (#179); complete a kit source on the test's thread instead"),
    (re.compile(r"\bnew\s+" + QUALIFIER + r"Thread\s*\("), THREAD),
    # Any use of the name, but not a variable or a member named Timer that is assigned (`var Timer = 1;`): no type is
    # followed by '='. Reading such a variable (`_ = Timer;`) fails too: the text half cannot tell it from the type.
    (re.compile(r"\bTimer\b(?!\s*=(?!=))"), "a timer is a wait that fires on the thread pool (#179); complete a kit source instead"),
    (re.compile(r"\.\s*ContinueWith\b"),
     "Task.ContinueWith schedules continuations on a TaskScheduler and can fall back to the thread pool (#181); "
     "observe through a kit probe on the test's thread instead"),
    (re.compile(r"\bParallelEnumerable\b|\bParallelQuery\b|\.\s*AsParallel\b"),
     "PLINQ runs work on the thread pool (#181); run sequentially on the test's thread instead"),
    (re.compile(r"\bBackgroundWorker\b"),
     "BackgroundWorker runs work on the thread pool (#181); complete a kit source on the test's thread instead"),
    (re.compile(r"\.\s*Post\b|\bnew\s+" + QUALIFIER + r"SynchronizationContext\s*\("), SYNC_POST),
    (re.compile(r"\bRunContinuationsAsynchronously\b"),
     "RunContinuationsAsynchronously dispatches continuations to the thread pool (#181); "
     "complete a kit source inline on the test's thread instead"),
    (re.compile(r"\(\s*" + QUALIFIER + r"(?:TaskCreationOptions|TaskContinuationOptions)\s*\)"), OPTION_CAST),
]
# The members of Task that BANNED and HOPS name, after the type arguments of Task<...> (Task<int>.Run is Task.Run).
# (member, a rule of BANNED or a thread hop, why).
GENERIC_TASK_MEMBERS = {"Delay": (True, WAIT), "Yield": (True, YIELD_181), "Run": (False, POOL), "Factory": (False, POOL)}
# A target-typed new( hides the type it creates from the text half: `Thread worker = new(body);`, `Random r = new(1);`,
# `Thread[] all = { new(body) };`, a field, a return, an argument whose parameter another file declares. Every one fails
# in Suite and TestKit outside the smoke set (test-architecture.md section 3 asks for the type), like a rule of BANNED:
# THREAD_HOPS never allows one. The one exception is the constructor constraint of a type parameter, `where T : new()`
# and `where T : class, IComparable<T>, new()`, with nothing between its parentheses (constructor_constraint).
TARGET_TYPED = "a target-typed new( hides the type it creates from the text half of gate 7 (#179); write the type, new X(...)"
# A using static or alias directive that names one of these hides it from the text half: after
# `using static System.Threading.Tasks.Task;` a test calls Run(...) and Delay(...) with no `Task.` before them.
DIRECTIVE_NAMES = ("Task", "Parallel", "ThreadPool", "Thread", "Timer", "TaskScheduler", "TaskFactory", "TimeProvider",
                   "ITimer", "PeriodicTimer", "YieldAwaitable", "YieldAwaiter", "CancellationTokenSource",
                   "ParallelEnumerable", "ParallelQuery", "BackgroundWorker", "SynchronizationContext",
                   "TaskCreationOptions", "TaskContinuationOptions", "ConfigureAwaitOptions", "Stopwatch", "DateTime",
                   "Random", "UniTask", "Awaitable", "Time", "Assert")
# Declaring a type derived from one of these lets Unity-only code reach banned static/instance members through the
# derived type's name (`class Hop : Task`, then `Hop.Run(...)`, #181). SynchronizationContext is omitted here and
# checked by `incomplete_sync_context_sites` instead: QueueContext legitimately derives from it to queue callbacks
# synchronously on the test's thread, provided it overrides Post, Send and CreateCopy (and Post calls are still checked).
BANNED_BASE_TYPES = ("Task", "TaskScheduler", "TaskFactory", "Thread", "ThreadPool", "Timer", "PeriodicTimer",
                     "ITimer", "TimeProvider", "BackgroundWorker", "CancellationTokenSource", "Parallel",
                     "ParallelEnumerable", "ParallelQuery", "Stopwatch", "DateTime", "Random", "UniTask", "Awaitable",
                     "Time", "Assert")
CONDITIONAL_DIRECTIVE = re.compile(r"#[ \t]*(?:if|elif|else|endif)(?![\w\\])")
# A line of THREAD_HOPS: the file, Namespace.Type.Method, pragma or unity-only, the statement in backquotes, #issue, reason.
HOP_LINE = re.compile(r"^(\S+)\s+(\S+)\.(\w+)\s+(pragma|unity-only)\s+`([^`]+)`\s+#(\d+)\s+\S")


def construct(text):
    """A banned construct as the gate prints it: no whitespace, except one space between two words (`new Thread(`,
    `Task.Run`)."""
    return re.sub(r"(?<!\w)\s+|\s+(?!\w)", "", re.sub(r"(?<=\w)\s+(?=\w)", " ", text))


def strip_code(text, keep_strings=False):
    """The text with comments, directive lines and (unless keep_strings) the contents of string and char
    literals replaced by spaces; interpolation holes stay code. Offsets and line breaks are kept. Raises
    cs_source.CsSyntaxError for a source it cannot read."""
    return cs_source.code_view(text, keep_strings)


def unreadable(rel, error):
    return ("{}:{}: the gate cannot read this file ({}); it fails closed rather than skip code it does not "
            "understand. Write the construct more plainly, or teach .github/scripts/cs_source.py to read it"
            .format(rel, error.line, error.reason))


def line_of(text, pos):
    return text.count("\n", 0, pos) + 1


def git_files(root, prefixes):
    out = subprocess.run(["git", "-C", root, "ls-files", "-z", "--"] + list(prefixes),
                         check=True, capture_output=True).stdout.decode("utf-8")
    return sorted(p for p in out.split("\0") if p)


def read(root, rel):
    # Preserve raw line endings (newline=""): universal newlines would silently convert lone "\r" to "\n" before
    # cs_source.py can refuse it, and would hide "\r\n" from the lexer (#161).
    with open(os.path.join(root, rel), encoding="utf-8-sig", newline="") as fh:
        return fh.read()


# --- gate 7 ---------------------------------------------------------------------------------------------

ASYNC_TYPES = ("Task", "ValueTask", "UniTask", "UniTaskVoid", "Awaitable")


def type_name(tokens):
    """The simple name of a type written as tokens: Task for global::System.Threading.Tasks.Task<int>?."""
    name = None
    for tok in tokens:
        if tok.kind == "punct" and tok.text in ("<", "?", "[", "("):
            break
        if tok.kind == "ident":
            name = tok.text
    return name


def nothing_to_check(scope):
    return ("no C# source under {}: the gate checked nothing (a wrong --root, or the folders moved); it fails "
            "rather than pass on an empty scope".format(", ".join(scope)))


def scan_view(text):
    """The code that the patterns of BANNED and HOPS read: code_view (no comments, directives or string contents), with the
    '@' of each verbatim name blanked (Task.@Run is Task.Run to the compiler). Nothing else is blanked: a name inside the type
    arguments of Task<...> stays visible (Task<Random>). Offsets and line breaks are kept. Raises CsSyntaxError."""
    return re.sub(r"@(?=\w)", " ", cs_source.code_view(text))


def token_lists(tokens):
    """The token list of the code and one per interpolation hole, at any depth."""
    return [tokens] + [hole for tok in cs_source.all_tokens(tokens) for hole in tok.holes]


# The tokens a type argument list holds: names, qualifiers, tuples, arrays, nullable and pointer types.
TYPE_ARGUMENT_PUNCT = (".", "::", ",", "?", "[", "]", "(", ")", "*")


def type_arguments_end(tokens, k):
    """Index of the '>' that closes the type argument list opened by the '<' at tokens[k]; None when the tokens there are
    not a type argument list (Task < a ? b > c is a comparison)."""
    depth = 0
    for j in range(k, len(tokens)):
        tok = tokens[j]
        if tok.is_("<"):
            depth += 1
        elif tok.is_(">"):
            depth -= 1
            if depth == 0:
                return j
        elif not (tok.kind == "ident" or tok.kind == "punct" and tok.text in TYPE_ARGUMENT_PUNCT):
            return None
    return None


def generic_task_sites(tokens, code):
    """[(offset, construct, banned, why, member offset)] of the forms whose type arguments hide them from the patterns:
    Task<...>.Delay (a rule of BANNED), Task<...>.Run, Task<...>.Factory and new Task<...>(...) (thread hops), read token by
    token, so comments and line breaks between the parts change nothing. The member offset is that of the name Run or
    Factory, where the pattern Factory.StartNew starts as well."""
    sites = []
    for tl in token_lists(tokens):
        for k, tok in enumerate(tl):
            if not (tok.kind == "ident" and tok.text == "Task" and k + 1 < len(tl) and tl[k + 1].is_("<")):
                continue
            close = type_arguments_end(tl, k + 1)
            if close is None:
                continue
            if (close + 2 < len(tl) and tl[close + 1].is_(".") and tl[close + 2].kind == "ident"
                    and tl[close + 2].text in GENERIC_TASK_MEMBERS):
                banned, why = GENERIC_TASK_MEMBERS[tl[close + 2].text]
                member = tl[close + 2]  # its name starts after its '@', if it has one
                sites.append((tok.start, construct(code[tok.start:member.end]), banned, why, member.end - len(member.text)))
            first = k
            while (first >= 2 and tl[first - 1].kind == "punct" and tl[first - 1].text in (".", "::")
                   and tl[first - 2].kind == "ident"):
                first -= 2  # the qualifier of new System.Threading.Tasks.Task<int>(
            if first >= 1 and tl[first - 1].is_("new") and close + 1 < len(tl) and tl[close + 1].is_("("):
                sites.append((tl[first - 1].start, construct(code[tl[first - 1].start:tl[close + 1].end]), False, TASK, None))
    return sites


CONSTRAINT_PUNCT = (".", "::", ",", "?")
CONSTRAINT_INNER_PUNCT = ("(", ")", "[", "]")


def constructor_constraint(tokens, k):
    """The `new` at tokens[k] is the constructor constraint of a type parameter: `new()` with nothing between its
    parentheses, as the last of the constraints after `where T :` (`where T : new()`, `where T : class, IComparable<T>,
    IList<(int, string[])>, new()`). Anything else, `where` in a query included, is a target-typed new(."""
    if not (k + 2 < len(tokens) and tokens[k + 1].is_("(") and tokens[k + 2].is_(")")):
        return False
    j = k - 1
    if j >= 0 and tokens[j].is_(","):
        j -= 1
        angle_depth = 0
        while j >= 0:
            tok = tokens[j]
            if tok.is_(">"):
                angle_depth += 1
            elif tok.is_("<"):
                if angle_depth == 0:
                    break
                angle_depth -= 1
            elif tok.kind == "ident" or (tok.kind == "punct" and tok.text in CONSTRAINT_PUNCT):
                pass
            elif angle_depth > 0 and tok.kind == "punct" and tok.text in CONSTRAINT_INNER_PUNCT:
                pass
            else:
                break
            j -= 1
        if angle_depth != 0:
            return False
    return j >= 2 and tokens[j].is_(":") and tokens[j - 1].kind == "ident" and tokens[j - 2].is_("where")


def target_typed_new_sites(tokens):
    """[offset] of each target-typed new( but a constructor constraint."""
    return sorted(tok.start for tl in token_lists(tokens) for k, tok in enumerate(tl)
                  if tok.is_("new") and k + 1 < len(tl) and tl[k + 1].is_("(") and not constructor_constraint(tl, k))


def banned_sites(code, tokens):
    """[(offset, construct, why)] of the rules of BANNED, which no line of THREAD_HOPS allows: the patterns over scan_view,
    Task<...>.Delay and every target-typed new(."""
    sites = [(m.start(), construct(m.group(0)), why) for pattern, why in BANNED for m in pattern.finditer(code)]
    sites += [(pos, what, why) for pos, what, banned, why, _ in generic_task_sites(tokens, code) if banned]
    sites += [(pos, "new(", TARGET_TYPED) for pos in target_typed_new_sites(tokens)]
    return sites


def hop_sites(code, tokens):
    """[(offset, construct, why)] of the thread hops: the patterns of HOPS over scan_view, and Task<...>.Run, Task<...>.Factory
    and new Task<...>(. Factory.StartNew after Task<...> is the Task<...>.Factory it starts with, reported once."""
    generic = [site for site in generic_task_sites(tokens, code) if not site[2]]
    members = set(site[4] for site in generic)
    sites = [(m.start(), construct(m.group(0)), why) for pattern, why in HOPS for m in pattern.finditer(code)
             if m.start() not in members]
    return sorted(sites + [(pos, what, why) for pos, what, _, why, _ in generic])


def directive_sites(text, tokens):
    """[(token, directive, names)] of the using static and alias directives that name one of DIRECTIVE_NAMES."""
    sites = []
    for k, tok in enumerate(tokens):
        if not tok.is_("using"):
            continue
        j = k + 1
        if j < len(tokens) and tokens[j].is_("static"):
            start = j + 1
        else:
            if j < len(tokens) and tokens[j].is_("unsafe"):
                j += 1
            if not (j + 1 < len(tokens) and tokens[j].kind == "ident" and tokens[j + 1].is_("=")):
                continue  # a using directive of a namespace, a using statement or declaration
            start = j + 2
        end = start
        while end < len(tokens) and not tokens[end].is_(";"):
            end += 1
        names = [t.text for t in tokens[start:end] if t.kind == "ident" and t.text in DIRECTIVE_NAMES]
        if names:
            sites.append((tok, construct(text[tok.start:tokens[min(end, len(tokens) - 1)].end]), names))
    return sites


def base_type_tokens(decl, tokens):
    """[Token] of the simple names in a type declaration's base list (before any `where` clause)."""
    a, b = decl.header
    depth = 0
    colon = None
    for k in range(a, b):
        tok = tokens[k]
        if tok.kind == "punct" and tok.text in "([<":
            depth += 1
        elif tok.kind == "punct" and tok.text in ")]>":
            depth = max(0, depth - 1)
        elif depth == 0:
            if tok.is_("where"):
                return []
            if tok.is_(":"):
                colon = k
                break
    if colon is None:
        return []
    out = []
    depth = 0
    for k in range(colon + 1, b):
        tok = tokens[k]
        if tok.kind == "punct" and tok.text in "([<":
            depth += 1
        elif tok.kind == "punct" and tok.text in ")]>":
            depth = max(0, depth - 1)
        elif depth == 0:
            if tok.is_("where"):
                break
            if tok.kind == "ident" and not (k + 1 < b and tokens[k + 1].kind == "punct"
                                            and tokens[k + 1].text in (".", "::")):
                out.append(tok)
    return out


def banned_base_sites(declarations, tokens):
    """[(token, derived_name, base_name)] of types whose base list names one of BANNED_BASE_TYPES (#181)."""
    sites = []
    for decl in cs_source.walk(declarations):
        if decl.kind != "type":
            continue
        for tok in base_type_tokens(decl, tokens):
            if tok.text in BANNED_BASE_TYPES:
                sites.append((tok, decl.name, tok.text))
    return sites


def sync_context_subclasses(declarations, tokens):
    """Type declarations deriving from SynchronizationContext directly or through another type in the file (#181)."""
    types = [decl for decl in cs_source.walk(declarations) if decl.kind == "type"]
    bases = {id(decl): {tok.text for tok in base_type_tokens(decl, tokens)} for decl in types}
    derived_names = {"SynchronizationContext"}
    derived = []
    seen = set()
    changed = True
    while changed:
        changed = False
        for decl in types:
            if id(decl) in seen:
                continue
            if bases[id(decl)] & derived_names:
                seen.add(id(decl))
                derived.append(decl)
                if decl.name:
                    derived_names.add(decl.name)
                changed = True
    return derived


def incomplete_sync_context_sites(declarations, tokens):
    """[(token, derived_name, [missing])] for SynchronizationContext subclasses missing override Post/Send/CreateCopy (#181)."""
    sites = []
    for decl in sync_context_subclasses(declarations, tokens):
        overrides = {
            member.name
            for member in decl.children
            if member.kind == "member" and member.is_method and "override" in member.modifiers
        }
        missing = [name for name in SYNC_CONTEXT_REQUIRED_OVERRIDES if name not in overrides]
        if missing and decl.name_token is not None:
            sites.append((decl.name_token, decl.name, missing))
    return sites


def sync_context_post_sites(declarations, tokens):
    """[(offset, construct, why)] for unqualified `Post` or `base.CreateCopy` inside a SynchronizationContext subclass (#181)."""
    decl_names = {id(d.name_token) for d in cs_source.walk(declarations) if d.name_token is not None}
    sites = []
    seen = set()
    for decl in sync_context_subclasses(declarations, tokens):
        if not decl.body:
            continue
        body_tokens = tokens[decl.body[0] + 1:decl.body[1]]
        for tl in token_lists(body_tokens):
            for k, tok in enumerate(tl):
                if tok.kind != "ident" or id(tok) in decl_names or tok.start in seen:
                    continue
                if tok.text == "Post":
                    if k > 0 and tl[k - 1].kind == "punct" and tl[k - 1].text in (".", "?."):
                        continue  # already caught by HOPS `\.\s*Post\b`
                    seen.add(tok.start)
                    sites.append((tok.start, "Post", SYNC_POST))
                elif (tok.text == "CreateCopy" and k >= 2
                      and tl[k - 1].kind == "punct" and tl[k - 1].text == "."
                      and tl[k - 2].is_("base")):
                    seen.add(tl[k - 2].start)
                    sites.append((tl[k - 2].start, "base.CreateCopy", SYNC_POST))
    return sites


def split_access_sites(text, parser):
    """[(offset, what)] for #if/#elif/#else/#endif splitting a member access (., ?., ::), `new` or `typeof(...)` (#181)."""
    cond_dirs = sorted(a for a, b in parser.lexer.trivia if text[a] == "#" and CONDITIONAL_DIRECTIVE.match(text, a, b))
    if not cond_dirs:
        return []
    sites = {}
    for tl in token_lists(parser.tokens):
        for k in range(len(tl) - 1):
            a, b = tl[k], tl[k + 1]
            if (a.kind == "punct" and a.text in (".", "?.", "::")) or (b.kind == "punct" and b.text in (".", "?.", "::")):
                op = a.text if a.kind == "punct" and a.text in (".", "?.", "::") else b.text
                for d in cond_dirs:
                    if a.end <= d < b.start:
                        sites.setdefault(d, "a conditional directive splits `{}`".format(op))
            elif a.is_("new"):
                for d in cond_dirs:
                    if a.end <= d < b.start:
                        sites.setdefault(d, "a conditional directive splits `new` from its type")
            elif a.is_("typeof"):
                for d in cond_dirs:
                    if a.end <= d < b.start:
                        sites.setdefault(d, "a conditional directive splits `typeof`")
                if b.is_("("):
                    end_paren = closing(tl, k + 1)
                    for d in cond_dirs:
                        if b.end <= d < tl[end_paren].start:
                            sites.setdefault(d, "a conditional directive inside `typeof(...)`")
    return sorted(sites.items())


class Hop:
    """A line of THREAD_HOPS."""
    __slots__ = ("number", "rel", "type_name", "member", "kind", "statement", "tokens")

    def __init__(self, number, rel, type_name, member, kind, statement, tokens):
        self.number, self.rel, self.type_name, self.member = number, rel, type_name, member
        self.kind, self.statement, self.tokens = kind, statement, tokens

    def where(self):
        return "{}:{}".format(THREAD_HOPS, self.number)


def read_thread_hops(root):
    """([Hop], problems) of docs/testing/thread-hops.txt; a missing file allows nothing."""
    hops, problems, seen = [], [], set()
    if not os.path.exists(os.path.join(root, THREAD_HOPS)):
        return hops, problems
    for number, line in enumerate(read(root, THREAD_HOPS).splitlines(), 1):
        s = line.strip()
        if not s or s.startswith("//"):
            continue
        m = HOP_LINE.match(s)
        if not m:
            problems.append("{}:{}: expected `<file>  <Namespace.Type.Method>  pragma|unity-only  `<statement>`  "
                            "#<issue> <reason>`: {}".format(THREAD_HOPS, number, s))
            continue
        rel, type_name, member, kind, statement = m.group(1, 2, 3, 4, 5)
        try:
            tokens, _ = cs_source.lex(statement)
        except cs_source.CsSyntaxError as e:
            problems.append("{}:{}: the statement `{}` cannot be read ({})".format(THREAD_HOPS, number, statement, e.reason))
            continue
        every = list(cs_source.all_tokens(tokens))
        if (not tokens or not tokens[-1].is_(";") or sum(t.is_(";") for t in every) != 1
                or any(t.is_("{") or t.is_("}") or t.is_("=>") or t.is_("delegate") for t in every)):
            problems.append("{}:{}: `{}` is not one statement without a body: it ends with its only ';' and holds no "
                            "'{{', '=>' or delegate (the pragma pair turns the analyzer off for every line it holds)"
                            .format(THREAD_HOPS, number, statement))
            continue
        key = (rel, type_name, member, tuple((t.kind, t.text) for t in tokens))
        if key in seen:
            problems.append("{}:{}: the statement `{}` of {}.{} is listed twice".format(
                THREAD_HOPS, number, statement, type_name, member))
            continue
        seen.add(key)
        hops.append(Hop(number, rel, type_name, member, kind, statement, [(t.kind, t.text) for t in tokens]))
    return hops, problems


def declarations_with_types(declarations, types=()):
    """(declaration, the type declarations that hold it, outermost first) for every declaration."""
    for decl in declarations:
        yield decl, types
        if decl.kind == "type":
            yield from declarations_with_types(decl.children, types + (decl,))


def pragma_names_only_rs0030(text, span, verb):
    return pragma_warning(text[span[0]:span[1]]) == (verb, [RS0030])


def locate_hop(hop, text, declarations, parser):
    """((start, end), line of its pragma disable or None) of the statement of a line of THREAD_HOPS in its file;
    raises ValueError with what does not hold."""
    named = [(decl, types) for decl, types in declarations_with_types(declarations) if decl.name == hop.member]
    if len(named) != 1:
        raise ValueError("{} is declared {} times in the file (an overload, another or nested type, a constructor, both "
                         "branches of an #if): a line needs the one declaration of its method".format(hop.member, len(named)))
    decl, types = named[0]
    tokens = parser.tokens
    if decl.kind != "member" or not decl.is_method or not decl.body or not tokens[decl.body[0]].is_("{"):
        raise ValueError("{} is not a method with a block body".format(hop.member))
    full = (decl.namespace + "." if decl.namespace else "") + "+".join(t.name for t in types)
    if full != hop.type_name:
        raise ValueError("{} is a method of {}, not of {}".format(hop.member, full, hop.type_name))
    partial = [t.name for t in types if any(tokens[x].is_("partial") for x in range(*t.header))]
    if partial:
        raise ValueError("{} is in the partial type {}: another part may declare an overload".format(hop.member, partial[0]))
    n = len(hop.tokens)
    found = [k for k in range(decl.body[0] + 1, decl.body[1] - n + 1)
             if [(t.kind, t.text) for t in tokens[k:k + n]] == hop.tokens
             and (tokens[k - 1].is_(";") or tokens[k - 1].is_("{") or tokens[k - 1].is_("}"))]
    if len(found) != 1:
        raise ValueError("the statement `{}` occurs {} times as a whole statement in {} (a line allows one)".format(
            hop.statement, len(found), hop.member))
    k = found[0]
    start, end = tokens[k].start, tokens[k + n - 1].end
    directives = sorted((a, b) for a, b in parser.lexer.trivia if text[a] == "#")
    if any(start <= a < end for a, _ in directives):
        raise ValueError("a directive line inside the statement `{}`".format(hop.statement))
    if hop.kind == "unity-only":
        return (start, end), None
    before = [d for d in directives if d[1] <= start]
    after = [d for d in directives if d[0] >= end]
    if not before or before[-1][0] < tokens[k - 1].end or not pragma_names_only_rs0030(text, before[-1], "disable"):
        raise ValueError("the line before the statement `{}` is not `#pragma warning disable {}` (nothing else between "
                         "them but a comment)".format(hop.statement, RS0030))
    if (not after or (k + n < len(tokens) and tokens[k + n].start < after[0][1])
            or not pragma_names_only_rs0030(text, after[0], "restore")):
        raise ValueError("the line after the statement `{}` is not `#pragma warning restore {}` (nothing else between "
                         "them but a comment)".format(hop.statement, RS0030))
    return (start, end), parser.lexer.line(before[-1][0])


def check_shape(root):
    """Gate 7 on the sources of Suite and TestKit."""
    problems = []
    sources = [rel for rel in git_files(root, SUITE_DIRS) if rel.endswith(".cs")]
    if not sources:
        return [nothing_to_check(SUITE_DIRS)]
    hops, problems = read_thread_hops(root)
    allowed = {}       # a line of THREAD_HOPS whose statement was found -> the thread hops that statement holds
    pragmas = {}       # rel -> lines of the `#pragma warning disable RS0030` of a line of THREAD_HOPS
    for rel in sources:
        text = read(root, rel)
        try:
            declarations, parser = cs_source.parse(text)
            code = scan_view(text)
        except cs_source.CsSyntaxError as e:
            problems.append(unreadable(rel, e))
            continue
        line = parser.lexer.line
        smoke = rel.startswith(SMOKE_DIR)
        for decl in cs_source.walk(declarations):
            names = [a.name for a in decl.attributes if a.target in (None, "method")]
            is_test = any(n in TEST_ATTRIBUTES for n in names)
            is_lifecycle = any(n in LIFECYCLE_ATTRIBUTES for n in names)
            if decl.is_method and (is_test or is_lifecycle):
                written = "".join(t.text for t in decl.return_type)
                if "async" in decl.modifiers or type_name(decl.return_type) in ASYNC_TYPES:
                    kind = "test" if is_test else "fixture lifecycle method"
                    problems.append("{}:{}: {} is an asynchronous {} ({}{}); every test and lifecycle method of the suite "
                                    "is synchronous and completes its inputs itself (test-architecture.md section 3)"
                                    .format(rel, line(decl.name_token.start), decl.name, kind,
                                            "async " if "async" in decl.modifiers else "", written))
            if not smoke:
                for attribute in decl.attributes:
                    if attribute.name in SMOKE_ONLY_ATTRIBUTES:
                        problems.append("{}:{}: [{}] outside Suite/UnitySmoke; the smoke set is the only place for "
                                        "frame-based tests (test-architecture.md section 3)".format(
                                            rel, line(attribute.token.start), attribute.name))
        if smoke:
            continue
        for pos, what, why in banned_sites(code, parser.tokens):
            problems.append("{}:{}: {}: {} (test-architecture.md section 3)".format(rel, line_of(code, pos), what, why))
        spans = []
        for hop in [h for h in hops if h.rel == rel]:
            try:
                span, pragma = locate_hop(hop, text, declarations, parser)
            except ValueError as e:
                problems.append("{}: {}: {}".format(hop.where(), rel, e))
                continue
            allowed[hop] = []
            spans.append((span, hop))
            if pragma is not None:
                pragmas.setdefault(rel, set()).add(pragma)
        for pos, what, why in sorted(hop_sites(code, parser.tokens) + sync_context_post_sites(declarations, parser.tokens)):
            holder = [hop for (a, b), hop in spans if a <= pos < b]
            if holder:
                allowed[holder[0]].append(what)
                continue
            problems.append("{}:{}: {}: {} (test-architecture.md section 3)".format(rel, line_of(code, pos), what, why))
        for tok, directive, names in directive_sites(text, parser.tokens):
            problems.append("{}:{}: `{}`: a using static or alias directive that names {} hides it from the text half of "
                            "gate 7 (#179); write the type's name where it is used (test-architecture.md section 3)"
                            .format(rel, line(tok.start), directive, " and ".join(names)))
        for tok, derived, base in banned_base_sites(declarations, parser.tokens):
            problems.append("{}:{}: `{} : {}`: deriving from a banned type hides its members under another name from the "
                            "text half of gate 7 (#181) (test-architecture.md section 3)".format(
                                rel, line(tok.start), derived, base))
        for tok, derived, missing in incomplete_sync_context_sites(declarations, parser.tokens):
            problems.append("{}:{}: `{}` derives from SynchronizationContext without overriding {} (#181): an inherited "
                            "Post, Send or CreateCopy can queue work to the thread pool or return a base "
                            "SynchronizationContext (test-architecture.md section 3)".format(
                                rel, line(tok.start), derived, ", ".join(missing)))
        for pos, what in split_access_sites(text, parser):
            problems.append("{}:{}: {} (#181): a preprocessor branch inside a member access, `new` or `typeof` can hide a "
                            "banned API from the text half of gate 7; put the whole call inside each branch "
                            "(test-architecture.md section 3)".format(rel, line(pos), what))
    for hop in hops:
        if hop.rel not in sources or hop.rel.startswith(SMOKE_DIR):
            problems.append("{}: {} is not a source that the gate checks (Suite and TestKit outside Suite/UnitySmoke): "
                            "remove the line, the list only shrinks".format(hop.where(), hop.rel))
        elif hop in allowed and not allowed[hop]:
            problems.append("{}: the statement `{}` of {}.{} holds no thread hop of HOPS: remove the line, the list only "
                            "shrinks".format(hop.where(), hop.statement, hop.type_name, hop.member))
    return problems + check_analyzer_switches(root, sources, pragmas)


# The banned-API analyzer (dotnet/build/NOPE.BannedApis.targets) is the half of gate 7 that sees types; the root
# .editorconfig makes RS0030 an error in Suite and TestKit. These are the ways a source or a config file turns it off.
RS0030 = "RS0030"
SUPPRESS_ATTRIBUTES = ("SuppressMessage", "SuppressMessageAttribute", "UnconditionalSuppressMessage",
                       "UnconditionalSuppressMessageAttribute")
# The directives that turn no warning off. Every other directive line is read as a pragma and must have the one shape
# below: also a directive name the gate does not know, such as one with a \u escape (#pr\u0061gma).
OTHER_DIRECTIVE = re.compile(r"#[ \t]*(?:if|elif|else|endif|define|undef|region|endregion|nullable|line|error|warning)"
                             r"(?![\w\\])")
# The one shape of a pragma that the gate reads: `#pragma warning disable` or `restore`, the warnings it names (letters,
# digits and '_', separated by commas) and a // comment. The compiler reads more, and the gate fails each such line rather
# than guess: a /* */ comment after the names (`disable RS0030 /* x */` and `disable CS0168, RS0030/*x*/` turn RS0030 off
# for the rest of the file), a name with '@' or a \u escape, a ';' or another token after them, another pragma (Neon on
# PR #180, finding 1).
PRAGMA_WARNING = re.compile(r"#[ \t]*pragma[ \t]+warning[ \t]+(disable|restore)"
                            r"((?:[ \t]+[A-Za-z0-9_]+(?:[ \t]*,[ \t]*[A-Za-z0-9_]+)*)?)[ \t]*(?://.*)?")
# Regression and dotnet/tests compile into NOPE.Tests with Suite and TestKit: pragmas and assembly-level
# SuppressMessage attributes there reach them (#133, #161).
SUPPRESSION_SCOPE = SUITE_DIRS + ("Assets/Tests/Regression/", "dotnet/tests/")
ALLOWED_GLOBALCONFIG = "dotnet/build/NOPE.Runtime.globalconfig"
ALLOWED_PROBE_OR_DOC_PREFIXES = ("Assets/Tests/AnalyzerProbe/", "docs/")
# Explicit allowlist of paths excluded from Gate 7's repo-wide SuppressMessage scan (#161 / #255 delta 4):
# docs/ holds documentation and audit templates (e.g. docs/design/experiments/NopeAudit/probes/async-state/Sites/CallSites.cs
# with $Sites placeholders) that no project compiles. Every other tracked *.cs file in the repository is scanned so
# Gate 7 fails closed without depending on MSBuild path resolution.
SUPPRESS_SCAN_EXEMPT_PREFIXES = ("docs/",)


def pragma_warning(line):
    """(disable or restore, [the warnings it names, upper case]) of a pragma line of the one shape the gate reads, else
    None. A /* anywhere on the line, also in its // comment, is not that shape."""
    m = PRAGMA_WARNING.fullmatch(line.rstrip())
    if not m or "/*" in line:
        return None
    return m.group(1), [name.strip().upper() for name in m.group(2).split(",") if name.strip()]


def pragma_sites(text):
    """[(line, what, unreadable)] of the pragma lines that turn RS0030 off (a #pragma warning disable that names it or names
    nothing) and of the directive lines that are no other directive and not a pragma of the one shape (unreadable).
    Raises CsSyntaxError."""
    _, lexer = cs_source.lex(text)
    sites = []
    for start, end in lexer.trivia:
        if text[start] != "#" or OTHER_DIRECTIVE.match(text, start, end):
            continue  # a comment, or a directive that turns no warning off
        what = "`{}`".format(text[start:end].strip())
        pragma = pragma_warning(text[start:end])
        if pragma is None:
            sites.append((lexer.line(start), what, True))
        elif pragma[0] == "disable" and (not pragma[1] or RS0030 in pragma[1]):
            sites.append((lexer.line(start), what, False))
    return sites


def suppress_message_sites(text):
    """[(line, what)] of the SuppressMessage attributes (or other uses of the name) that may turn RS0030 off."""
    tokens, lexer = cs_source.lex(text)
    sites = []
    for tok_list in [tokens] + [hole for t in cs_source.all_tokens(tokens) for hole in t.holes]:
        for k, tok in enumerate(tok_list):
            if tok.kind != "ident" or tok.text not in SUPPRESS_ATTRIBUTES:
                continue
            if k + 1 >= len(tok_list) or not tok_list[k + 1].is_("("):
                sites.append((lexer.line(tok.start), "{} without its arguments (an alias, say)".format(tok.text)))
                continue
            arguments = tok_list[k + 2:closing(tok_list, k + 1)]
            if RS0030 in cs_source.string_text(arguments).upper():
                sites.append((lexer.line(tok.start), "{}(... \"{}\" ...)".format(tok.text, RS0030)))
                continue
            parts, depth, part = [], 0, []
            for t in arguments:
                if t.kind == "punct" and t.text in "([{":
                    depth += 1
                elif t.kind == "punct" and t.text in ")]}":
                    depth -= 1
                if depth == 0 and t.is_(","):
                    parts.append(part)
                    part = []
                else:
                    part.append(t)
            parts.append(part)
            named = {p[0].text: p[2:] for p in parts if len(p) >= 2 and p[0].kind == "ident" and p[1].is_(":")}
            positional = [p for p in parts if not (len(p) >= 2 and p[0].kind == "ident" and (p[1].is_(":") or p[1].is_("=")))]
            check_id = named.get("checkId", positional[1] if len(positional) > 1 else None)
            if check_id is None or len(check_id) != 1 or check_id[0].kind != "string" or check_id[0].holes:
                sites.append((lexer.line(tok.start), "{} whose diagnostic is not a string literal".format(tok.text)))
            elif "\\" in check_id[0].value:
                sites.append((lexer.line(tok.start),
                              "{} whose diagnostic string contains an escape sequence".format(tok.text)))
    return sites


def check_analyzer_switches(root, suite_sources, pragmas=None):
    """pragmas: {file: lines of the `#pragma warning disable RS0030` that check_shape found right before the statement
    of a line of THREAD_HOPS, with its restore right after it}."""
    pragmas = pragmas or {}
    suite_set = set(suite_sources)
    problems = []
    suppression_set = set(f for f in git_files(root, SUPPRESSION_SCOPE) if f.endswith(".cs"))
    all_cs = [f for f in git_files(root, ["."])
              if f.endswith(".cs") and not f.startswith(SUPPRESS_SCAN_EXEMPT_PREFIXES)]
    for rel in all_cs:
        text = read(root, rel)
        try:
            p_sites = pragma_sites(text) if rel in suppression_set else []
            s_sites = suppress_message_sites(text)
        except cs_source.CsSyntaxError as e:
            if rel not in suite_set:
                problems.append(unreadable(rel, e))
            continue
        for line, what, unreadable_shape in p_sites:
            if unreadable_shape:
                problems.append("{}:{}: {} is a pragma the gate cannot read, and the compiler may read it as turning off {}, "
                                "the banned-API analyzer of gate 7 (a /* */ comment on the line, a name that is not letters, "
                                "digits and '_', another token, another pragma); write `#pragma warning disable|restore "
                                "<names> // <why>` (test-architecture.md section 3)".format(rel, line, what, RS0030))
                continue
            if rel in suite_set and line in pragmas.get(rel, ()):
                continue
            problems.append("{}:{}: {} turns off {}, the banned-API analyzer of gate 7 (with every other warning, when "
                            "it names none); call what the kit offers instead (test-architecture.md section 3)".format(
                                rel, line, what, RS0030))
        for line, what in s_sites:
            problems.append("{}:{}: {} may turn off {}, the banned-API analyzer of gate 7 (the gate reads the diagnostic "
                            "of a SuppressMessage only as a plain string literal without escapes); call what the kit offers "
                            "instead (test-architecture.md section 3)".format(rel, line, what, RS0030))
    for rel in git_files(root, ["."]):
        name = os.path.basename(rel)
        low_name = name.lower()
        if low_name == ".editorconfig" and rel != ".editorconfig":
            problems.append("{}: a {} besides the root .editorconfig can turn off {} (the banned-API analyzer of gate 7) "
                            "for the sources below it; put analyzer settings in the root .editorconfig, where the "
                            "check Ratchet watches them".format(rel, name, RS0030))
        elif (low_name.endswith(".globalconfig") and rel != ALLOWED_GLOBALCONFIG
              and not rel.startswith("Assets/Tests/AnalyzerProbe/")):
            problems.append("{}: a {} besides the root .editorconfig can turn off {} (the banned-API analyzer of gate 7) "
                            "for the sources below it; put analyzer settings in the root .editorconfig, where the "
                            "check Ratchet watches them".format(rel, name, RS0030))
        elif low_name.endswith((".ruleset", ".rsp")) and not rel.startswith(ALLOWED_PROBE_OR_DOC_PREFIXES):
            problems.append("{}: a {} file can turn off {} (the banned-API analyzer of gate 7) for the build (#161); "
                            "remove it".format(rel, os.path.splitext(name)[1].lower(), RS0030))
    return problems


# --- gate 8 ---------------------------------------------------------------------------------------------

ISSUE = re.compile(r"(?<![A-Za-z0-9_])#(\d+)")  # #72, (#72); not C#9


def closing(tokens, open_index):
    """Index of the token that closes the bracket at open_index (the lexer checked that brackets balance)."""
    depth = 0
    for k in range(open_index, len(tokens)):
        tok = tokens[k]
        if tok.kind == "punct" and tok.text in "([{":
            depth += 1
        elif tok.kind == "punct" and tok.text in ")]}":
            depth -= 1
            if depth == 0:
                return k
    raise cs_source.CsSyntaxError("a bracket is not closed", 0)


def forwarded_issue(tokens):
    """A reason that ends in '#' + an identifier: the issue a kit helper received from its caller."""
    return any(t.kind == "string" and t.value.rstrip().endswith("#") and k + 2 < len(tokens)
               and tokens[k + 1].is_("+") and tokens[k + 2].kind == "ident" for k, t in enumerate(tokens))


def split_arguments(arguments):
    """Splits a call's argument token list at top-level commas."""
    if not arguments:
        return []
    parts, depth, part = [], 0, []
    for t in arguments:
        if t.kind == "punct" and t.text in "([{":
            depth += 1
        elif t.kind == "punct" and t.text in ")]}":
            depth -= 1
        if depth == 0 and t.is_(","):
            parts.append(part)
            part = []
        else:
            part.append(t)
    parts.append(part)
    return parts


def looks_like_message(tokens):
    """Whether an Assume.That argument is a message expression (string literal or () => ...), not a constraint."""
    if not tokens:
        return False
    if tokens[0].kind == "string":
        return True
    return len(tokens) >= 4 and tokens[0].is_("(") and tokens[1].is_(")") and tokens[2].is_("=>")


def assume_that_reason(arguments):
    """The token list of Assume.That's message argument, or [] if no message argument is passed (#161)."""
    parts = split_arguments(arguments)
    named = {p[0].text: p[2:] for p in parts if len(p) >= 2 and p[0].kind == "ident" and p[1].is_(":")}
    for key in ("message", "getExceptionMessage"):
        if key in named:
            return named[key]
    positional = [p for p in parts if not (len(p) >= 2 and p[0].kind == "ident" and p[1].is_(":"))]
    if len(positional) < 2:
        return []
    if looks_like_message(positional[1]):
        return positional[1]
    if len(positional) >= 3:
        return positional[2]
    return []


def unity_platform_comment_issues(text, lexer, attr_line):
    """Issue numbers cited in a comment on attr_line or the line directly above it (#161/#256)."""
    issues = []
    for start, end in lexer.trivia:
        span = text[start:end]
        if not (span.startswith("//") or span.startswith("/*")):
            continue
        start_line = lexer.line(start)
        end_line = lexer.line(end - 1)
        if start_line <= attr_line <= end_line or start_line <= attr_line - 1 <= end_line:
            issues.extend(int(n) for n in ISSUE.findall(span))
    return issues


def skip_sites(rel, text):
    """[(line, construct, issues, problem)] for one file: issues found in the reason (or, for [UnityPlatform], in a
    comment on the attribute's line or the line directly above it), or a problem. Raises cs_source.CsSyntaxError
    for a source the gate cannot read."""
    declarations, parser = cs_source.parse(text)
    line = parser.lexer.line
    sites = []

    def add(tok, construct, arguments, allow_forwarded=False):
        issues = [int(n) for n in ISSUE.findall(cs_source.string_text(arguments))]
        problem = None
        if not issues:
            if allow_forwarded and forwarded_issue(arguments):
                return
            problem = "{} without an issue: the reason must name an open issue as #<number>".format(construct)
        sites.append((line(tok.start), construct, issues, problem))

    members = []
    names = set()
    for decl in cs_source.walk(declarations):
        if decl.name_token is not None:
            names.add(id(decl.name_token))
        if decl.kind == "member" and decl.body:
            members.append((decl.body[0], decl.body[1], decl.name))
        for attribute in decl.attributes:
            names.add(id(attribute.name_token))  # [NUnit.Framework.Ignore(...)] is no .Ignore( call
            named = {name: value for name, value in attribute.args if name}
            if attribute.name in ("Ignore", "Explicit"):
                positional = [value for name, value in attribute.args if name is None]
                add(attribute.token, "[{}]".format(attribute.name),
                    positional[0] if positional else named.get("reason", []))
            elif attribute.name == "Platform":
                add(attribute.token, "[Platform]", named.get("Reason", []))
            elif attribute.name == "UnityPlatform":
                attr_line = line(attribute.token.start)
                issues = unity_platform_comment_issues(text, parser.lexer, attr_line)
                problem = None
                if not issues:
                    problem = ("[UnityPlatform] without an issue: UnityPlatformAttribute has no Reason property; "
                               "cite an open issue as #<number> in a comment on the attribute's line or the line "
                               "directly above it")
                sites.append((attr_line, "[UnityPlatform]", issues, problem))
            for key in ("Ignore", "IgnoreReason"):
                if key in named:
                    add(attribute.token, "{} = in an attribute".format(key), named[key])
            if "Explicit" in named:
                value = named["Explicit"]
                if not (len(value) == 1 and value[0].is_("false")):
                    add(attribute.token, "Explicit = in an attribute", named.get("Reason", []))
            for key in ("ExcludePlatform", "IncludePlatform"):
                if key in named:
                    add(attribute.token, "{} = in an attribute".format(key), named.get("Reason", []))

    def enclosing(index):
        inside = [m for m in members if m[0] <= index <= m[1]]
        return min(inside, key=lambda m: m[1] - m[0])[2] if inside else None

    in_kit = rel.startswith("Assets/Tests/TestKit/")

    def calls(tokens, owner):
        for k, tok in enumerate(tokens):
            if tok.kind == "string":
                for hole in tok.holes:
                    calls(hole, k if owner is None else owner)
            if not tok.is_("(") or k == 0 or tokens[k - 1].kind != "ident":
                continue
            name = tokens[k - 1]
            arguments = tokens[k + 1:closing(tokens, k)]
            at = k if owner is None else owner
            dotted = k >= 2 and tokens[k - 2].is_(".")
            receiver = tokens[k - 3] if dotted and k >= 3 else None
            if dotted and receiver is not None and receiver.is_("Assert") and name.text in ("Ignore", "Inconclusive"):
                add(name, "Assert.{}".format(name.text), arguments,
                    allow_forwarded=in_kit and enclosing(at) in SKIP_HELPERS)
            elif dotted and receiver is not None and receiver.is_("Assume") and name.text == "That":
                add(name, "Assume.That", assume_that_reason(arguments))
            elif dotted and name.text in ("Ignore", "Explicit") and id(name) not in names:
                add(name, ".{}(...)".format(name.text), arguments)
            elif name.text in SKIP_HELPERS and id(name) not in names and not rel.startswith(SKIP_HELPER_SELF_TESTS):
                if len(arguments) == 1 and arguments[0].kind == "number" and arguments[0].text.isdigit():
                    sites.append((line(name.start), name.text, [int(arguments[0].text)], None))
                else:
                    written = text[arguments[0].start:arguments[-1].end] if arguments else ""
                    sites.append((line(name.start), name.text, [],
                                  "{}({}): pass the issue as a number, so that the gate can check it".format(name.text, written)))

    calls(parser.tokens, None)
    return sorted(sites, key=lambda site: site[0])


def issue_state(repo, number):
    """'open', 'closed', 'pull request' or 'missing'."""
    r = subprocess.run(["gh", "api", "repos/{}/issues/{}".format(repo, number)], capture_output=True, text=True)
    if r.returncode != 0:
        if "Not Found" in r.stdout + r.stderr or "404" in r.stdout + r.stderr:
            return "missing"
        raise RuntimeError("gh api repos/{}/issues/{} failed: {}".format(repo, number, (r.stderr or r.stdout).strip()))
    data = json.loads(r.stdout)
    return "pull request" if "pull_request" in data else data.get("state", "missing")


def check_skips(root, repo, offline, state=issue_state):
    problems, uses = [], []
    sources = [rel for rel in git_files(root, SKIP_SCOPE) if rel.endswith(".cs")]
    if not sources:
        return [nothing_to_check(SKIP_SCOPE)], []
    for rel in sources:
        try:
            found = skip_sites(rel, read(root, rel))
        except cs_source.CsSyntaxError as e:
            problems.append(unreadable(rel, e))
            continue
        for line, construct, issues, problem in found:
            if problem:
                problems.append("{}:{}: {}".format(rel, line, problem))
            else:
                uses.append((rel, line, construct, issues))
    if not offline:
        states = {}
        for rel, line, construct, issues in uses:
            for number in issues:
                if number not in states:
                    states[number] = state(repo, number)
                if states[number] != "open":
                    problems.append("{}:{}: {} names #{}, which is {}; a skipped test needs an open issue (remove the "
                                    "skip when the issue is closed)".format(rel, line, construct, number, states[number]))
    report = ["{}:{}: {} #{}".format(rel, line, construct, ", #".join(str(n) for n in issues)) for rel, line, construct, issues in uses]
    return problems, report


# --- gates 2 to 4: exclusions in the runtime ---------------------------------------------------------------

def read_unity_region_allowed_files(root):
    """(set of allowlisted relative paths, problems) from BuildRegions.UnityRegionAllowedFiles (#150/#161)."""
    full = os.path.join(root, BUILD_REGIONS)
    if not os.path.exists(full):
        return set(), []
    try:
        entries = cs_source.unity_region_allowed_files(read(root, BUILD_REGIONS), BUILD_REGIONS, check_guards=True)
    except (OSError, ValueError) as e:
        return set(), [str(e)]
    return entries, []


def is_unity_region_allowed(rel, allowed):
    normalized = rel.replace("\\", "/")
    return any(normalized == RUNTIME_CORE_PREFIX + a for a in allowed)


def exclusion_sites(text, rel="", unity_region_allowed=()):
    """[(line, what)] of the comments, directives and names that hide code from Stryker or coverlet. Raises
    CsSyntaxError."""
    tokens, lexer = cs_source.lex(text)
    sites = []
    if GENERATED_NAME.search(rel):
        sites.append((1, "a file name that ends in .designer.cs (Stryker skips the file as generated code)"))
    unity_spans = []
    if_stack = []  # each frame is None or the start offset of an active UNITY_5_3_OR_NEWER branch
    for start, end in lexer.trivia:
        span = text[start:end]
        if span.startswith("#"):
            comment = span.find("//")  # a directive line may end with a comment
            head = span[:comment] if comment >= 0 else span
            if LINE_DIRECTIVE.match(head):
                sites.append((lexer.line(start), "a `{}` directive".format(span.strip())))
            is_unity = bool(UNITY_DIRECTIVE.match(head))
            if IF_DIRECTIVE.match(head):
                if_stack.append(end if is_unity else None)
            elif ELIF_DIRECTIVE.match(head):
                if if_stack:
                    if if_stack[-1] is not None:
                        unity_spans.append((if_stack[-1], start))
                    if_stack[-1] = end if is_unity else None
            elif ELSE_DIRECTIVE.match(head):
                if if_stack:
                    if if_stack[-1] is not None:
                        unity_spans.append((if_stack[-1], start))
                    if_stack[-1] = None
            elif ENDIF_DIRECTIVE.match(head):
                if if_stack:
                    opened = if_stack.pop()
                    if opened is not None:
                        unity_spans.append((opened, start))
            if is_unity and not is_unity_region_allowed(rel, unity_region_allowed):
                sites.append((lexer.line(start),
                              "a `{}` directive (not allowlisted in BuildRegions.UnityRegionAllowedFiles)".format(
                                  head.strip())))
            if comment < 0:
                continue
            span = span[comment:]
        if STRYKER_COMMENT.search(span) or STRYKER_WORDS.search(span):
            sites.append((lexer.line(start), "a Stryker comment (`{}`)".format(span.strip().splitlines()[0])))
        if GENERATED_MARK.search(span):
            sites.append((lexer.line(start), "an `<auto-generated>` mark (Stryker skips the file as generated code)"))
    for opened in if_stack:
        if opened is not None:
            unity_spans.append((opened, len(text)))
    for tok in cs_source.all_tokens(tokens):
        if tok.kind == "ident" and tok.text == "public" and any(s <= tok.start < e for s, e in unity_spans):
            sites.append((lexer.line(tok.start), "a `public` declaration inside `#if UNITY_5_3_OR_NEWER`"))
        name = tok.text.lstrip("@") if tok.kind == "ident" else ""
        if name.endswith("Attribute"):
            name = name[:-len("Attribute")]
        if name in EXCLUDING_NAMES:
            sites.append((lexer.line(tok.start), name))
    return sorted(sites)


def read_exclusions(root):
    """({path: issue}, problems) of docs/testing/measurement-exclusions.txt; a missing file lists nothing."""
    listed, problems = {}, []
    full = os.path.join(root, EXCLUSIONS)
    if not os.path.exists(full):
        return listed, problems
    for number, line in enumerate(read(root, EXCLUSIONS).splitlines(), 1):
        s = line.strip()
        if not s or s.startswith("//"):
            continue
        m = re.match(r"^(\S+)\s+#(\d+)\s+\S", s)
        if not m:
            problems.append("{}:{}: expected `<path>  #<issue> <reason>`: {}".format(EXCLUSIONS, number, s))
        elif m.group(1) in listed:
            problems.append("{}:{}: {} is listed twice".format(EXCLUSIONS, number, m.group(1)))
        else:
            listed[m.group(1)] = int(m.group(2))
    return listed, problems


def check_exclusions(root, repo, offline, state=issue_state):
    listed, problems = read_exclusions(root)
    unity_allowed, unity_problems = read_unity_region_allowed_files(root)
    problems.extend(unity_problems)
    sources = [rel for rel in git_files(root, [RUNTIME_DIR]) if rel.endswith(".cs")]
    if not sources:
        return [nothing_to_check([RUNTIME_DIR])], []
    report, found = [], set()
    for rel in sources:
        try:
            sites = exclusion_sites(read(root, rel), rel, unity_region_allowed=unity_allowed)
        except cs_source.CsSyntaxError as e:
            problems.append(unreadable(rel, e))
            continue
        if sites:
            found.add(rel)
        for line, what in sites:
            if rel in listed:
                report.append("{}:{}: {} (listed, #{})".format(rel, line, what, listed[rel]))
            else:
                problems.append("{}:{}: {} hides code from the mutation score or the coverage (gates 2 to 4): a hidden "
                                "survivor or uncovered line raises the ratio instead of failing it. Remove it, or list "
                                "the file in {} with an open issue".format(rel, line, what, EXCLUSIONS))
    for rel in sorted(set(listed) - found):
        problems.append("{}: {} hides nothing from the measurement (any more): remove its line, the list only "
                        "shrinks".format(EXCLUSIONS, rel))
    if not offline:
        for rel, number in sorted(listed.items()):
            status = state(repo, number)
            if status != "open":
                problems.append("{}: {} names #{}, which is {}; an exclusion needs an open issue".format(
                    EXCLUSIONS, rel, number, status))
    summary = "{} runtime sources checked, {} listed in {}".format(len(sources), len(listed), EXCLUSIONS)
    if unity_allowed:
        summary += ", {} Unity-only allowlisted in BuildRegions.cs (watched by Ratchet)".format(len(unity_allowed))
    report.append(summary)
    return problems, report


# --- #100: no System.Linq in the runtime ----------------------------------------------------------------

def linq_sites(text):
    """The lines of every use of the name Linq in the code (comments and string literals left out, interpolation holes
    read). Raises CsSyntaxError."""
    tokens, lexer = cs_source.lex(text)
    return [lexer.line(tok.start) for tok in cs_source.all_tokens(tokens) if tok.kind == "ident" and tok.text == "Linq"]


def check_linq(root):
    sources = [rel for rel in git_files(root, [RUNTIME_DIR]) if rel.endswith(".cs")]
    if not sources:
        return [nothing_to_check([RUNTIME_DIR])], []
    problems = []
    for rel in sources:
        try:
            lines = linq_sites(read(root, rel))
        except cs_source.CsSyntaxError as e:
            problems.append(unreadable(rel, e))
            continue
        for line in lines:
            problems.append("{}:{}: System.Linq in the runtime (#100). LINQ allocates an iterator and a buffer and calls a "
                            "delegate for every element, on every player; write the loop instead".format(rel, line))
    return problems, ["{} runtime sources checked".format(len(sources))]


# --- gate 14 --------------------------------------------------------------------------------------------

def unity_ignores(name):
    return name.startswith(".") or name.endswith("~") or name.lower() == "cvs" or name.endswith(".tmp")


def check_meta(root):
    files = git_files(root, [META_ROOT + "/", META_ROOT + ".meta"])
    if not files:
        return ["no file under {}: the gate checked nothing (a wrong --root?); it fails rather than pass on an "
                "empty scope".format(META_ROOT)], []
    tracked = set(files)
    assets, metas = set(), set()
    for path in files:
        parts = path.split("/")
        if any(unity_ignores(p) for p in parts[1:]):
            continue
        if path.endswith(".meta"):
            metas.add(path)
        else:
            assets.add(path)
        for k in range(2, len(parts)):  # every folder from Assets/Tests down
            assets.add("/".join(parts[:k]))
    assets.discard("Assets")
    problems = []
    for asset in sorted(assets):
        if asset + ".meta" not in tracked:
            problems.append("{}: no {}.meta; Unity would create one with a new GUID on every checkout (commit the one "
                            "Unity made)".format(asset, os.path.basename(asset)))
    for meta in sorted(metas):
        if meta[:-len(".meta")] not in assets:
            problems.append("{}: orphan .meta: no file or folder {} (delete it with the asset it belonged to)".format(
                meta, meta[:-len(".meta")]))
    return problems, ["{} assets, {} .meta files under {}".format(len(assets), len(metas), META_ROOT)]


def finish(gate, problems, report):
    for line in report:
        print(line)
    for problem in problems:
        print("::error title={}::{}".format(gate, problem))
    print("{}: {}".format(gate, "FAILED ({} problem(s))".format(len(problems)) if problems else "OK"))
    return 1 if problems else 0


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("gate", choices=("shape", "skips", "exclusions", "linq", "meta"))
    p.add_argument("--root", default=".", help="the repository root (default: the current directory)")
    p.add_argument("--repo", default=os.environ.get("GITHUB_REPOSITORY", "kwan3854/Unity-NOPE"))
    p.add_argument("--offline", action="store_true", help="skips, exclusions: do not ask GitHub whether the issues are open")
    args = p.parse_args(argv)
    root = os.path.abspath(args.root)
    if args.gate == "shape":
        problems = check_shape(root)
        return finish("Gate 7 (suite shape)", problems, ["{} sources checked".format(
            len([f for f in git_files(root, SUITE_DIRS) if f.endswith(".cs")]))])
    if args.gate == "skips":
        try:
            problems, report = check_skips(root, args.repo, args.offline)
        except RuntimeError as e:
            return finish("Gate 8 (skipped tests)", [str(e)], [])
        if args.offline:
            report.append("--offline: the issue states were not checked")
        return finish("Gate 8 (skipped tests)", problems, report or ["no skipped or explicit tests"])
    if args.gate == "exclusions":
        try:
            problems, report = check_exclusions(root, args.repo, args.offline)
        except RuntimeError as e:
            return finish("Gates 2 to 4 (exclusions)", [str(e)], [])
        return finish("Gates 2 to 4 (exclusions)", problems, report)
    if args.gate == "linq":
        problems, report = check_linq(root)
        return finish("No System.Linq in the runtime (#100)", problems, report)
    problems, report = check_meta(root)
    return finish("Gate 14 (.meta files)", problems, report)


if __name__ == "__main__":
    sys.exit(main())
