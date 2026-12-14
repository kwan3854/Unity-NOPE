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
        - nothing that hands work to another thread (#179, #181, #283, #299), outside Suite/UnitySmoke: Task.Run, Task.Factory,
          Factory.StartNew, TaskFactory, ThreadPool.QueueUserWorkItem, UnsafeQueueUserWorkItem,
          UnsafeQueueNativeOverlapped, (Unsafe)RegisterWaitForSingleObject, Parallel.For, ForEach, Invoke,
          ForAsync, ForEachAsync, TaskScheduler.Default, new Task(...), LongRunning, new Thread(...), Timer,
          TimeProvider, ITimer, PeriodicTimer, Task.Yield, YieldAwaitable, Task.ContinueWith,
          CancellationTokenSource.CancelAfter and delayed CancellationTokenSource(...) constructors,
          Task.WaitAsync, timed/blocking/spinning waits (.Wait / .Wait(...), .WaitOne(...) / .WaitOne method groups,
          Task.WaitAll/WaitAny, WaitHandle.WaitAll/WaitAny, .SpinUntil, .SignalAndWait, .TryEnter, and the timed
          ReaderWriterLockSlim/ReaderWriterLock waits .TryEnterReadLock, .TryEnterWriteLock,
          .TryEnterUpgradeableReadLock, .AcquireReaderLock, .AcquireWriterLock, .UpgradeToWriterLock),
          PLINQ (ParallelEnumerable, ParallelQuery, .AsParallel), BackgroundWorker,
          SynchronizationContext.Post / new SynchronizationContext(...), TaskCompletionSource,
          RunContinuationsAsynchronously / TaskCreationOptions / TaskContinuationOptions / ConfigureAwaitOptions,
          Activator.CreateInstance / Activator.CreateInstanceFrom (1-arg Activator.CreateInstance(Type) is allowed
          only in Assets/Tests/Suite/Allocation/AllocationCatalogueTests.cs, #299), the BCL factories that build T
          through Activator.CreateInstance<T>() (#334: `new Lazy<T>(...)` passes only with one type argument and a
          factory as its first argument, `EnsureInitialized(...)` only with a factory as its last, with no conditional
          directive splitting the call; a factory is a lambda, an anonymous method or the name of a non-explicit-interface
          method of the enclosing type active in the call's #if branch that the file uses only as a
          method), GetUninitializedObject / GetSafeUninitializedObject, the name BlockingCollection (#334: the text
          cannot tell `queue.Add(x)` from `list.Add(x)`), Thread.CurrentThread,
          Type.GetType / Assembly.GetType (.GetType(...) and .GetType method groups), typeof(...) mentioning banned
          types (including arrays and generic arguments), references to type names declared in Suite/UnitySmoke, to
          their attribute classes by the short name (`[Hop]` for HopAttribute) and to their extension methods
          (compiler-lowered extension methods such as Deconstruct, GetEnumerator, GetAwaiter, Add and LINQ query
          operators are disallowed in Suite/UnitySmoke, #299), and any use (creating it, `RegTask.Run(...)`,
          `RegContext.Instance`) of the name of a SynchronizationContext or banned-base subclass declared outside
          non-smoke Suite and TestKit, in a folder an assembly that runs the suite can see (Assets/, Packages/,
          dotnet/src, dotnet/tests: SUITE_REFERENCE_PREFIXES, #299, #334). An object creation is read with or without
          an argument list:
          `new X { ... }` creates X as `new X(...)` does (#283).
          Work on another thread races the test, and a branch that only some runs take makes the coverage of gate 4
          differ between runs. The patterns read the code with no '@' before a name (Task.@Run is Task.Run), and the
          tokens of Task<...>.Run, Task<...>.Factory, Task<...>.Delay, Task<...>.Yield, Task<...>.WaitAll/WaitAny and
          new Task<...>(...) are matched one by one, so the type arguments hide nothing and every name inside them is
          still read (Task<Random>);
        - no conditional preprocessor directive (#if/#elif/#else/#endif) splitting a member access (., ?., ::), `new`
          or `typeof(...)`, and no type declaration deriving (directly or across files, including from any tracked
          source of SUITE_REFERENCE_PREFIXES outside non-smoke Suite and TestKit; a source there that the reader cannot
          parse fails closed) from a banned type (such as Task, TaskScheduler, TaskCompletionSource, Thread, Timer,
          WaitHandle, EventWaitHandle, Barrier, CountdownEvent, SemaphoreSlim, ManualResetEventSlim,
          ReaderWriterLockSlim, Lazy, BlockingCollection, Time or Assert), outside Suite/UnitySmoke (#181, #283, #299,
          #334). A
          `SynchronizationContext` subclass must override Post, Send and CreateCopy; parts of a `partial` type in the
          same file (and same conditional-compilation branch, with no #if splitting a type, enclosing-type or override
          header) are merged before the override check, while parts split across files are not merged, and an override
          inside an #if of the type body or split by an #if in its header does not count (#299). A `using` alias is
          resolved wherever a written type name is looked up (base lists, `new`, `typeof`), in the file that declares a
          type and in the file that uses it, as C# reads it: in the namespace body where the name is written, through
          an alias of an alias, and past the type arguments of an outer type (Outer<int>.Inner names Inner); in
          typeof(...) an alias counts every name on its right-hand side, type arguments included (#283);
        - no target-typed new(...) and no `where T : new()` constructor constraint outside Suite/UnitySmoke (#179,
          #299): target-typed new( hides the type it creates (`Thread t = new(body);`, an argument whose parameter
          another file declares), and a `new()` type constraint lets a generic factory construct a banned type via
          `new T()` (emitted as Activator.CreateInstance<T>());
        - no using static or alias directive that names Task, Parallel, ThreadPool, Thread, Timer, TaskScheduler,
          TaskFactory, TaskCompletionSource, TimeProvider, ITimer, PeriodicTimer, YieldAwaitable, YieldAwaiter,
          CancellationTokenSource, ParallelEnumerable, ParallelQuery, BackgroundWorker, SynchronizationContext,
          TaskCreationOptions, TaskContinuationOptions, ConfigureAwaitOptions, Activator, WaitHandle, SpinWait,
          Barrier, Monitor, CountdownEvent, SpinLock, Type, Assembly, Stopwatch, DateTime, Random, UniTask, Awaitable,
          Time, Assert or Lazy: it hides the type's name from the patterns (`using static System.Threading.Tasks.Task;`,
          then Run(...));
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
# Extension methods C# 9 syntax invokes without writing the method name (deconstruction, foreach / await foreach,
# await, collection initializers, LINQ query expressions): banning the name in non-smoke code cannot catch them,
# so declaring one inside exempt Suite/UnitySmoke fails gate 7 directly (#299).
SMOKE_IMPLICIT_EXTENSION_METHODS = (
    "Deconstruct", "GetEnumerator", "GetAsyncEnumerator", "GetAwaiter", "Add",
    "Where", "Select", "SelectMany", "Join", "GroupJoin",
    "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending", "GroupBy", "Cast",
)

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
REFLECTION_TYPEOF = ("typeof(...) mentioning a banned type (including arrays and generic arguments) can construct or "
                     "reach a thread, timer, context or option flag through reflection (#181, #283); complete a kit "
                     "source on the test's thread instead")
SYNC_POST = ("SynchronizationContext.Post on the base class queues to the thread pool (#181); complete a kit source "
             "on the test's thread instead")
CONFIGURE_AWAIT_OPTIONS = ("ConfigureAwaitOptions (such as ForceYielding) can dispatch continuations to the thread "
                           "pool (#181); complete a kit source inline on the test's thread instead")
OPTION_TYPE = ("TaskCreationOptions and TaskContinuationOptions can pass RunContinuationsAsynchronously or LongRunning "
               "by value or indirectly (#181, #283); complete a kit source inline on the test's thread instead")
TASK_COMPLETION_SOURCE = ("TaskCompletionSource can dispatch continuations on the thread pool via TaskCreationOptions "
                          "(#283); use ManualUniTask or ManualAwaitable instead")
ACTIVATOR_ONE_ARG_ALLOWED_FILE = "Assets/Tests/Suite/Allocation/AllocationCatalogueTests.cs"
ACTIVATOR_CREATE = ("Activator.CreateInstance and Activator.CreateInstanceFrom can construct banned types without new "
                    "(#283, #299); only 1-argument Activator.CreateInstance(Type) in " + ACTIVATOR_ONE_ARG_ALLOWED_FILE
                    + " is allowed; construct test types directly instead")
TIMED_WAIT = ("a test never blocks on a timed, spinning or multi-handle wait (#283, #299); complete a kit source on "
              "the test's thread instead")
THREAD_CURRENT = ("Thread.CurrentThread exposes a Thread instance for reflection (#283); use "
                  "Environment.CurrentManagedThreadId if a thread ID is needed")
DYNAMIC_GET_TYPE = ("Type.GetType and Assembly.GetType resolve types by string and can reach banned "
                    "Thread/Timer/SynchronizationContext types (#283, #299)")
UNITY_SMOKE_REF = ("Suite/UnitySmoke is exempt from gate 7 (#283, #299); non-smoke suite and kit code may not "
                   "reference types declared in Suite/UnitySmoke, their attributes by the short name or their "
                   "extension methods")
OUTSIDE_DERIVED_REF = ("types declared outside the checked Suite and TestKit files are outside gate 7 (#283, #299); "
                       "non-smoke suite and kit code may not name a SynchronizationContext or banned-type subclass "
                       "declared there (create it, read its static members, call its static methods)")
# #334: the BCL constructs T with its parameterless constructor (Activator.CreateInstance<T>()) in new Lazy<T>(),
# Lazy<T>(bool), Lazy<T>(LazyThreadSafetyMode), the Lazy<T, TMetadata> constructors without a factory, and
# LazyInitializer.EnsureInitialized(ref T) and (ref T, ref bool, ref object): `new Lazy<SynchronizationContext>().Value`
# is a base context. The overloads that take a Func<T> construct nothing themselves.
LAZY_CREATE = ("Lazy<T> and LazyInitializer.EnsureInitialized without a factory construct T through "
               "Activator.CreateInstance<T>(), a base SynchronizationContext say (#334); pass the factory as a lambda, an "
               "anonymous method or the name of a non-explicit-interface method of the enclosing type active in the call's "
               "#if branch: the first argument of new Lazy<T>(...) (one type argument), the last of "
               "EnsureInitialized(...), with no conditional directive splitting the call")
UNINITIALIZED_OBJECT = ("GetUninitializedObject and GetSafeUninitializedObject create an object without running its "
                        "constructor, a base SynchronizationContext say (#334); construct test types directly instead")
BLOCKING_COLLECTION = ("BlockingCollection<T> blocks in Take, Add, TakeFromAny, AddToAny and GetConsumingEnumerable and "
                       "waits in its timed TryTake and TryAdd (#334); the text half cannot tell `queue.Add(x)` from "
                       "`list.Add(x)`, so it fails every use of the name; use a Queue<T> or a kit source instead")
SYNC_CONTEXT_REQUIRED_OVERRIDES = ("Post", "Send", "CreateCopy")
BANNED_TYPEOF_TYPES = (
    "Thread", "ThreadPool", "Timer", "SynchronizationContext", "Task", "TaskScheduler", "TaskFactory",
    "TaskCompletionSource", "TaskCreationOptions", "TaskContinuationOptions", "ConfigureAwaitOptions",
    "PeriodicTimer", "TimeProvider", "ITimer", "BackgroundWorker", "CancellationTokenSource",
    "Parallel", "ParallelEnumerable", "ParallelQuery", "WaitHandle", "SemaphoreSlim", "ManualResetEventSlim",
    "SpinWait", "Barrier", "Monitor", "CountdownEvent", "SpinLock",
    "Stopwatch", "Random",
)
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
    (re.compile(r"\bConfigureAwaitOptions\b"), CONFIGURE_AWAIT_OPTIONS),
    (re.compile(r"\bTaskCreationOptions\b|\bTaskContinuationOptions\b"), OPTION_TYPE),
    (re.compile(r"\bTaskCompletionSource\b"), TASK_COMPLETION_SOURCE),
    (re.compile(r"\.\s*Wait\b(?:\s*\()?"), TIMED_WAIT),
    (re.compile(r"\.\s*WaitOne\s*\(\s*[^)\s]|\.\s*WaitOne\b(?!\s*\()"), TIMED_WAIT),
    (re.compile(r"\.\s*(?:SpinUntil|SignalAndWait|TryEnter|TryEnterReadLock|TryEnterWriteLock"
                r"|TryEnterUpgradeableReadLock|AcquireReaderLock|AcquireWriterLock|UpgradeToWriterLock)\b"), TIMED_WAIT),
    (re.compile(r"\b(?:Task|WaitHandle)\s*\.\s*(?:WaitAll|WaitAny)\b"), TIMED_WAIT),
    (re.compile(r"\bThread\s*\.\s*CurrentThread\b"), THREAD_CURRENT),
    (re.compile(r"\.\s*GetType\s*\(\s*[^)\s]|\.\s*GetType\b(?!\s*\()"), DYNAMIC_GET_TYPE),
    # Any use of the name, a method group and `using static` included: no receiver is needed (#334).
    (re.compile(r"\bGetUninitializedObject\b|\bGetSafeUninitializedObject\b"), UNINITIALIZED_OBJECT),
    (re.compile(r"\bBlockingCollection\b"), BLOCKING_COLLECTION),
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
    (re.compile(r"\bnew\s+" + QUALIFIER + r"Task\s*[({]|\bLongRunning\b"), TASK),
    (re.compile(r"\bTaskScheduler\s*\.\s*Default\b"),
     "TaskScheduler.Default is the thread pool (#179); complete a kit source on the test's thread instead"),
    (re.compile(r"\bnew\s+" + QUALIFIER + r"Thread\s*[({]"), THREAD),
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
    (re.compile(r"\.\s*Post\b|\bnew\s+" + QUALIFIER + r"SynchronizationContext\s*[({]"), SYNC_POST),
    (re.compile(r"\bRunContinuationsAsynchronously\b"),
     "RunContinuationsAsynchronously dispatches continuations to the thread pool (#181); "
     "complete a kit source inline on the test's thread instead"),
]
# The members of Task that BANNED and HOPS name, after the type arguments of Task<...> (Task<int>.Run is Task.Run).
# (member, a rule of BANNED or a thread hop, why).
GENERIC_TASK_MEMBERS = {"Delay": (True, WAIT), "Yield": (True, YIELD_181), "WaitAll": (True, TIMED_WAIT),
                        "WaitAny": (True, TIMED_WAIT), "Run": (False, POOL), "Factory": (False, POOL)}
# A target-typed new( hides the type it creates from the text half: `Thread worker = new(body);`, `Random r = new(1);`,
# `Thread[] all = { new(body) };`, a field, a return, an argument whose parameter another file declares. Every one fails
# in Suite and TestKit outside the smoke set (test-architecture.md section 3 asks for the type), like a rule of BANNED:
# THREAD_HOPS never allows one. A `where T : new()` constructor constraint also fails (#299): the compiler emits
# `new T()` as Activator.CreateInstance<T>(), which lets a generic factory construct a base SynchronizationContext.
TARGET_TYPED = "a target-typed new( hides the type it creates from the text half of gate 7 (#179); write the type, new X(...)"
NEW_CONSTRAINT = ("a new() type constraint lets a generic factory construct a banned type via new T() "
                  "(Activator.CreateInstance<T>(), #299); construct test types directly instead")
# A using static or alias directive that names one of these hides it from the text half: after
# `using static System.Threading.Tasks.Task;` a test calls Run(...) and Delay(...) with no `Task.` before them.
DIRECTIVE_NAMES = ("Task", "Parallel", "ThreadPool", "Thread", "Timer", "TaskScheduler", "TaskFactory",
                   "TaskCompletionSource", "TimeProvider", "ITimer", "PeriodicTimer", "YieldAwaitable", "YieldAwaiter",
                   "CancellationTokenSource", "ParallelEnumerable", "ParallelQuery", "BackgroundWorker",
                   "SynchronizationContext", "TaskCreationOptions", "TaskContinuationOptions", "ConfigureAwaitOptions",
                   "Activator", "WaitHandle", "SpinWait", "Barrier", "Monitor", "CountdownEvent", "SpinLock",
                   "Type", "Assembly", "Stopwatch", "DateTime", "Random", "UniTask", "Awaitable", "Time", "Assert",
                   "Lazy")
# Declaring a type derived from one of these lets Unity-only code reach banned static/instance members through the
# derived type's name (`class Hop : Task`, then `Hop.Run(...)`, #181). SynchronizationContext is omitted here and
# checked by `incomplete_sync_context_sites` instead: QueueContext legitimately derives from it to queue callbacks
# synchronously on the test's thread, provided it overrides Post, Send and CreateCopy (and Post calls are still checked).
# The unsealed waits of the BCL are here too (#299): inside `class W : ManualResetEventSlim` an unqualified `Wait(10)`
# has no `.` before it, and EventWaitHandle is the unsealed WaitHandle whose subclass calls `WaitOne(10)` the same way
# (ReaderWriterLockSlim: `TryEnterWriteLock(10)`). Lazy<T> and BlockingCollection<T> are unsealed too (#334): a
# subclass's constructor calls base() or base(true), which builds T through Activator.CreateInstance<T>(), and a
# subclass calls `Take()` with no `.` before it.
BANNED_BASE_TYPES = ("Task", "TaskScheduler", "TaskFactory", "TaskCompletionSource", "Thread", "ThreadPool", "Timer",
                     "PeriodicTimer", "ITimer", "TimeProvider", "BackgroundWorker", "CancellationTokenSource",
                     "WaitHandle", "EventWaitHandle", "Barrier", "CountdownEvent", "SemaphoreSlim",
                     "ManualResetEventSlim", "ReaderWriterLockSlim", "Parallel", "ParallelEnumerable", "ParallelQuery",
                     "Stopwatch", "DateTime", "Random", "UniTask", "Awaitable", "Time", "Assert", "Lazy",
                     "BlockingCollection")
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
    """The simple name of a type written as tokens: Task for global::System.Threading.Tasks.Task<int>?, and Inner for
    Outer<int>.Inner (qualified_type reads past the type arguments of each part, #283)."""
    name = None
    i = 0
    while i < len(tokens):
        if tokens[i].kind == "ident":
            last, i = qualified_type(tokens, i)
            name = last.text
        elif tokens[i].kind == "punct" and tokens[i].text in ("<", "?", "[", "("):
            break
        else:
            i += 1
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


def skip_type_arguments(tokens, j):
    """The index after the type argument list that opens at tokens[j], balanced at any depth (`<int>` in
    Outer<int>.Inner, `<List<int>>`); j when none opens there. The one skipper of type arguments: type_name and
    smoke_instantiation_sites read type names through qualified_type, which uses it (#283)."""
    if j < len(tokens) and tokens[j].is_("<"):
        close = type_arguments_end(tokens, j)
        if close is not None:
            return close + 1
    return j


def qualified_type(tokens, j):
    """(Token, index after the type) for the type name that starts at tokens[j], read through its qualifiers and the
    type arguments of every part: the token Inner for global::NS.Outer<int>.Inner<string>, with the index after
    <string>. (None, j) when no name starts at tokens[j]."""
    last = None
    while j < len(tokens) and tokens[j].kind == "ident":
        last = tokens[j]
        j = skip_type_arguments(tokens, j + 1)
        if j < len(tokens) and tokens[j].kind == "punct" and tokens[j].text in (".", "::"):
            j += 1
            continue
        break
    return last, j


def creation_follows(tok):
    """The token after the type of `new <type>` starts an object creation: an argument list `(`, or an object or
    collection initializer `{` with no argument list (`new SynchronizationContext { }` calls the same constructor as
    `new SynchronizationContext()`, #283). An array creation (`new Thread[1]`, `new Thread[] { }`) is neither."""
    return tok.is_("(") or tok.is_("{")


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
            if first >= 1 and tl[first - 1].is_("new") and close + 1 < len(tl) and creation_follows(tl[close + 1]):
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


def new_constraint_sites(tokens):
    """[offset] of each `where T : ..., new()` constructor constraint (#299)."""
    return sorted(tok.start for tl in token_lists(tokens) for k, tok in enumerate(tl)
                  if tok.is_("new") and k + 1 < len(tl) and tl[k + 1].is_("(") and constructor_constraint(tl, k))


def target_typed_new_sites(tokens):
    """[offset] of each target-typed new( (excluding constructor constraints, reported by new_constraint_sites)."""
    return sorted(tok.start for tl in token_lists(tokens) for k, tok in enumerate(tl)
                  if tok.is_("new") and k + 1 < len(tl) and tl[k + 1].is_("(") and not constructor_constraint(tl, k))


def banned_typeof_sites(tokens, code, extra_types=(), aliases=None):
    """[(offset, construct, why)] for typeof(...) mentioning any identifier in BANNED_TYPEOF_TYPES or extra_types
    (including arrays, nullable types, generic type arguments, cross-file SynchronizationContext/banned-base
    subclasses, and a file-local `using` alias of one of them, #181/#283). Every name inside typeof(...) is read, type
    arguments included, so nothing is skipped here; an alias stands for every name on its right-hand side, type
    arguments included (`using L = List<Ctx>;` makes typeof(L) mention Ctx, #283)."""
    banned_names = set(BANNED_TYPEOF_TYPES) | set(extra_types)
    if aliases is None:
        aliases = UsingAliases(tokens)
    sites = []
    for tl in token_lists(tokens):
        for k, tok in enumerate(tl):
            if tok.is_("typeof") and k + 1 < len(tl) and tl[k + 1].is_("("):
                end = closing(tl, k + 1)
                if any(t.kind == "ident" and any(n in banned_names for n in aliases.names(t, every_name=True))
                       for t in tl[k + 2:end]):
                    sites.append((tok.start, construct(code[tok.start:tl[end].end]), REFLECTION_TYPEOF))
    return sites


def activator_sites(tokens, code, rel=""):
    """[(offset, construct, why)] for Activator.CreateInstance and Activator.CreateInstanceFrom (#283, #299).
    Only 1-argument Activator.CreateInstance(Type) in ACTIVATOR_ONE_ARG_ALLOWED_FILE is allowed."""
    allow_one_arg = rel.replace("\\", "/") == ACTIVATOR_ONE_ARG_ALLOWED_FILE
    sites = []
    for tl in token_lists(tokens):
        for k, tok in enumerate(tl):
            if not (tok.kind == "ident" and tok.text == "Activator"
                    and k + 2 < len(tl) and tl[k + 1].is_(".") and tl[k + 2].kind == "ident"):
                continue
            member = tl[k + 2]
            if member.text == "CreateInstanceFrom":
                sites.append((tok.start, construct(code[tok.start:member.end]), ACTIVATOR_CREATE))
            elif member.text == "CreateInstance":
                if k + 3 < len(tl) and tl[k + 3].is_("<"):
                    close = type_arguments_end(tl, k + 3)
                    if close is not None:
                        sites.append((tok.start, construct(code[tok.start:tl[close].end]), ACTIVATOR_CREATE))
                    else:
                        sites.append((tok.start, "Activator.CreateInstance", ACTIVATOR_CREATE))
                elif k + 3 < len(tl) and tl[k + 3].is_("("):
                    end = closing(tl, k + 3)
                    args = tl[k + 4:end]
                    depth = 0
                    has_comma = False
                    for t in args:
                        if t.kind == "punct" and t.text in "([{":
                            depth += 1
                        elif t.kind == "punct" and t.text in ")]}":
                            depth -= 1
                        elif depth == 0 and t.is_(","):
                            has_comma = True
                            break
                    if not args or has_comma or not allow_one_arg:
                        sites.append((tok.start, "Activator.CreateInstance(...)", ACTIVATOR_CREATE))
                else:
                    sites.append((tok.start, "Activator.CreateInstance", ACTIVATOR_CREATE))
    return sites


def top_level_arguments(tl, open_index):
    """[[Token]] of the arguments of the list that opens at tl[open_index], split at its top-level commas; [] for an
    empty list. A comma inside type arguments splits too (`F<int, string>`): the caller then reads a part that is no
    factory, and fails closed."""
    args, part, depth = [], [], 0
    for t in tl[open_index + 1:closing(tl, open_index)]:
        if t.kind == "punct" and t.text in "([{":
            depth += 1
        elif t.kind == "punct" and t.text in ")]}":
            depth -= 1
        if depth == 0 and t.is_(","):
            args.append(part)
            part = []
        else:
            part.append(t)
    if part or args:
        args.append(part)
    return args


def type_argument_count(tl, k):
    """The number of type arguments of the list that opens at tl[k] ('<'), counted at its top level: 2 for
    <List<int>, (int, string)>; 0 when no list opens there."""
    if not (k < len(tl) and tl[k].is_("<")):
        return 0
    close = type_arguments_end(tl, k)
    if close is None:
        return 0
    count, depth = 1, 0
    for t in tl[k + 1:close]:
        if t.is_("<") or (t.kind == "punct" and t.text in "(["):
            depth += 1
        elif t.is_(">") or (t.kind == "punct" and t.text in ")]"):
            depth -= 1
        elif depth == 0 and t.is_(","):
            count += 1
    return count


LAMBDA_MODIFIERS = ("async", "static")


def written_factory(arg):
    """What an argument is, read as the Func<T> of a Lazy<T> or LazyInitializer overload that constructs nothing itself
    (#334): "lambda" for a lambda (`() => ...`, `x => ...`, after `async` or `static`), "delegate" for an anonymous
    method, the token of a lone simple name (a method group, if the caller can show it), else None. Only the
    `valueFactory:` named-argument label is read past."""
    if len(arg) >= 2 and arg[0].kind == "ident" and arg[0].text == "valueFactory" and arg[1].is_(":"):
        arg = arg[2:]
    has_modifier = False
    while len(arg) > 1 and arg[0].keyword_in(LAMBDA_MODIFIERS):
        arg = arg[1:]
        has_modifier = True
    if not arg:
        return None
    if arg[0].is_("delegate"):
        return "delegate"
    if len(arg) >= 2 and arg[0].kind == "ident" and arg[1].is_("=>"):
        return "lambda"  # x => ...: the body runs to the end of the argument
    if arg[0].is_("("):
        depth = 0
        for i, t in enumerate(arg):
            if t.kind == "punct" and t.text in "([{":
                depth += 1
            elif t.kind == "punct" and t.text in ")]}":
                depth -= 1
                if depth == 0:  # the ')' of the first '(': a parameter list when '=>' follows it
                    return "lambda" if i + 1 < len(arg) and arg[i + 1].is_("=>") else None
        return None
    if (not has_modifier and len(arg) == 1 and arg[0].kind == "ident"
            and (arg[0].verbatim or arg[0].text not in cs_source.KEYWORDS)):
        return arg[0]
    return None


def innermost_type(declarations, tokens, offset):
    """The innermost type declaration whose body holds the offset, or None."""
    inner = None
    for decl in cs_source.walk(declarations):
        if (decl.kind == "type" and decl.body and tokens[decl.body[0]].start < offset < tokens[decl.body[1]].start
                and (inner is None or tokens[decl.body[0]].start > tokens[inner.body[0]].start)):
            inner = decl
    return inner


def lazy_sites(tokens, code, declarations=None, branch_regions=None, cond_dirs=()):
    """[(offset, construct, why)] for the BCL factories that construct T with its parameterless constructor (#334):
    `new Lazy<T>(...)` passes only with one type argument and a factory as its first argument, and
    `EnsureInitialized(...)` (any receiver) only with a factory as its last argument of at least two; a method group of
    EnsureInitialized fails. Any conditional directive (#if/#elif/#else/#endif) splitting the call (between `new` or
    `EnsureInitialized` and its closing ')' or '{') fails closed: otherwise a Unity-only branch can drop the factory
    or switch it to `true`. A factory is a lambda, an anonymous method, or the simple name X of a non-explicit-interface
    method that the innermost type around the call declares (declarations, this file's) in a conditional branch that
    covers the call, when every other X of the file is followed by '(' or '<': no local, parameter, field or property X
    of the file can then stand for a bool or a LazyThreadSafetyMode, and a method of the type compiled in the call's
    branch hides any X its base types or `using static` declare. Every other form fails: `new Lazy<T>()`, `new Lazy<T>
    { }`, (true), (mode), a value, Lazy<T, TMetadata> (whose `(TMetadata, bool)` the text cannot tell from
    `(Func<T>, TMetadata)`), and a type of the suite's own named Lazy."""
    def split_by_cond(start, end):
        return any(start <= d < end for d in cond_dirs)

    candidates = []  # (offset, construct, the factory argument or None)
    lists = token_lists(tokens)
    for tl in lists:
        for k, tok in enumerate(tl):
            if tok.is_("new"):
                last, j = qualified_type(tl, k + 1)
                if last is None or last.text != "Lazy" or not (j < len(tl) and creation_follows(tl[j])):
                    continue
                at = next(i for i in range(k + 1, j) if tl[i] is last)
                if tl[j].is_("("):
                    end_end = tl[closing(tl, j)].end
                    args = top_level_arguments(tl, j)
                else:
                    end_end = tl[j].end
                    args = []
                factory = (args[0] if args and type_argument_count(tl, at + 1) == 1
                           and not split_by_cond(tok.start, end_end) else None)
                candidates.append((tok.start, construct(code[tok.start:tl[j].end]), factory))
            elif tok.kind == "ident" and tok.text == "EnsureInitialized":
                j = skip_type_arguments(tl, k + 1)
                if j < len(tl) and tl[j].is_("("):
                    end_end = tl[closing(tl, j)].end
                    args = top_level_arguments(tl, j)
                    factory = args[-1] if len(args) >= 2 and not split_by_cond(tok.start, end_end) else None
                    candidates.append((tok.start, construct(code[tok.start:tl[j].end]), factory))
                else:
                    candidates.append((tok.start, "EnsureInitialized", None))
    shapes = [(pos, what, None if arg is None else written_factory(arg)) for pos, what, arg in candidates]
    lone = {id(shape) for _, _, shape in shapes if isinstance(shape, cs_source.Token)}

    def method_covers_call(member, call_branch):
        if not (member.kind == "member" and member.is_method and member.return_type):
            return False
        # Explicit interface implementations (`void IFoo.Make()`) do not enter the type's member lookup scope (so they
        # do not hide a base, outer or `using static` bool field of the same name), and destructors (`~T()`) are not
        # factory methods.
        if member.return_type[-1].is_(".") or member.return_type[0].is_("~"):
            return False
        if branch_regions is None:
            return True
        member_branch = header_branch(branch_regions, tokens, member.header)
        return (member_branch is not None and len(member_branch) <= len(call_branch)
                and call_branch[:len(member_branch)] == member_branch)

    def method_group(name):
        if declarations is None:
            return False
        inner = innermost_type(declarations, tokens, name.start)
        call_branch = None if branch_regions is None else branch_at(branch_regions, name.start)
        if inner is None or not any(m.name == name.text and method_covers_call(m, call_branch) for m in inner.children):
            return False
        return all(id(t) in lone or (i + 1 < len(tl) and (tl[i + 1].is_("(") or tl[i + 1].is_("<")))
                   for tl in lists for i, t in enumerate(tl) if t.kind == "ident" and t.text == name.text)

    return [(pos, what, LAZY_CREATE) for pos, what, shape in shapes
            if shape is None or (isinstance(shape, cs_source.Token) and not method_group(shape))]


def outside_instantiation_sites(tokens, code, outside_derived_names, smoke_declared_names=(), aliases=None):
    """[(offset, construct, why)] for `new <Derived>(...)` or `new <Derived> { ... }` instantiating a
    SynchronizationContext or banned-base subclass declared outside non-smoke Suite and TestKit, also as a nested
    type of a generic type (`new Outer<int>.Ctx()`) and through a file-local `using` alias (#283, #299)."""
    if not outside_derived_names:
        return []
    if aliases is None:
        aliases = UsingAliases(tokens)
    smoke_set = set(smoke_declared_names)
    sites = []
    for tl in token_lists(tokens):
        for k, tok in enumerate(tl):
            if not tok.is_("new"):
                continue
            last, j = qualified_type(tl, k + 1)
            if last is not None and j < len(tl) and creation_follows(tl[j]):
                matched = [n for n in aliases.names(last) if n in outside_derived_names]
                if matched:
                    why = UNITY_SMOKE_REF if any(n in smoke_set for n in matched) else OUTSIDE_DERIVED_REF
                    sites.append((tok.start, construct(code[tok.start:tl[j].end]), why))
    return sites


def declared_name_sites(tokens, smoke_declared_names, outside_derived_names=()):
    """[(offset, construct, why)] for each name that non-smoke suite and kit code may not write (#299): a name that
    smoke_reachable_names gives for Suite/UnitySmoke, and a SynchronizationContext or banned-base subclass declared
    outside non-smoke Suite and TestKit, whatever the use (`RegTask.Run(...)` reaches Task.Run under another name, and
    `RegContext.Instance` is a context nothing checked). The type of `new X(...)` for such an X is left to
    outside_instantiation_sites, which reports it once. A `using` alias of either names it in its directive."""
    smoke = set(smoke_declared_names)
    outside = set(outside_derived_names)
    if not (smoke or outside):
        return []
    sites = []
    for tl in token_lists(tokens):
        created = set()
        for k, tok in enumerate(tl):
            if tok.is_("new"):
                last, j = qualified_type(tl, k + 1)
                if last is not None and last.text in outside and j < len(tl) and creation_follows(tl[j]):
                    created.add(id(last))
        for tok in tl:
            if tok.kind != "ident" or id(tok) in created:
                continue
            if tok.text in smoke:
                sites.append((tok.start, tok.text, UNITY_SMOKE_REF))
            elif tok.text in outside:
                sites.append((tok.start, tok.text, OUTSIDE_DERIVED_REF))
    return sites


def banned_sites(code, tokens, extra_typeof_types=(), outside_derived_names=(), smoke_declared_names=(), rel="",
                 declarations=None, branch_regions=None, cond_dirs=()):
    """[(offset, construct, why)] of the rules of BANNED, which no line of THREAD_HOPS allows: the patterns over scan_view,
    Task<...>.Delay/Yield/WaitAll/WaitAny, banned typeof(...), Activator creation, Lazy<T> and EnsureInitialized without a
    factory (lazy_sites; declarations, branch_regions and cond_dirs guard method groups and #if-split calls),
    instantiations of SynchronizationContext
    or banned-base subclasses declared outside non-smoke Suite/TestKit (`new X(...)` or `new X { ... }`, also through a
    file-local alias) and every other use of their names, the names that reach Suite/UnitySmoke code (its type names,
    attribute short names and extension methods), `where T : new()` constraints, and every target-typed new(."""
    aliases = UsingAliases(tokens)
    sites = [(m.start(), construct(m.group(0)), why) for pattern, why in BANNED for m in pattern.finditer(code)]
    sites += [(pos, what, why) for pos, what, banned, why, _ in generic_task_sites(tokens, code) if banned]
    sites += banned_typeof_sites(tokens, code, extra_typeof_types, aliases)
    sites += activator_sites(tokens, code, rel=rel)
    sites += lazy_sites(tokens, code, declarations, branch_regions=branch_regions, cond_dirs=cond_dirs)
    sites += outside_instantiation_sites(tokens, code, outside_derived_names, smoke_declared_names, aliases)
    sites += declared_name_sites(tokens, smoke_declared_names, outside_derived_names)
    sites += [(pos, "new()", NEW_CONSTRAINT) for pos in new_constraint_sites(tokens)]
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


class UsingAliases:
    """The `using Alias = ...;` directives of one file, each in the scope that declares it: the compilation unit or a
    namespace body (a file-scoped namespace runs to the end of the file). Every check that looks a written type name up
    in a set of names goes through names(), in the file that declares a type and in the file that uses it, so an alias
    hides nothing (#283). A name is looked up as C# does: the innermost scope around it that declares an alias of that
    name decides (it shadows the aliases of outer scopes; a sibling namespace body never applies), and the right-hand
    side of an alias is read in the scope around the one that declares it. An alias that names another alias is
    followed to a fixpoint, each alias once: `using A = Ctx;`, then `namespace N { using B = A; }`, makes B read as
    Ctx inside N."""

    def __init__(self, tokens):
        # (start offset, end offset, {alias: (type name, [every name of the right-hand side])}); 0 is the compilation unit.
        self.scopes = [(-1, float("inf"), {})]
        for k, tok in enumerate(tokens):
            if tok.is_("namespace"):
                b = k + 1
                while b < len(tokens) and not (tokens[b].is_("{") or tokens[b].is_(";")):
                    b += 1
                if b < len(tokens):
                    end = tokens[closing(tokens, b)].end if tokens[b].is_("{") else float("inf")
                    self.scopes.append((tokens[b].start, end, {}))
        self.parents = [self.scope_at(start) for start, _, _ in self.scopes]
        for k, tok in enumerate(tokens):
            if not tok.is_("using"):
                continue
            j = k + 1
            if j < len(tokens) and tokens[j].is_("unsafe"):
                j += 1
            if not (j + 1 < len(tokens) and tokens[j].kind == "ident" and tokens[j + 1].is_("=")):
                continue  # a using directive of a namespace, a using static directive, a using statement or declaration
            end = j + 2
            while end < len(tokens) and not tokens[end].is_(";"):
                end += 1
            right = tokens[j + 2:end]
            target = type_name(right)
            if target:
                every = [t.text for t in right if t.kind == "ident"]
                self.scopes[self.scope_at(tok.start)][2][tokens[j].text] = (target, every)

    def scope_at(self, offset):
        """The innermost scope around offset; None for the start of the compilation unit, which no scope is around."""
        inner = None
        for i, (start, end, _) in enumerate(self.scopes):
            if start < offset < end and (inner is None or start > self.scopes[inner][0]):
                inner = i
        return inner

    def names(self, tok, every_name=False):
        """The names the name written at tok can stand for, the written name last: [Ctx, A, B] for B above. An alias
        stands for the type it names (List for `using L = List<Ctx>;`): what `class X : L` derives from and `new L()`
        creates. With every_name, it stands for every name on its right-hand side, type arguments included (List and
        Ctx): what typeof(L) mentions."""
        out = []
        self.follow(tok.text, self.scope_at(tok.start), every_name, out, set())
        return out[::-1]

    def follow(self, name, scope, every_name, out, seen):
        if name not in out:
            out.append(name)
        while scope is not None:
            directive = self.scopes[scope][2].get(name)
            if directive is not None:
                if (scope, name) not in seen:
                    seen.add((scope, name))
                    target, every = directive
                    for named in every if every_name else [target]:
                        self.follow(named, self.parents[scope], every_name, out, seen)
                return
            scope = self.parents[scope]


def resolved_base_names(decl, tokens, aliases):
    """[(Token, name)] of the simple names in a type declaration's base list, with each name that a `using` alias in
    scope stands for: `class Leaf : H` with `using H = Hidden;` gives (H, Hidden) and (H, H)."""
    return [(tok, name) for tok in base_type_tokens(decl, tokens) for name in aliases.names(tok)]


def is_extension_method(decl, parser):
    """The member declaration is a method whose parameter list holds `this`: an extension method, which a call reaches
    as `x.Name(...)`, with no type name written (#299)."""
    tokens = parser.tokens
    a, b = decl.header
    k = next((i for i in range(a, b) if tokens[i] is decl.name_token), None)
    if k is None:
        return False
    k = skip_type_arguments(tokens, k + 1)
    if k >= b or not tokens[k].is_("(") or k not in parser.match:
        return False
    return any(tokens[i].is_("this") for i in range(k + 1, parser.match[k]))


def smoke_reachable_names(declarations, parser):
    """The names that non-smoke code writes to reach code declared in a Suite/UnitySmoke file (#299): every type name,
    the name of an attribute class without its `Attribute` suffix as well (`[Hop]` applies HopAttribute), and every
    extension method (`x.BaseContext()` names no type, and its namespace may be any)."""
    names = set()
    for decl in cs_source.walk(declarations):
        if not decl.name:
            continue
        if decl.kind == "type":
            names.add(decl.name)
            if decl.name.endswith("Attribute") and len(decl.name) > len("Attribute"):
                names.add(decl.name[:-len("Attribute")])
        elif decl.is_method and is_extension_method(decl, parser):
            names.add(decl.name)
    return names


# The folders whose declarations an assembly that runs the suite can see (#334): Unity compiles only Assets/ and
# Packages/ (Packages/manifest.json names no local `file:` package), and the .NET projects that compile Suite and TestKit
# (dotnet/build/NOPE.Suite.targets, dotnet/tests/NOPE.TestKit) compile Assets/Tests and reference only projects under
# dotnet/src and dotnet/tests, which compile Packages/ and their own folders. A type declared anywhere else (docs/,
# dotnet/benchmarks, dotnet/migration, dotnet/tools) can be neither a base of a suite type nor a name suite code reaches,
# so collect_derived_types reads no file there. The benchmark hosts compile TestKit/AllocAssert.cs, but run no test of
# the suite. test_check_suite_sources.py checks this against the build files of the repository.
SUITE_REFERENCE_PREFIXES = ("Assets/", "Packages/", "dotnet/src/", "dotnet/tests/")


def collect_derived_types(root, parsed_suite, suite_sources=()):
    """Cross-file transitive closure of types deriving from SynchronizationContext or BANNED_BASE_TYPES across
    every tracked *.cs file under SUITE_REFERENCE_PREFIXES (#283, #299, #334). Also returns:
      - outside_derived: SynchronizationContext or banned-base subclasses declared there outside non-smoke Suite/TestKit;
      - smoke_declared: every name that reaches code declared inside exempt Suite/UnitySmoke (smoke_reachable_names);
      - unreadable_problems: parse_types() errors on files there whose lex() succeeded (fail closed: a declaration the
        reader cannot see could be a base or a name of the suite)."""
    suite_set = set(suite_sources) | set(parsed_suite)
    non_smoke_set = {rel for rel in suite_set if not rel.startswith(SMOKE_DIR)}
    all_types = []
    smoke_declared = set()
    unreadable_problems = []
    for rel in [f for f in git_files(root, SUITE_REFERENCE_PREFIXES) if f.endswith(".cs")]:
        if rel in parsed_suite:
            declarations, parser = parsed_suite[rel]
        elif rel in suite_set:
            continue  # already reported unreadable in check_shape
        else:
            text = read(root, rel)
            try:
                declarations, parser = cs_source.parse_types(text)
            except cs_source.CsSyntaxError as e:
                try:
                    cs_source.lex(text)
                except cs_source.CsSyntaxError:
                    pass  # check_analyzer_switches reports the lex error once
                else:
                    unreadable_problems.append(unreadable(rel, e))
                continue
        aliases = UsingAliases(parser.tokens)
        is_outside = rel not in non_smoke_set
        if rel.startswith(SMOKE_DIR):
            smoke_declared |= smoke_reachable_names(declarations, parser)
        for decl in cs_source.walk(declarations):
            if decl.kind == "type" and decl.name:
                bases = {name for _, name in resolved_base_names(decl, parser.tokens, aliases)}
                if bases:
                    all_types.append((decl.name, is_outside, bases))
    sync_context_names = {"SynchronizationContext"}
    banned_base_map = {name: name for name in BANNED_BASE_TYPES}
    outside_derived = set()
    changed = True
    while changed:
        changed = False
        for name, is_outside, bases in all_types:
            if bases & sync_context_names:
                if name not in sync_context_names:
                    sync_context_names.add(name)
                    changed = True
                if is_outside and name not in outside_derived:
                    outside_derived.add(name)
            for b in sorted(bases):
                if b in banned_base_map:
                    if name not in banned_base_map:
                        banned_base_map[name] = banned_base_map[b]
                        changed = True
                    if is_outside and name not in outside_derived:
                        outside_derived.add(name)
                    break
    return sync_context_names, banned_base_map, outside_derived, smoke_declared, unreadable_problems


def banned_base_sites(declarations, tokens, banned_base_map=None):
    """[(token, derived_name, base_name, root_banned)] of types whose base list names a banned base type (directly,
    via another file such as Suite/UnitySmoke, or through a file-local `using` alias, #181/#283). base_name is the
    name the alias stands for, or the name as written."""
    if banned_base_map is None:
        banned_base_map = {name: name for name in BANNED_BASE_TYPES}
    aliases = UsingAliases(tokens)
    sites = []
    for decl in cs_source.walk(declarations):
        if decl.kind != "type":
            continue
        seen = set()
        for tok, name in resolved_base_names(decl, tokens, aliases):
            if name in banned_base_map and id(tok) not in seen:
                seen.add(id(tok))
                sites.append((tok, decl.name, name, banned_base_map[name]))
    return sites


def conditional_branch_map(text, lexer):
    """[(start, end, branch_path)] of conditional-compilation regions in text: two offsets with the same
    branch_path share the exact #if/#elif/#else nesting and are always compiled together (#299)."""
    regions = []
    stack = []  # [if_id, branch_index]
    next_id = 0
    pos = 0
    for start, end in sorted(lexer.trivia):
        if text[start] != "#":
            continue
        span = text[start:end]
        comment = span.find("//")
        head = span[:comment] if comment >= 0 else span
        if IF_DIRECTIVE.match(head):
            regions.append((pos, start, tuple(tuple(f) for f in stack)))
            next_id += 1
            stack.append([next_id, 0])
            pos = end
        elif ELIF_DIRECTIVE.match(head) or ELSE_DIRECTIVE.match(head):
            regions.append((pos, start, tuple(tuple(f) for f in stack)))
            if stack:
                stack[-1][1] += 1
            pos = end
        elif ENDIF_DIRECTIVE.match(head):
            regions.append((pos, start, tuple(tuple(f) for f in stack)))
            if stack:
                stack.pop()
            pos = end
    regions.append((pos, len(text), tuple(tuple(f) for f in stack)))
    return regions


def branch_at(regions, offset):
    for a, b, path in regions:
        if a <= offset <= b:
            return path
    return ()


def header_branch(regions, tokens, header):
    """The single conditional-compilation branch shared by every token of `header` (start, end); None when a
    preprocessor #if/#elif/#else/#endif splits the header across branches (#299)."""
    a, b = header
    if a >= b:
        return None
    first = branch_at(regions, tokens[a].start)
    if any(branch_at(regions, tokens[i].start) != first for i in range(a + 1, b)):
        return None
    return first


def type_decl_info(decl, tokens):
    """(is_partial, kind, arity) of a type declaration header."""
    k, end = decl.header
    is_partial = False
    while k < end and not tokens[k].keyword_in(cs_source.TYPE_KEYWORDS):
        if tokens[k].is_("partial"):
            is_partial = True
        k += 1
    kind = tokens[k].text if k < end else ""
    k += 1
    if kind == "record":
        if k < end and tokens[k].keyword_in(("class", "struct")):
            kind = "record " + tokens[k].text
            k += 1
        else:
            kind = "record class"
    arity = 0
    if k + 1 < end and tokens[k + 1].is_("<"):
        arity = 1
        depth = 0
        inner = 0
        for j in range(k + 1, end):
            t = tokens[j]
            if t.kind == "punct" and t.text in "([":
                inner += 1
            elif t.kind == "punct" and t.text in ")]":
                inner = max(0, inner - 1)
            elif inner == 0 and t.is_("<"):
                depth += 1
            elif inner == 0 and t.is_(">"):
                depth -= 1
                if depth == 0:
                    break
            elif depth == 1 and inner == 0 and t.is_(","):
                arity += 1
    return is_partial, kind, arity


def sync_context_groups(declarations, tokens, known_sync_context_names=None, branch_regions=None):
    """[[Declaration]] of type declarations (grouped by partial type within one file) deriving from
    SynchronizationContext directly or through another type in the file or another tracked file (#181, #283, #299).
    When branch_regions is provided, partial parts are merged only when they share the same #if/#elif/#else branch
    context (failing closed when overrides live in a different conditional branch)."""
    groups = []
    by_key = {}
    for decl, enclosing in declarations_with_types(declarations):
        if decl.kind != "type":
            continue
        is_partial, kind, arity = type_decl_info(decl, tokens)
        if is_partial:
            enclosing_key = tuple((t.name, type_decl_info(t, tokens)[2]) for t in enclosing)
            key = ("partial", decl.namespace, enclosing_key, kind, decl.name, arity)
            if branch_regions is not None:
                decl_branch = header_branch(branch_regions, tokens, decl.header)
                enclosing_branches = tuple(header_branch(branch_regions, tokens, t.header) for t in enclosing)
                if decl_branch is None or any(b is None for b in enclosing_branches):
                    key = ("split", id(decl))
                else:
                    key = key + (decl_branch, enclosing_branches)
        else:
            key = ("single", id(decl))
        if key not in by_key:
            by_key[key] = []
            groups.append(by_key[key])
        by_key[key].append(decl)
    aliases = UsingAliases(tokens)
    group_bases = [
        {name for decl in group for _, name in resolved_base_names(decl, tokens, aliases)}
        for group in groups
    ]
    derived_names = set(known_sync_context_names) if known_sync_context_names else {"SynchronizationContext"}
    derived = []
    seen = set()
    changed = True
    while changed:
        changed = False
        for idx, group in enumerate(groups):
            if idx in seen:
                continue
            if group_bases[idx] & derived_names:
                seen.add(idx)
                derived.append(group)
                if group[0].name:
                    derived_names.add(group[0].name)
                changed = True
    return derived


def sync_context_subclasses(declarations, tokens, known_sync_context_names=None):
    """Type declarations (including every partial part in the same file, across #if branches) deriving from
    SynchronizationContext directly or through another type in the file or another tracked file (#181, #283, #299)."""
    return [decl for group in sync_context_groups(declarations, tokens, known_sync_context_names) for decl in group]


def incomplete_sync_context_sites(declarations, tokens, known_sync_context_names=None, branch_regions=None):
    """[(token, derived_name, [missing])] for SynchronizationContext subclasses missing override Post/Send/CreateCopy
    (#181, #283, #299). Parts of a partial type in one file (and same conditional branch) are merged; cross-file
    partial types are not merged. With branch_regions, an override counts only when every token of its part's header
    and every token of its own header share one conditional branch: an override inside an #if of the type body or with
    an #if splitting `override` / the type name may never be compiled as an override, so the gate fails closed (#299)."""
    sites = []
    for group in sync_context_groups(declarations, tokens, known_sync_context_names, branch_regions=branch_regions):
        overrides = set()
        for decl in group:
            decl_branch = None if branch_regions is None else header_branch(branch_regions, tokens, decl.header)
            if branch_regions is not None and decl_branch is None:
                continue
            for member in decl.children:
                if (member.kind == "member" and member.is_method and "override" in member.modifiers
                        and (branch_regions is None
                             or header_branch(branch_regions, tokens, member.header) == decl_branch)):
                    overrides.add(member.name)
        missing = [name for name in SYNC_CONTEXT_REQUIRED_OVERRIDES if name not in overrides]
        if missing:
            token = next((d.name_token for d in group if d.name_token is not None), None)
            if token is not None:
                sites.append((token, group[0].name, missing))
    return sites


def sync_context_post_sites(declarations, tokens, known_sync_context_names=None):
    """[(offset, construct, why)] for unqualified `Post` or `base.CreateCopy` inside a SynchronizationContext subclass (#181, #283)."""
    decl_names = {id(d.name_token) for d in cs_source.walk(declarations) if d.name_token is not None}
    sites = []
    seen = set()
    for decl in sync_context_subclasses(declarations, tokens, known_sync_context_names):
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


def conditional_directive_offsets(text, lexer):
    """Sorted start offsets of #if/#elif/#else/#endif directive lines in text."""
    return sorted(a for a, b in lexer.trivia if text[a] == "#" and CONDITIONAL_DIRECTIVE.match(text, a, b))


def split_access_sites(text, parser):
    """[(offset, what)] for #if/#elif/#else/#endif splitting a member access (., ?., ::), `new` or `typeof(...)` (#181)."""
    cond_dirs = conditional_directive_offsets(text, parser.lexer)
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
    parsed = {}        # rel -> (text, declarations, parser, code)
    for rel in sources:
        text = read(root, rel)
        try:
            declarations, parser = cs_source.parse(text)
            code = scan_view(text)
        except cs_source.CsSyntaxError as e:
            problems.append(unreadable(rel, e))
            continue
        parsed[rel] = (text, declarations, parser, code)
    sync_context_names, banned_base_map, outside_derived, smoke_declared, unreadable_outside = collect_derived_types(
        root, {rel: (decls, parser) for rel, (_, decls, parser, _) in parsed.items()}, suite_sources=sources)
    problems.extend(unreadable_outside)
    extra_typeof_types = (
        sync_context_names
        | {name for name, root_banned in banned_base_map.items() if root_banned in BANNED_TYPEOF_TYPES}
    ) - set(BANNED_TYPEOF_TYPES)
    for rel in sources:
        if rel not in parsed:
            continue
        text, declarations, parser, code = parsed[rel]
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
            elif (decl.is_method and decl.name in SMOKE_IMPLICIT_EXTENSION_METHODS
                  and is_extension_method(decl, parser)):
                problems.append("{}:{}: extension method `{}` in Suite/UnitySmoke: C# syntax invokes `{}` without "
                                "writing its name, so non-smoke suite code could reach exempt smoke code past gate 7 "
                                "(#299); use a regular method instead (test-architecture.md section 3)".format(
                                    rel, line(decl.name_token.start), decl.name, decl.name))
        if smoke:
            continue
        branch_regions = conditional_branch_map(text, parser.lexer)
        cond_dirs = conditional_directive_offsets(text, parser.lexer)
        for pos, what, why in banned_sites(
                code, parser.tokens, extra_typeof_types, outside_derived, smoke_declared, rel=rel,
                declarations=declarations, branch_regions=branch_regions, cond_dirs=cond_dirs):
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
        for pos, what, why in sorted(hop_sites(code, parser.tokens) +
                                     sync_context_post_sites(declarations, parser.tokens, sync_context_names)):
            holder = [hop for (a, b), hop in spans if a <= pos < b]
            if holder:
                allowed[holder[0]].append(what)
                continue
            problems.append("{}:{}: {}: {} (test-architecture.md section 3)".format(rel, line_of(code, pos), what, why))
        for tok, directive, names in directive_sites(text, parser.tokens):
            problems.append("{}:{}: `{}`: a using static or alias directive that names {} hides it from the text half of "
                            "gate 7 (#179); write the type's name where it is used (test-architecture.md section 3)"
                            .format(rel, line(tok.start), directive, " and ".join(names)))
        for tok, derived, base, root_banned in banned_base_sites(declarations, parser.tokens, banned_base_map):
            notes = []
            if tok.text != base:
                notes.append("the alias `{}` stands for `{}`".format(tok.text, base))
            if base != root_banned:
                notes.append("via `{}`".format(root_banned))
            via = " ({})".format(", ".join(notes)) if notes else ""
            problems.append("{}:{}: `{} : {}`{}: deriving from a banned type hides its members under another name from "
                            "the text half of gate 7 (#181, #283) (test-architecture.md section 3)".format(
                                rel, line(tok.start), derived, tok.text, via))
        for decl in cs_source.walk(declarations):
            if decl.kind == "type" and header_branch(branch_regions, parser.tokens, decl.header) is None:
                tok = decl.name_token or parser.tokens[decl.header[0]]
                problems.append("{}:{}: a conditional directive splits the header of `{}` (#299): put the whole "
                                "type declaration inside each #if branch (test-architecture.md section 3)".format(
                                    rel, line(tok.start), decl.name or "type"))
        for tok, derived, missing in incomplete_sync_context_sites(
                declarations, parser.tokens, sync_context_names, branch_regions=branch_regions):
            problems.append("{}:{}: `{}` derives from SynchronizationContext without overriding {} (#181, #283): an "
                            "inherited Post, Send or CreateCopy can queue work to the thread pool or return a base "
                            "SynchronizationContext; an override counts in its part's own #if branch, not inside an "
                            "#if of the type body, and partial parts merge within one file only (#299) "
                            "(test-architecture.md section 3)".format(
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
# Gate 7's SuppressMessage scan reads every tracked *.cs file of the repository, so it fails closed without depending on
# MSBuild path resolution (#161 / #255 delta 4). docs/ holds documentation and audit templates that no project compiles,
# some of them not C# (docs/design/experiments/NopeAudit/probes/async-state/Sites/CallSites.cs has $Sites placeholders).
# A docs/ file the lexer reads is scanned like any other; one it cannot read is not a problem as such, but is read as
# plain text and fails on any RS0030 or SuppressMessage in it (#279): a build file that compiled a docs/ file into the
# suite would bring its attributes along.
# The text is read with its C# escapes decoded (review of PR #304): `Suppress\u004dessage` in an identifier and
# `"\x52S0030"` in a string are what the compiler reads. The pragma scan stays in SUPPRESSION_SCOPE: a pragma acts
# only on its own file, and every route that would compile a docs/ file into an analyzed project is Ratchet's to flag.
# An accepted limit (#311): the text cannot show a constant expression ("RS" + "0030") or an alias of
# SuppressMessageAttribute declared in another file; both need the file compiled, which that same route would do.
SUPPRESS_SCAN_TEXT_ONLY_PREFIXES = ("docs/",)
TEXT_ONLY_SWITCH = re.compile(r"RS0030|SuppressMessage", re.IGNORECASE)
CS_ESCAPE = re.compile(r"\\(?:u([0-9A-Fa-f]{4})|U([0-9A-Fa-f]{8})|x([0-9A-Fa-f]{1,4}))")


def decode_cs_escapes(line):
    """line with its \\uXXXX, \\UXXXXXXXX and \\x escapes decoded (an escape past U+10FFFF stays as written)."""
    def one(m):
        code = int(m.group(1) or m.group(2) or m.group(3), 16)
        return chr(code) if code <= 0x10FFFF else m.group(0)
    return CS_ESCAPE.sub(one, line)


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
    all_cs = [f for f in git_files(root, ["."]) if f.endswith(".cs")]
    for rel in all_cs:
        text = read(root, rel)
        try:
            p_sites = pragma_sites(text) if rel in suppression_set else []
            s_sites = suppress_message_sites(text)
        except cs_source.CsSyntaxError as e:
            if rel.startswith(SUPPRESS_SCAN_TEXT_ONLY_PREFIXES):
                for number, line in enumerate(text.splitlines(), 1):
                    m = TEXT_ONLY_SWITCH.search(decode_cs_escapes(line))
                    if m:
                        problems.append("{}:{}: `{}` in a file the gate cannot read as C# ({}); a build file that compiled "
                                        "it could turn off {}, the banned-API analyzer of gate 7. Keep {} and "
                                        "SuppressMessage out of docs/ templates (test-architecture.md section 3)".format(
                                            rel, number, m.group(0), e, RS0030, RS0030))
                continue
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
