#!/usr/bin/env python3
"""The ratchet of the suite gates (#73; docs/testing/README.md, "Lowering a gate"): a change that loosens a gate
fails, unless a maintainer approves it for the current head commit with both the label ratchet-loosening and a
non-dismissed pull request review whose commit_id equals that head commit and whose first line is
`Approve ratchet-loosening for <40-hex head sha>` (#161).

  check_ratchet.py --base-ref REF [--root DIR] [--allow-loosening WHY]
                   [--allow-if-merged-pr-labelled SHA --repo OWNER/REPO] [--summary FILE]
      Compares the gate files of the working tree with REF (a push: github.event.before; by hand: origin/develop).

  check_ratchet.py --list-prs HEAD_SHA --pulls FILE [--github-output FILE]
      The open pull requests into develop whose head is HEAD_SHA, with their labels as they are now: FILE holds the
      pull requests as the REST API lists them (`gh api --paginate .../pulls?state=open`; several JSON values are
      read one after the other, a later copy of a PR replacing an earlier one). Writes prs=<JSON> and count=<n>.
      An empty FILE, text that is not JSON, or an entry that is not a pull request (missing number, state, labels,
      head.sha or base.ref) fails closed (exit 2, #237, #161).

  check_ratchet.py --judge-head HEAD_SHA --prs JSON [--root DIR] [--repo OWNER/REPO] [--summary FILE]
      A pull_request or pull_request_review run. Merges HEAD_SHA afresh into the current tip of develop (git fetch
      origin develop; the working tree of --root is changed) and compares the merge with that tip. A loosening is
      allowed only when every PR of JSON (the prs that --list-prs wrote) carries the label ratchet-loosening now AND
      has a non-dismissed review (APPROVED or COMMENTED) by a user with write, maintain, or admin permission on the
      repository whose `commit_id` equals HEAD_SHA and whose first line (split on LF only, stripping one trailing CR
      and spaces, not indented 4+ spaces) is `Approve ratchet-loosening for <40-hex HEAD_SHA>` (#161). So any push
      changes HEAD_SHA and fails again while the merge still loosens a gate, until a
      maintainer reviews the new head and submits a review with that first line for the new head. No extra API
      calls are made when nothing is loosened or when the label is absent. The event, its PR, its labels and its merge
      commit do not matter: a re-run judges with today's labels, reviews and develop, and an event on a closed PR
      judges the open ones that share its head (.github/workflows/ratchet.yml).

A loosening is:
  - docs/testing/baseline.json (gates 2 to 4): an entry removed, a metric whose lowest allowed ratio is lower
    (a lower count, a range that reaches lower, a larger denominator), a denominator that fell to 0, the file
    deleted. An entry whose code moved to another file is not removed when the move is declared and checked (#206,
    baseline_moves): an entry that is new at the head names the old file in "movedFrom", the old file is gone at the
    head and was a file of the base, the new entry's file is there at the head, both files are runtime files or both
    are analyzer files (NOPE.Analyzers/), the base has the old file's entry in the same region, the head no longer
    has it, no other entry claims it, and every number of the new entry is at least the old one's (unreferenced at
    most), each end of a range too, with no lower ratio. Anything else about a "movedFrom" is a loosening of its own,
    and the old entry still counts as removed. Every number of both files' entries must be a whole number of at
    least 0 or a [lowest, highest] range of two (check_baseline.read_entries), or the check cannot read them;
  - docs/testing/not-yet-referenced.*.txt (gate 5), dotnet/tests/flavor-parity-exceptions.txt (gate 6),
    docs/testing/measurement-exclusions.txt (gates 2 to 4), docs/testing/thread-hops.txt (gate 7, the statements that
    may hop threads): a line added, or the file new with lines;
  - dotnet/tests/unity-smoke-tests.json (gate 11): a name or a flavor removed, the file deleted;
  - dotnet/tests/test-floors.json (gate 1): a floor lowered or removed (project, framework, Unity job,
    platform), maxAboveFloor raised or removed, the file deleted;
  - dotnet/build/BannedSymbols.txt (gate 7): a banned symbol removed;
  - dotnet/benchmarks/Regression/baseline.json (the regression benchmark gates, #97): `release` moved to a lower
    version, or its `commit` changed while `release` stays; a scenario removed from `catalogue`, its zero-allocation
    mark cleared (per framework, #182: a framework that leaves the mark's list clears it there), its kind or its ops
    changed, the order of the scenarios changed (a new one may come anywhere); a `since` raised, added to a scenario
    the base had, or removed while `release` is older than it (#182); an allocation ceiling raised, or removed while
    `release` stays; an allocation increase added, raised, widened to both frameworks or re-pointed (its `against`
    changed); a declared worst case or cross-runtime trade added or re-pointed, its bound or effective player bound
    raised, a target removed, a player's ratio raised or the player removed; when `release` changes, every increase
    and declaration it keeps (they were approved against the last release); the file deleted (a new file is compared with an empty one). The file is read
    strictly: a repeated key, NaN or Infinity, a `release` that is not vX.Y.Z, a `commit` that is not 40 lowercase hex
    digits, an `ops` that is not a whole number above 0, a `zero_allocation` that is not true, false or a list of
    some frameworks, or a `since` that is not vX.Y.Z cannot be read. What depends on the release (an `against`, a
    `since` not newer than `release`) is regression.py's to refuse: a release move can leave develop's file so;
  - dotnet/benchmarks/Regression/results/players/noise-floor.json (the players' time gates, #97 phase 2): a player
    configuration's entry removed, its recorded time gate moved down (blocking to advisory or informational, advisory
    to informational), its floor widened (a lower low or a higher high of `mixed_range`, a higher
    `mixed_p90_deviation`); the file deleted (a new file is compared with an empty one). The floor of the statistic the
    gate compares (`gate`, #188) likewise: removed, of another statistic, no longer confirmed by a second run, its
    `range` widened or its `p90_deviation` higher. Read strictly, as above; an entry without those three fields, or with
    a range that is not two finite numbers, the lower first, cannot be read;
  - docs/testing/code-size-budget.json (the code-size gate, #83; dotnet/benchmarks/HeadToHead/README.md, "The code-size
    gate"): a reference raised or removed (what nope or both adds over base, per level and measure), threshold_percent
    or stale_percent raised or removed, the file deleted (a new file is compared with none). A higher reference is the
    explicit decision a growth of NOPE's code needs. Also a narrower measurement (#222 review), which shrinks the
    deltas so that lower references follow: a configuration, a define or a row of one, a Unity package or a level
    removed from what the base's budget measured. A changed version (Unity, a package, the toolchain) alone is not
    one: a re-measured budget's references are judged as numbers. Read strictly, as above; an empty object, a
    percentage that is not a whole number 0 or more, a reference that is not a whole number above 0, or a `measured`
    whose defines, rows or packages are not of the budget's shape, cannot be read;
  - the switches of the banned-API analyzer (gate 7, #161), in any tracked .editorconfig or *.globalconfig (the root
    one and any other, which check_suite_sources.py shape fails anyway): any change to the lines that name RS0030 or
    dotnet_analyzer_diagnostic, or set root, is_global or generated_code, or to the sections that hold them; in the
    watched build-file set derived dynamically from the tree (every *.csproj that transitively imports a file
    referencing BannedApiAnalyzers or BannedSymbols.txt, every file they import regardless of extension, and every
    ancestor Directory.Build.{props,targets} and Directory.Packages.props; failing closed if BannedSymbols.txt exists
    and no analyzed *.csproj is found), with XML comments stripped left-to-right outside <![CDATA[...]]> / <?...?> and
    non-CDATA XML character entities decoded: a line removed that names BannedApi, BannedSymbols,
    NOPE.BannedApis.targets, NOPE.Suite.targets, NOPE.SuiteTests.props, TreatWarningsAsErrors, EnableNETAnalyzers,
    RunAnalyzers, RestoreLockedMode or RestorePackagesWithLockFile; a line added that names RS0030, BannedApi,
    BannedSymbols, RunAnalyzers, RunAnalyzersDuringBuild, EnableNETAnalyzers, TreatWarningsAsErrors,
    WarningsNotAsErrors, NoWarn, WarningLevel, AnalysisLevel, AnalysisMode, CodeAnalysisRuleSet, CompilerResponseFile,
    AdditionalFiles, <Analyzer, AnalyzerConfigFiles, EditorConfigFiles, NOPE.BannedApis.targets, NOPE.Suite.targets,
    NuGetLockFilePath, IsImplicitlyTriggeredBuild, OptimizeImplicitlyTriggeredBuild, SkipCompilerExecution,
    CscToolExe, CscToolPath, DiscoverEditorConfigFiles, DiscoverGlobalAnalyzerConfigFiles,
    ResolvePackageDependenciesForBuildDependsOn, CoreCompileDependsOn, ProjectAssetsFile, ArtifactsPath, Condition=,
    <Import or <![CDATA[; a Target, Choose/When/Otherwise, UsingTask, Task,
    ProjectExtensions or ItemDefinitionGroup element added or changed; a package item (PackageReference,
    PackageVersion, GlobalPackageReference, PackageDownload) added or changed with Remove=, or with an Include/Update
    that holds a wildcard, an MSBuild %XX hex escape, or an @(), %(), $() or -> expression, and one that names the
    analyzer changed or removed (#279), its metadata as attributes or as child elements
    (`<ExcludeAssets>analyzers</ExcludeAssets>` inside the item, #311); a RestoreLockedMode or
    RestorePackagesWithLockFile added with anything but a plain `true`, a
    RestoreForceEvaluate added with anything but a plain `false`, and a RestorePackagesPath, RestoreFallbackFolders,
    RestoreAdditionalProjectFallbackFolders, RestoreConfigFile or RestoreRootConfigDirectory added or changed (review
    of PR #304); a <Compile Include=...>, <UnityTestSource Include=...> or <UnityTestFolder Include=...> added whose
    path is outside the suite suppression scope (Assets/Tests/{Suite,TestKit,Regression}/, dotnet/tests/); an added,
    changed or removed definition of RepoRoot, NopeTestsDir or NopeRuntimeDir (taken as known), or of another
    property a watched compile item is built from that takes one outside that scope, a property no shared build file
    gives an unconditional top-level <Project>/<PropertyGroup> default counting as possibly empty (#279, review of PR
    #304, #332 review), and the same evaluated per analyzed project
    over the files that project imports (its own file, the first Directory.Build.{props,targets} and
    Directory.Packages.props above it and what they import), so a default in a file one project does not import, or
    an import a project drops, does not count for it (#311); a new auto-imported Directory.Build.{props,targets} or
    Directory.Packages.props on an analyzed project's path; and any line added to a watched *.ruleset or *.rsp file
    (every *.ruleset / *.rsp outside Assets/Tests/AnalyzerProbe/ and docs/, plus any on an analyzed project's path or
    imported by a watched build file). For each analyzed project (#279): a file under its obj/ or its .user file
    added, changed or deleted (MSBuild imports them without an <Import>), and so for Directory.Solution.* and
    before./after.<solution>.targets of every solution; its packages.lock.json deleted, or in it or in a
    packages.<name>.lock.json next to it (NuGet takes that one in its place) the analyzer's entry removed from a
    framework that stays (or from all) or changed, or a framework added without it; and a globalPackagesFolder or
    fallbackPackageFolders added or changed in a NuGet.config in its directory or above (review of PR #304). A lock
    file that is not JSON fails closed. A NuGet package file (*.nupkg, *.nupkg.metadata, *.nupkg.sha512), a path
    segment (folder or symlink) named after the analyzer, or anything under .nuget/ added in the repository (#311):
    CI points NUGET_PACKAGES at a folder of the checkout, and the locked restore takes a folder whose hash marker
    matches the lock file as the package;
  - the workflows (#311, #161, #335), as far as a static scan of the text goes: a line added to
    .github/workflows/*.{yml,yaml} or .github/actions/**/action.{yml,yaml} (unanchored `name:` values of a job
    directly under `jobs.<id>`, a step of `steps:` or a composite action itself, and comments outside open quotes left
    out; a `name:` key anywhere else — the workflow's own, read back as `github.workflow`, a matrix, `env:`, `with:`,
    … — is scanned, and after an ambiguous or mismatched flow collection, a flow collection used as a block mapping
    key, a multiline flow collection or quoted scalar with trailing non-comment text on its closing line, a node on a
    `---`/`...` line, or a U+0085/U+2028/U+2029 line break, every line is scanned whole with no exemption;
    YAML 1.2 double-quoted escapes decoded, folded/multiline scalars and bash `\\` / PowerShell `` ` `` continuations
    joined) that names an analyzer switch (RS0030, BannedApi, BannedSymbols, RunAnalyzers, EnableNETAnalyzers,
    TreatWarningsAsErrors, WarningsNotAsErrors, -warnNotAsError, NoWarn, -warnAsMessage, WarningLevel, AnalysisLevel,
    AnalysisMode, CodeAnalysisRuleSet, CompilerResponseFile, AdditionalFiles, AnalyzerConfigFiles, EditorConfigFiles,
    IsImplicitlyTriggeredBuild, OptimizeImplicitlyTriggeredBuild, SkipCompilerExecution, CscToolExe, CscToolPath,
    DiscoverEditorConfigFiles, DiscoverGlobalAnalyzerConfigFiles, ResolvePackageDependenciesForBuildDependsOn,
    CoreCompileDependsOn, ProjectAssetsFile), a lock or restore property (NuGetLockFilePath, RestoreLockedMode,
    RestorePackagesWithLockFile and the restore properties above), an import-redirecting property (or ArtifactsPath,
    except as an input of a game-ci action, whose artifactsPath is its results folder, and `outputs.artifactsPath`),
    a path property of the watched compile items, an analyzer config or build file (.editorconfig, .globalconfig,
    Directory.Build.*, Directory.Packages.*, NOPE.BannedApis.targets, NOPE.Suite*), `--force-evaluate`,
    `--configfile`/`-ConfigFile`, `--lock-file-path`, `--artifacts-path`, NUGET_PACKAGES, NUGET_FALLBACK_PACKAGES,
    `.nuget/packages` or `.nupkg` (except as an input of actions/cache, which restores what an earlier run saved, as
    setup-dotnet's own `cache: true` does), or `--packages`/`-PackagesDirectory` or an `@<file>` response file on a
    command that runs dotnet, msbuild or nuget: an
    environment variable is a property of every project the job builds (`RunAnalyzers: false`), and so is `-p:`.
    Not covered (accepted limits, #311): what the shell builds at run time (a variable, quotes inside a word, a file
    a step writes), the scripts a workflow runs, a line removed; NuGet settings outside the repository (a runner's
    user or machine NuGet.Config); and Gate 7's text fallback for a docs/ file it cannot parse as C#, which cannot
    see a constant expression ("RS" + "0030") or an alias of SuppressMessageAttribute declared in another file (such
    a file reaches the analyzer only through a build file, which is watched). The workflows stay reviewed as code
    and are owned through .github/CODEOWNERS;
  - dotnet/tools/ApiCoverage/BuildRegions.cs (gates 2 to 4, #150/#161): a file added to UnityRegionAllowedFiles (code
    inside #if UNITY_5_3_OR_NEWER is not compiled by .NET gates 2 to 4), the file deleted, or its allowlist, exact-path
    IsUnityRegionAllowed guard, or PublicModifier (\bpublic\b) guard removed, weakened or unreadable.

What it cannot read fails closed (exit 2): a REF that does not resolve to a commit (a missing or empty
--base-ref, a shallow checkout without the base), a gate file that is not valid JSON or has the wrong shape, a git
error, a head that does not merge cleanly into develop, a --prs that is not the list --list-prs writes, a --pulls
that is empty or is not a list of pull requests.

Each loosening is an error (exit 1), unless:
  --judge-head: every open PR on the head carries the label ratchet-loosening (as the API has it when the run starts)
      AND has a non-dismissed review (APPROVED or COMMENTED) by a user with write, maintain or admin permission on the
      repository with commit_id == HEAD_SHA and an approval line naming ratchet-loosening (GitHub REST API through
      `gh api`, GH_TOKEN in CI; #161). Any API error or unreadable response fails closed (exit 2).
  --allow-loosening WHY: by hand; the loosenings are listed as warnings and in the job summary, for the review.
  --allow-if-merged-pr-labelled SHA: a push. The pushed commit must be the merge (or squash) commit of a merged
      pull request that carries the label AND has a commit-bound approval review for that merged PR's head commit
      (GitHub REST API through `gh api`, GH_TOKEN in CI; #161). A push that no such pull request explains fails, and
      an API error fails closed (exit 2).

Exit code 0 when nothing is loosened or the loosening is allowed, 1 when a loosening is not allowed, 2 when an
input cannot be read. Standard library only.
"""
import argparse
import html
import json
import math
import os
import posixpath
import re
import subprocess
import sys
import urllib.parse

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from check_baseline import (ANALYZER_PREFIX, CODE_FIX_PREFIX, METRICS, high, is_analyzer, lowest_ratio,  # noqa: E402
                            number_ends, prefix_of, read_entries, text)
import cs_source  # noqa: E402

LABEL = "ratchet-loosening"
BASELINE = "docs/testing/baseline.json"
LISTS = ("docs/testing/not-yet-referenced.unitask.txt", "docs/testing/not-yet-referenced.awaitable.txt",
         "dotnet/tests/flavor-parity-exceptions.txt", "docs/testing/measurement-exclusions.txt",
         "docs/testing/thread-hops.txt")
SMOKE = "dotnet/tests/unity-smoke-tests.json"
FLOORS = "dotnet/tests/test-floors.json"
BANNED = "dotnet/build/BannedSymbols.txt"
BUILD_REGIONS = "dotnet/tools/ApiCoverage/BuildRegions.cs"
REGRESSION = "dotnet/benchmarks/Regression/baseline.json"
REGRESSION_NAME = "Regression/baseline.json"
PLAYER_FLOOR = "dotnet/benchmarks/Regression/results/players/noise-floor.json"
PLAYER_FLOOR_NAME = "players/noise-floor.json"
CODE_SIZE = "docs/testing/code-size-budget.json"
CODE_SIZE_NAME = "code-size-budget.json"
CODE_SIZE_PERCENTS = ("threshold_percent", "stale_percent")
# A player configuration's time gate (players.py time_gate), from the strictest down.
PLAYER_GATES = {"blocking": 2, "advisory": 1, "informational": 0}
FRAMEWORKS = ("net8.0", "net9.0")
# regression.py PLAYER_CEILING: what a declared worst case without player_bound may lose on a player.
PLAYER_BOUND = 0.10
COMMIT = re.compile(r"[0-9a-f]{40}")
EDITORCONFIG = ".editorconfig"
ISSUE_SUFFIX = re.compile(r"\s+#\d+\b.*$")
BASE_BRANCH = "develop"
# The switches of the banned-API analyzer (RS0030), by kind of file (#133, #161).
CONFIG_SWITCH = re.compile(r"RS0030|dotnet_analyzer_diagnostic|^\s*(?:root|is_global|generated_code)\s*=", re.IGNORECASE)
MSBUILD_REMOVED = re.compile(
    r"BannedApi|BannedSymbols|NOPE\.BannedApis\.targets|NOPE\.Suite\.targets|NOPE\.SuiteTests\.props|"
    r"TreatWarningsAsErrors|EnableNETAnalyzers|RunAnalyzers|RestoreLockedMode|RestorePackagesWithLockFile",
    re.IGNORECASE,
)
# MSBuild properties that load extra files without an <Import> element, redirect implicit imports
# (Directory.Build.*, project extensions, wildcards), or skip them altogether (#161 / #255 delta B2).
# Any added or changed occurrence in a watched build file is flagged as a loosening, and path-valued
# elements are also followed as import edges in watched_build_files(). Entries ending in "*" match prefixes.
IMPORT_REDIRECT_PROPERTIES = (
    "CustomBefore*",
    "CustomAfter*",
    "BeforeMicrosoftNETSdkTargets",
    "AfterMicrosoftNetSdkProps",
    "AfterMicrosoftNETSdkTargets",
    "BeforeTargetFrameworkInferenceTargets",
    "AfterTargetFrameworkInferenceTargets",
    "ImportDirectoryBuildProps",
    "ImportDirectoryBuildTargets",
    "DirectoryBuildPropsPath",
    "DirectoryBuildTargetsPath",
    "DirectoryBuildPropsFile",
    "DirectoryBuildTargetsFile",
    "_DirectoryBuildPropsFile",
    "_DirectoryBuildPropsBasePath",
    "_DirectoryBuildTargetsFile",
    "_DirectoryBuildTargetsBasePath",
    "ImportDirectoryPackagesProps",
    "DirectoryPackagesPropsPath",
    "_DirectoryPackagesPropsFile",
    "_DirectoryPackagesPropsBasePath",
    "ImportProjectExtensionProps",
    "ImportProjectExtensionTargets",
    "MSBuildProjectExtensionsPath",
    "MSBuildUserExtensionsPath",
    "MSBuildExtensionsPath*",
    "BaseIntermediateOutputPath",
    "UseArtifactsOutput",
    "ImportByWildcard*",
    "ImportUserLocationsByWildcard*",
    "UsingMicrosoftNETSdk",
    "AlternateCommonProps",
)


def _property_name_pattern(name):
    if name.endswith("*"):
        return r"\b" + re.escape(name[:-1]) + r"[A-Za-z0-9_]*"
    return r"\b" + re.escape(name) + r"\b"


IMPORT_REDIRECT_RE = re.compile(
    "|".join(_property_name_pattern(name) for name in IMPORT_REDIRECT_PROPERTIES),
    re.IGNORECASE,
)
XML_DTD_RE = re.compile(r"<!(?:DOCTYPE|ENTITY)\b", re.IGNORECASE)
# MSBuild elements that defer, skip, conditionally gate, or execute custom logic around child elements without
# naming any analyzer keyword (#161 / #255 delta 2 B1). Adding or changing any of these in a watched build file
# is flagged as a loosening, in addition to flagging any keyword element whose XML ancestor chain changed.
MSBUILD_STRUCTURAL_ELEMENTS = (
    "Target",
    "ProjectExtensions",
    "Choose",
    "When",
    "Otherwise",
    "UsingTask",
    "Task",
    # Sets metadata (ExcludeAssets="analyzers", PrivateAssets) on every item of a type without naming one (#279).
    "ItemDefinitionGroup",
)
MSBUILD_STRUCTURAL_RE = re.compile(
    r"<\s*/?\s*(?:" + "|".join(MSBUILD_STRUCTURAL_ELEMENTS) + r")\b",
    re.IGNORECASE,
)
MSBUILD_STRUCTURAL_SET = {name.lower() for name in MSBUILD_STRUCTURAL_ELEMENTS}
# Extra compiler/analyzer/target properties that skip or bypass Roslyn analyzers in .NET SDK builds (#332 review):
# IsImplicitlyTriggeredBuild + OptimizeImplicitlyTriggeredBuild sets _SkipAnalyzers=true in Microsoft.Managed.Core.targets
# even when TreatWarningsAsErrors=true; ResolvePackageDependenciesForBuildDependsOn / CoreCompileDependsOn can drop
# ResolveLockFileAnalyzers; DiscoverEditorConfigFiles/DiscoverGlobalAnalyzerConfigFiles drop .editorconfig/.globalconfig;
# SkipCompilerExecution, CscToolExe/CscToolPath, and ProjectAssetsFile bypass or redirect compilation/package assets.
EXTRA_ANALYZER_SWITCHES = (
    r"IsImplicitlyTriggeredBuild|OptimizeImplicitlyTriggeredBuild|SkipCompilerExecution|"
    r"CscToolExe|CscToolPath|DiscoverEditorConfigFiles|DiscoverGlobalAnalyzerConfigFiles|"
    r"ResolvePackageDependenciesForBuildDependsOn|CoreCompileDependsOn|ProjectAssetsFile"
)
MSBUILD_ADDED = re.compile(
    r"RS0030|BannedApi|BannedSymbols|RunAnalyzers|RunAnalyzersDuringBuild|EnableNETAnalyzers|"
    r"TreatWarningsAsErrors|WarningsNotAsErrors|NoWarn|WarningLevel|AnalysisLevel|AnalysisMode|"
    r"CodeAnalysisRuleSet|CompilerResponseFile|AdditionalFiles|<\s*Analyzer\b|AnalyzerConfigFiles|"
    r"EditorConfigFiles|NOPE\.BannedApis\.targets|NOPE\.Suite\.targets|\bCondition\s*=|"
    r"<\s*Import\b|<!\[CDATA\[|\bItemName\s*=\s*['\"]Compile\b|NuGetLockFilePath|\bArtifactsPath\b|"
    + EXTRA_ANALYZER_SWITCHES,
    re.IGNORECASE,
)
SUITE_COMPILE_SCOPE = ("Assets/Tests/Suite/", "Assets/Tests/TestKit/", "Assets/Tests/Regression/", "dotnet/tests/")
# Package items (#279): one that removes, or that selects by a wildcard, MSBuild %XX hex escape, or an item, property
# or metadata expression, can drop or re-shape Microsoft.CodeAnalysis.BannedApiAnalyzers without naming it.
PACKAGE_ITEMS = ("packagereference", "packageversion", "globalpackagereference", "packagedownload")
PACKAGE_ITEM_RE = re.compile("|".join(PACKAGE_ITEMS), re.IGNORECASE)
ITEM_EXPRESSION_RE = re.compile(r"[*?%]|[@$]\(|->")
BANNED_PACKAGE = "microsoft.codeanalysis.bannedapianalyzers"
# Lock-file properties (#279): CI restores in locked mode, so packages.lock.json pins the analyzer. Adding one is
# allowed only as a plain `true` (a tightening); anything else is flagged, and so is removing one (MSBUILD_REMOVED).
LOCK_PROPERTIES_RE = re.compile(r"RestoreLockedMode|RestorePackagesWithLockFile", re.IGNORECASE)
# Restore properties that defeat the lock file (#279, review of PR #304): RestoreForceEvaluate re-resolves in place of
# the locked restore (allowed only as a plain `false`); the others take packages from, or read the NuGet settings of,
# another folder, where a package with the analyzer's hash marker but without its DLLs passes the locked restore.
RESTORE_REDIRECT_RE = re.compile(
    r"RestoreForceEvaluate|RestorePackagesPath|RestoreFallbackFolders(?:Excludes)?|"
    r"RestoreAdditionalProjectFallbackFolders(?:Excludes)?|RestoreConfigFile|RestoreRootConfigDirectory",
    re.IGNORECASE,
)
LOCK_FILE = "packages.lock.json"
# NuGet's project-specific lock file, which it takes in place of packages.lock.json (#279, review of PR #304). Any
# packages.<name>.lock.json next to an analyzed project counts: which name NuGet uses depends on the project's name.
PROJECT_LOCK_FILE = re.compile(r"packages\.(.+)\.lock\.json")
# NuGet settings (#279, review of PR #304): the package folders a NuGet.config next to or above an analyzed project
# sets. Its package sources are not watched: the lock file's contentHash already rejects another package.
NUGET_CONFIG = "nuget.config"
# The path properties resolve_msbuild_path() takes as known (#279): their definitions are not evaluated, so any added
# or changed one is flagged. Every other $(Property) of a watched compile item is expanded from its definitions.
ASSUMED_PATH_PROPERTIES = ("RepoRoot", "NopeTestsDir", "NopeRuntimeDir")
BUILTIN_PATH_PROPERTIES = ("MSBuildThisFileDirectory", "MSBuildProjectDirectory")
PROPERTY_REF = re.compile(r"\$\(\s*([A-Za-z_][A-Za-z0-9_-]*)\s*\)")
EXPANSION_DEPTH = 6
EXPANSION_LIMIT = 256
RULESET_RSP_EXEMPT_PREFIXES = ("Assets/Tests/AnalyzerProbe/", "docs/")
AUTO_IMPORT_BUILD_FILES = ("directory.build.props", "directory.build.targets", "directory.packages.props")
AUTO_IMPORT_RSP_FILES = ("directory.build.rsp", "csc.rsp", "mcs.rsp")
GET_PATH_OF_FILE_ABOVE = re.compile(
    r"\$\(\[MSBuild\]::GetPathOfFileAbove\(\s*['\"]([^'\"]+)['\"](?:\s*,\s*['\"]([^'\"]*)['\"])?\s*\)\)",
    re.IGNORECASE,
)
XML_ATTR = re.compile(r"([A-Za-z_][A-Za-z0-9_.:-]*)\s*=\s*(?:\"([^\"]*)\"|'([^']*)')")
# A NuGet package file (#311): a .nupkg, or the hash marker of an extracted package that the restore trusts.
NUGET_PACKAGE_FILE = re.compile(r"\.nupkg(?:\.metadata|\.sha512)?$", re.IGNORECASE)
# The workflows (#311, #161): what a workflow hands to MSBuild or NuGet reaches every project of a job without a build
# file. An environment variable is a property (`RunAnalyzers: false`, `NoWarn: RS0030`), and so is `-p:`/`-property:`;
# `-warnNotAsError:`/`-noWarn:`/`-warnAsMessage:` are MSBuild switches; `--force-evaluate` re-resolves past the lock
# file; `--configfile`, NUGET_PACKAGES and NUGET_FALLBACK_PACKAGES take another NuGet.config or package folder; and a
# step can rewrite or delete an analyzer config or build file. Matched by name anywhere in an added line.
WORKFLOW_SWITCH = re.compile(
    r"RS0030|BannedApi|BannedSymbols|RunAnalyzers|EnableNETAnalyzers|TreatWarningsAsErrors|WarningsNotAsErrors|"
    r"WarnNotAsError|NoWarn|WarnAsMessage|WarningLevel|AnalysisLevel|AnalysisMode|CodeAnalysisRuleSet|"
    r"CompilerResponseFile|AdditionalFiles|AnalyzerConfigFiles|EditorConfigFiles|NuGetLockFilePath|"
    r"RestoreLockedMode|RestorePackagesWithLockFile|NUGET_PACKAGES|NUGET_FALLBACK_PACKAGES|"
    r"(?<![\w-])--?configfile\b|--force-evaluate|--lock-file-path|--artifacts-path|"
    r"\.editorconfig|\.globalconfig|Directory\.Build\.|Directory\.Packages\.|NOPE\.BannedApis|NOPE\.Suite|"
    + EXTRA_ANALYZER_SWITCHES + "|" + RESTORE_REDIRECT_RE.pattern + "|" + IMPORT_REDIRECT_RE.pattern,
    re.IGNORECASE,
)
# ArtifactsPath in MSBuild sets UseArtifactsOutput=true and redirects obj/, where implicit *.props/*.targets load.
# `game-ci/unity-test-runner` has an `artifactsPath:` input and output of its own: the input is left out only in the
# `with:` of a game-ci step (an `actions/github-script` input can export ArtifactsPath to the steps after it), and
# `outputs.artifactsPath` is taken out of a line before the search, not the line left out (a trailing
# `# outputs.artifactsPath` comment must not hide an `ArtifactsPath: ../art` env key) (#332 delta).
WORKFLOW_ARTIFACTS_PATH = re.compile(r"\bArtifactsPath\b", re.IGNORECASE)
WORKFLOW_OUTPUTS_ARTIFACTS_PATH = re.compile(r"\boutputs\.artifactsPath\b", re.IGNORECASE)
WORKFLOW_ARTIFACTS_PATH_ACTIONS = ("game-ci",)
# A package folder (#311, #332 review): an archive unpacked into `.nuget/packages`, or a `.nupkg` file or hash marker
# written there. An actions/cache input (`path: ~/.nuget/packages`) is left out: the cache restores what an earlier
# run saved, the channel setup-dotnet's `cache: true` opens without naming the folder (#332 delta).
WORKFLOW_PACKAGE_FOLDER = re.compile(r"\.nuget[/\\]packages|\.nupkg", re.IGNORECASE)
WORKFLOW_PACKAGE_FOLDER_ACTIONS = ("actions/cache",)
WORKFLOW_USES_VALUE = re.compile(r"""^['"]?([^\s'"@#]+)""")
# `--packages` is also an option of the repository's own scripts, and `@` appears in `uses: action@sha`: both are
# checked only on shell command segments whose command word is dotnet, msbuild or nuget (`$RUNNER_TEMP/nuget` is an
# argument to python3, not a command word).
WORKFLOW_PACKAGES = re.compile(r"(?<![\w-])(?:--packages|-packagesdirectory)\b", re.IGNORECASE)
WORKFLOW_RESTORE_TOOLS = frozenset(("dotnet", "dotnet.exe", "msbuild", "msbuild.exe", "nuget", "nuget.exe"))
WORKFLOW_CMD_WRAPPERS = frozenset(("env", "exec", "command", "nohup", "time", "sudo", "xargs"))
WORKFLOW_YAML_KEY_PREFIX = re.compile(
    r"""^(?:-\s+)*(?:[?:]\s+|(?:"(?:[^"\\]|\\.)*"|'(?:[^']|'')*'|[A-Za-z0-9_.-]+)\s*:\s+)?(?:(?:!\S+|&[^\s,\[\]{}]+)\s+)*"""
)
WORKFLOW_ANCHOR_PREFIX = re.compile(r"^(?:!\S+\s+)*&[^\s,\[\]{}]")
WORKFLOW_NODE_PROPS_ONLY = re.compile(r"^(?:(?:!\S+|&[^\s,\[\]{}]+)(?:\s+|$))+(?:#.*)?$")
# Line breaks that str.splitlines() honours and YAML 1.2 does not (U+0085, U+2028 and U+2029 are breaks in YAML 1.1
# parsers too; the C0 ones are not printable YAML): a line holding one is scanned whole (#335).
WORKFLOW_ODD_BREAKS = re.compile("[\x0b\x0c\x1c\x1d\x1e\x85\u2028\u2029]")
WORKFLOW_BLOCK_VALUE = re.compile(
    r"^(?:(?:!\S+|&[^\s,\[\]{}]+)\s+)*([|>])(?:[+-]|[1-9][+-]?|[+-][1-9])?\s*(?:#.*)?$"
)
YAML_ESCAPES = {
    "0": "\0", "a": "\a", "b": "\b", "t": "\t", "\t": "\t", "n": "\n", "v": "\v", "f": "\f",
    "r": "\r", "e": "\x1b", " ": " ", '"': '"', "/": "/", "\\": "\\",
    "N": "\x85", "_": "\xa0", "L": "\u2028", "P": "\u2029",
}
IDENTITY = ["-c", "user.name=ratchet", "-c", "user.email=ratchet@invalid"]


class CannotRead(Exception):
    pass


# --- Reading both sides ------------------------------------------------------------------------------------------

def git(root, *args):
    return subprocess.run(["git", "-C", root] + list(args), capture_output=True, text=True)


def resolve(root, ref):
    if not ref:
        raise CannotRead("no base to compare with (an empty --base-ref; on a push, github.event.before is missing)")
    r = git(root, "rev-parse", "--verify", "--quiet", "--end-of-options", ref + "^{commit}")
    if r.returncode != 0 or not r.stdout.strip():
        raise CannotRead("the base {} is not a commit of this checkout (a shallow clone, or a ref that does not "
                         "exist); the ratchet cannot tell what the change loosens".format(ref))
    return r.stdout.strip()


def at_base(root, sha, path):
    """The file at the base commit, or None when it did not exist there."""
    listed = git(root, "ls-tree", "--name-only", sha, "--", path)
    if listed.returncode != 0:
        raise CannotRead("git ls-tree {} {}: {}".format(sha, path, listed.stderr.strip()))
    if listed.stdout.strip() != path:
        return None
    shown = git(root, "show", "{}:{}".format(sha, path))
    if shown.returncode != 0:
        raise CannotRead("git show {}:{}: {}".format(sha, path, shown.stderr.strip()))
    return shown.stdout


def at_base_many(root, sha, paths):
    """Reads multiple paths at commit sha in one `git cat-file --batch` call; missing paths map to None."""
    out = {}
    batch = [p for p in paths if "\n" not in p]
    for p in paths:
        if "\n" in p:
            out[p] = at_base(root, sha, p)
    if not batch:
        return out
    payload = "".join("{}:{}\n".format(sha, p) for p in batch).encode("utf-8")
    r = subprocess.run(["git", "-C", root, "cat-file", "--batch"], input=payload, capture_output=True)
    if r.returncode != 0:
        raise CannotRead("git cat-file --batch {}: {}".format(sha, r.stderr.decode("utf-8", errors="replace").strip()))
    data = r.stdout
    pos = 0
    for p in batch:
        nl = data.find(b"\n", pos)
        if nl < 0:
            raise CannotRead("git cat-file --batch {}: truncated header for {}".format(sha, p))
        header = data[pos:nl].decode("utf-8", errors="replace")
        pos = nl + 1
        parts = header.split()
        if len(parts) >= 2 and parts[-1] == "missing":
            out[p] = None
            continue
        if len(parts) < 3 or parts[1] != "blob":
            raise CannotRead("git cat-file --batch {}: unexpected header {!r} for {}".format(sha, header, p))
        size = int(parts[2])
        try:
            out[p] = data[pos:pos + size].decode("utf-8")
        except UnicodeDecodeError as e:
            raise CannotRead("the base's {}: {}".format(p, e))
        pos += size + 1  # trailing LF after object payload
    return out


def in_tree(root, path):
    full = os.path.join(root, path)
    if not os.path.exists(full):
        return None
    try:
        with open(full, encoding="utf-8") as fh:
            return fh.read()
    except (OSError, UnicodeDecodeError) as e:
        raise CannotRead("{}: {}".format(path, e))


def _no_constant(name):
    raise ValueError("{} is not a number (JSON has no NaN or Infinity)".format(name))


def _no_repeated_key(pairs):
    out = {}
    for key, value in pairs:
        if key in out:
            raise ValueError("the key {!r} appears twice in one object".format(key))
        out[key] = value
    return out


def parse_json(text_, where, strict=False):
    """strict: NaN, Infinity and a key that appears twice are errors, as regression.py's load() reads the benchmark
    baseline. A plain parse keeps the last copy of a repeated key, which could hide a looser first copy."""
    try:
        if strict:
            return json.loads(text_, parse_constant=_no_constant, object_pairs_hook=_no_repeated_key)
        return json.loads(text_)
    except ValueError as e:
        raise CannotRead("{} is not valid JSON: {}".format(where, e))


# --- What loosens ------------------------------------------------------------------------------------------------

def list_keys(text_):
    """The entries of a list file: each line that is not blank or a // comment, without its #issue and reason."""
    keys = []
    for line in text_.splitlines():
        s = line.strip()
        if s and not s.startswith("//"):
            keys.append(ISSUE_SUFFIX.sub("", s))
    return keys


def banned_keys(text_):
    keys = set()
    for line in text_.splitlines():
        s = line.strip()
        if s and not s.startswith("#") and not s.startswith("//"):
            keys.add(s.split(";", 1)[0].strip())
    return keys


def is_config(path):
    name = os.path.basename(path).lower()
    return name == ".editorconfig" or name.endswith(".globalconfig")


def is_msbuild(path):
    return path.lower().endswith((".props", ".targets", ".csproj"))


def is_ruleset_or_rsp(path):
    return path.lower().endswith((".ruleset", ".rsp"))


def config_switches(text_):
    """(section, line) of the lines of an analyzer config that switch the banned-API analyzer."""
    section, found = "", []
    for line in text_.splitlines():
        s = line.strip()
        if s.startswith("[") and s.endswith("]"):
            section = s
        elif CONFIG_SWITCH.search(s) and not s.startswith("#") and not s.startswith(";"):
            found.append((section, re.sub(r"\s+", " ", s)))
    return sorted(found)


def _skip_xml_doctype(text_, start, where):
    """Returns the index right after a <!DOCTYPE ...> declaration (including any [...] internal subset).

    Preserves quotes and comments inside the internal subset so an entity value such as `"<!--"` cannot
    start a fake XML comment (#161 / #255 delta B1). Unclosed DOCTYPE declarations fail closed."""
    n = len(text_)
    j = start + 9
    in_subset = False
    quote = None
    while j < n:
        ch = text_[j]
        if quote:
            if ch == quote:
                quote = None
            j += 1
        elif text_.startswith("<!--", j):
            end = text_.find("-->", j + 4)
            if end < 0:
                raise CannotRead("{}: unclosed XML comment inside <!DOCTYPE".format(where))
            j = end + 3
        elif ch in "\"'":
            quote = ch
            j += 1
        elif not in_subset and ch == "[":
            in_subset = True
            j += 1
        elif in_subset and ch == "]":
            in_subset = False
            j += 1
        elif not in_subset and ch == ">":
            return j + 1
        else:
            j += 1
    raise CannotRead("{}: unclosed <!DOCTYPE declaration".format(where))


def _skip_xml_entity(text_, start, where):
    """Returns the index right after a standalone <!ENTITY ...> declaration; fails closed if unclosed."""
    n = len(text_)
    j = start + 8
    quote = None
    while j < n:
        ch = text_[j]
        if quote:
            if ch == quote:
                quote = None
        elif ch in "\"'":
            quote = ch
        elif ch == ">":
            return j + 1
        j += 1
    raise CannotRead("{}: unclosed <!ENTITY declaration".format(where))


def strip_xml_comments(text_, where):
    """Strips XML comments left-to-right outside <![CDATA[...]]>, <?...?>, and <!DOCTYPE>/<!ENTITY>.

    Does NOT decode XML entities: structural XML parsers must run on raw markup so escaped tags such as
    `&lt;/PropertyGroup&gt;` stay character data and cannot desync the parser from MSBuild (#161 / #255 delta 3 B1).
    Scanning left-to-right prevents `<!--` inside CDATA, PIs, or DTD entity values from opening a fake comment.
    Unclosed constructs fail closed."""
    out = []
    i, n = 0, len(text_)
    while i < n:
        if text_.startswith("<![CDATA[", i):
            end = text_.find("]]>", i + 9)
            if end < 0:
                raise CannotRead("{}: unclosed <![CDATA[ section".format(where))
            out.append(text_[i:end + 3])
            i = end + 3
        elif text_.startswith("<!--", i):
            end = text_.find("-->", i + 4)
            if end < 0:
                raise CannotRead("{}: unclosed XML comment".format(where))
            out.append("\n" * text_[i:end + 3].count("\n"))
            i = end + 3
        elif text_.startswith("<?", i):
            end = text_.find("?>", i + 2)
            if end < 0:
                raise CannotRead("{}: unclosed XML processing instruction".format(where))
            out.append(text_[i:end + 2])
            i = end + 2
        elif text_[i:i + 9].upper() == "<!DOCTYPE" and (i + 9 == n or text_[i + 9] in " \t\r\n[>"):
            end = _skip_xml_doctype(text_, i, where)
            out.append(text_[i:end])
            i = end
        elif text_[i:i + 8].upper() == "<!ENTITY" and (i + 8 == n or text_[i + 8] in " \t\r\n>"):
            end = _skip_xml_entity(text_, i, where)
            out.append(text_[i:end])
            i = end
        else:
            out.append(text_[i])
            i += 1
    return "".join(out)


def _unescape_tag_attr_values(tag_text):
    """Unescapes XML entities only inside quoted attribute values of a single start/empty tag."""
    out = []
    i, n = 0, len(tag_text)
    while i < n:
        ch = tag_text[i]
        if ch in "\"'":
            end = tag_text.find(ch, i + 1)
            if end < 0:
                out.append(tag_text[i:])
                break
            out.append(ch + html.unescape(tag_text[i + 1:end]) + ch)
            i = end + 1
        else:
            out.append(ch)
            i += 1
    return "".join(out)


def unescape_xml_data(raw_code):
    """Unescapes XML entities only in text-node character data and quoted attribute values of comment-stripped XML.

    Used solely for keyword matching inside text/attributes; structural parsers always read raw_code directly
    (#161 / #255 delta 3 B1)."""
    out = []
    i, n = 0, len(raw_code)
    while i < n:
        lt = raw_code.find("<", i)
        if lt < 0:
            out.append(html.unescape(raw_code[i:]))
            break
        if lt > i:
            out.append(html.unescape(raw_code[i:lt]))
        if raw_code.startswith("<![CDATA[", lt):
            end = raw_code.find("]]>", lt + 9)
            nxt = n if end < 0 else end + 3
            out.append(raw_code[lt:nxt])
            i = nxt
        elif raw_code.startswith("<?", lt):
            end = raw_code.find("?>", lt + 2)
            nxt = n if end < 0 else end + 2
            out.append(raw_code[lt:nxt])
            i = nxt
        elif raw_code[lt:lt + 9].upper() == "<!DOCTYPE" and (lt + 9 == n or raw_code[lt + 9] in " \t\r\n[>"):
            nxt = _skip_xml_doctype(raw_code, lt, "xml")
            out.append(raw_code[lt:nxt])
            i = nxt
        elif raw_code[lt:lt + 8].upper() == "<!ENTITY" and (lt + 8 == n or raw_code[lt + 8] in " \t\r\n>"):
            nxt = _skip_xml_entity(raw_code, lt, "xml")
            out.append(raw_code[lt:nxt])
            i = nxt
        elif lt + 1 < n and raw_code[lt + 1] == "/":
            gt = raw_code.find(">", lt + 2)
            nxt = n if gt < 0 else gt + 1
            out.append(raw_code[lt:nxt])
            i = nxt
        elif lt + 1 < n and (raw_code[lt + 1].isalpha() or raw_code[lt + 1] == "_"):
            k = lt + 1
            quote = None
            while k < n:
                ch = raw_code[k]
                if quote:
                    if ch == quote:
                        quote = None
                elif ch in "\"'":
                    quote = ch
                elif ch == ">":
                    break
                k += 1
            nxt = n if k >= n else k + 1
            out.append(_unescape_tag_attr_values(raw_code[lt:nxt]))
            i = nxt
        else:
            out.append("<")
            i = lt + 1
    return "".join(out)


def xml_start_tags(code):
    """Yields (tag_name_lower, attrs_dict) for every XML start/empty tag in raw comment-stripped XML.

    Attribute values are XML-unescaped; tag boundaries come strictly from raw markup."""
    i, n = 0, len(code)
    while i < n:
        lt = code.find("<", i)
        if lt < 0:
            return
        if code.startswith("<![CDATA[", lt):
            end = code.find("]]>", lt + 9)
            i = n if end < 0 else end + 3
            continue
        if code.startswith("<?", lt):
            end = code.find("?>", lt + 2)
            i = n if end < 0 else end + 2
            continue
        if code[lt:lt + 9].upper() == "<!DOCTYPE" and (lt + 9 == n or code[lt + 9] in " \t\r\n[>"):
            i = _skip_xml_doctype(code, lt, "xml")
            continue
        if code[lt:lt + 8].upper() == "<!ENTITY" and (lt + 8 == n or code[lt + 8] in " \t\r\n>"):
            i = _skip_xml_entity(code, lt, "xml")
            continue
        if lt + 1 >= n or not (code[lt + 1].isalpha() or code[lt + 1] == "_"):
            i = lt + 1
            continue
        j = lt + 1
        while j < n and (code[j].isalnum() or code[j] in "_.:-"):
            j += 1
        tag = code[lt + 1:j].lower()
        # Scan to the closing '>' while respecting quoted attribute values.
        k = j
        quote = None
        while k < n:
            ch = code[k]
            if quote:
                if ch == quote:
                    quote = None
            elif ch in "\"'":
                quote = ch
            elif ch == ">":
                break
            k += 1
        attrs = {}
        for m in XML_ATTR.finditer(code[j:k]):
            raw_val = m.group(2) if m.group(2) is not None else m.group(3)
            attrs[m.group(1).lower()] = html.unescape(raw_val)
        yield tag, attrs
        i = k + 1


def xml_property_elements(code, name_re):
    """Yields (tag_lower, attrs_tuple, normalized_inner) for XML elements in raw comment-stripped XML whose tag
    matches name_re; attribute values and inner character data are XML-unescaped."""
    i, n = 0, len(code)
    while i < n:
        lt = code.find("<", i)
        if lt < 0:
            return
        if code.startswith("<![CDATA[", lt):
            end = code.find("]]>", lt + 9)
            i = n if end < 0 else end + 3
            continue
        if code.startswith("<?", lt):
            end = code.find("?>", lt + 2)
            i = n if end < 0 else end + 2
            continue
        if code[lt:lt + 9].upper() == "<!DOCTYPE" and (lt + 9 == n or code[lt + 9] in " \t\r\n[>"):
            i = _skip_xml_doctype(code, lt, "xml")
            continue
        if code[lt:lt + 8].upper() == "<!ENTITY" and (lt + 8 == n or code[lt + 8] in " \t\r\n>"):
            i = _skip_xml_entity(code, lt, "xml")
            continue
        if lt + 1 >= n or not (code[lt + 1].isalpha() or code[lt + 1] == "_"):
            i = lt + 1
            continue
        j = lt + 1
        while j < n and (code[j].isalnum() or code[j] in "_.:-"):
            j += 1
        tag = code[lt + 1:j]
        k = j
        quote = None
        while k < n:
            ch = code[k]
            if quote:
                if ch == quote:
                    quote = None
            elif ch in "\"'":
                quote = ch
            elif ch == ">":
                break
            k += 1
        if k >= n:
            return
        self_closing = k > j and code[k - 1] == "/"
        if name_re.fullmatch(tag):
            attrs = {}
            for m in XML_ATTR.finditer(code[j:k]):
                raw_val = m.group(2) if m.group(2) is not None else m.group(3)
                attrs[m.group(1).lower()] = html.unescape(raw_val)
            attrs_key = tuple(sorted(attrs.items()))
            if self_closing:
                yield tag.lower(), attrs_key, ""
                i = k + 1
            else:
                close_m = re.search(r"</" + re.escape(tag) + r"\s*>", code[k + 1:], re.IGNORECASE)
                if close_m:
                    inner = re.sub(r"\s+", " ", html.unescape(code[k + 1:k + 1 + close_m.start()]).strip())
                    yield tag.lower(), attrs_key, inner
                    i = k + 1 + close_m.end()
                else:
                    inner = re.sub(r"\s+", " ", html.unescape(code[k + 1:]).strip())
                    yield tag.lower(), attrs_key, inner
                    return
        else:
            i = k + 1


def _ancestor_dirs(path):
    """Directory of path and every ancestor up to repo root ''."""
    d = posixpath.dirname(path)
    out = []
    while True:
        out.append(d)
        if not d:
            return out
        d = posixpath.dirname(d)


def resolve_msbuild_path(owner_path, raw_expr, paths=None):
    """Resolves a repo-relative MSBuild path expression from owner_path, or None if unresolved / outside repo."""
    expr = raw_expr.strip().replace("\\", "/")
    if not expr:
        return None
    owner_dir = posixpath.dirname(owner_path)
    m = GET_PATH_OF_FILE_ABOVE.fullmatch(expr)
    if m and paths is not None:
        target_name = m.group(1).strip().replace("\\", "/")
        start_expr = (m.group(2) or "").strip()
        if start_expr:
            start_dir = resolve_msbuild_path(owner_path, start_expr)
            if start_dir is None:
                return None
            start_dir = start_dir.rstrip("/")
        else:
            start_dir = owner_dir
        path_map = {p.lower(): p for p in paths}
        d = start_dir
        while True:
            cand = posixpath.normpath(posixpath.join(d, target_name) if d else target_name)
            hit = path_map.get(cand.lower())
            if hit:
                return hit
            if not d:
                return None
            d = posixpath.dirname(d)

    owner_prefix = owner_dir + "/" if owner_dir else ""
    macros = [
        ("$(MSBuildThisFileDirectory)", owner_prefix),
        ("$(RepoRoot)", ""),
        ("$(NopeTestsDir)", "Assets/Tests/"),
        ("$(NopeRuntimeDir)", "Packages/Unity-NOPE/Runtime/"),
    ]
    # $(MSBuildProjectDirectory) expands to the importing .csproj's directory, NOT an imported .props/.targets file's
    # directory (#255 delta 4). Expand it only inside .csproj files so imported build files fail closed (None).
    if owner_path.lower().endswith(".csproj"):
        macros.append(("$(MSBuildProjectDirectory)", owner_prefix))
    repo_rooted = any(expr.lower().startswith(k.lower()) for k, _ in macros)
    resolved = expr
    for macro, value in macros:
        resolved = re.sub(re.escape(macro), lambda _, v=value: v, resolved, flags=re.IGNORECASE)
    if any(ch in resolved for ch in "$@%"):
        return None
    if resolved.startswith("/"):
        return None
    joined = resolved if repo_rooted else (posixpath.join(owner_dir, resolved) if owner_dir else resolved)
    norm = posixpath.normpath(joined)
    if norm == ".":
        return ""
    if norm == ".." or norm.startswith("../") or norm.startswith("/"):
        return None
    return norm


def compile_includes(code):
    """Set of individual Include paths from all <Compile Include=...> elements in comment-stripped XML, and of the
    sources a <UnityTestFolder Include=...> or <UnityTestSource Include=...> adds (build/UnityTestSources.targets
    compiles copies of $(NopeTestsDir)<folder>/**/*.cs and of each UnityTestSource, #279)."""
    out = set()
    for tag, attrs in xml_start_tags(code):
        if tag in ("compile", "unitytestsource", "unitytestfolder") and "include" in attrs:
            for item in attrs["include"].split(";"):
                s = item.strip()
                if s:
                    out.add(s if tag != "unitytestfolder" else "$(NopeTestsDir)" + s.rstrip("/\\") + "/**/*.cs")
    return out


def is_in_suite_compile_scope(owner_path, raw_entry):
    resolved = resolve_msbuild_path(owner_path, raw_entry)
    return resolved is not None and any(resolved.startswith(prefix) for prefix in SUITE_COMPILE_SCOPE)


def _property_names(text_):
    return {m.group(1).lower() for m in PROPERTY_REF.finditer(text_)}


def compile_items_of(files, reader, where):
    """({file: comment-stripped code}, {file: compile_includes}) of the files reader can read. Every watched build file
    is MSBuild XML whatever its extension: an imported .xml holds path properties as well (review of PR #304)."""
    codes, includes = {}, {}
    for f in sorted(files):
        txt = reader(f)
        if txt is None:
            continue
        codes[f] = strip_xml_comments(txt, "{}:{}".format(where, f))
        includes[f] = compile_includes(codes[f])
    return codes, includes


def xml_property_definitions(code, name_re):
    """Yields (tag_lower, attrs_tuple, normalized_inner, is_default_group) for XML elements in raw comment-stripped
    MSBuild XML whose tag matches name_re and whose direct parent is a <PropertyGroup>.

    An item metadata element under <ItemGroup> is not an MSBuild property and is ignored. is_default_group is True
    only when the element sits in a top-level <Project>/<PropertyGroup> whose <PropertyGroup> itself is unconditional
    or guarded by `'$(tag)' == ''`, so a property inside a <Target> or conditional <PropertyGroup> still contributes
    its value to scope expansion without counting as an unconditional default in possibly_empty() (#332 review)."""
    stack = []
    i, n = 0, len(code)
    while i < n:
        lt = code.find("<", i)
        if lt < 0:
            return
        if code.startswith("<![CDATA[", lt):
            end = code.find("]]>", lt + 9)
            i = n if end < 0 else end + 3
            continue
        if code.startswith("<?", lt):
            end = code.find("?>", lt + 2)
            i = n if end < 0 else end + 2
            continue
        if code[lt:lt + 9].upper() == "<!DOCTYPE" and (lt + 9 == n or code[lt + 9] in " \t\r\n[>"):
            i = _skip_xml_doctype(code, lt, "xml")
            continue
        if code[lt:lt + 8].upper() == "<!ENTITY" and (lt + 8 == n or code[lt + 8] in " \t\r\n>"):
            i = _skip_xml_entity(code, lt, "xml")
            continue
        if lt + 1 >= n:
            return
        if code[lt + 1] == "/":
            j = lt + 2
            while j < n and (code[j].isalnum() or code[j] in "_.:-"):
                j += 1
            close_tag = code[lt + 2:j].lower()
            gt = code.find(">", j)
            i = n if gt < 0 else gt + 1
            for idx in range(len(stack) - 1, -1, -1):
                if stack[idx][0] == close_tag:
                    del stack[idx:]
                    break
            continue
        if not (code[lt + 1].isalpha() or code[lt + 1] == "_"):
            i = lt + 1
            continue
        j = lt + 1
        while j < n and (code[j].isalnum() or code[j] in "_.:-"):
            j += 1
        tag = code[lt + 1:j]
        tag_lower = tag.lower()
        k = j
        quote = None
        while k < n:
            ch = code[k]
            if quote:
                if ch == quote:
                    quote = None
            elif ch in "\"'":
                quote = ch
            elif ch == ">":
                break
            k += 1
        if k >= n:
            return
        self_closing = k > j and code[k - 1] == "/"
        attrs = {}
        for m in XML_ATTR.finditer(code[j:k]):
            raw_val = m.group(2) if m.group(2) is not None else m.group(3)
            attrs[m.group(1).lower()] = html.unescape(raw_val)
        attrs_key = tuple(sorted(attrs.items()))
        in_property_group = bool(stack) and stack[-1][0] == "propertygroup"
        if in_property_group and name_re.fullmatch(tag):
            is_default_group = (
                len(stack) == 2 and stack[0][0] == "project" and stack[1][0] == "propertygroup"
                and _is_default_definition(tag_lower, stack[1][1])
            )
            if self_closing:
                yield tag_lower, attrs_key, "", is_default_group
                i = k + 1
            else:
                close_m = re.search(r"</" + re.escape(tag) + r"\s*>", code[k + 1:], re.IGNORECASE)
                if close_m:
                    inner = re.sub(r"\s+", " ", html.unescape(code[k + 1:k + 1 + close_m.start()]).strip())
                    yield tag_lower, attrs_key, inner, is_default_group
                    i = k + 1 + close_m.end()
                else:
                    inner = re.sub(r"\s+", " ", html.unescape(code[k + 1:]).strip())
                    yield tag_lower, attrs_key, inner, is_default_group
                    return
        else:
            if not self_closing:
                stack.append((tag_lower, attrs_key))
            i = k + 1


def path_property_definitions(sides, names):
    """For each side (a {file: code}), ({file: {(name_lower, attrs, value, is_default_group)}}, {name_lower: {values}})
    of the definitions of names, and of every property a definition of one is built from on either side, transitively
    (#279): `<NopeSuiteDir>Suite/</NopeSuiteDir>` for `$(NopeTestsDir)$(NopeSuiteDir)**/*.cs`. Also returns the names.
    Both sides look for the same names, so a definition one side no longer has shows as removed."""
    builtin = {name.lower() for name in BUILTIN_PATH_PROPERTIES}
    names = set(names) - builtin
    while True:
        out, found = [], set()
        name_re = re.compile("|".join(re.escape(n) for n in sorted(names)), re.IGNORECASE) if names else None
        for codes in sides:
            definitions, values = {}, {}
            for f, code in (codes.items() if name_re else ()):
                for tag, attrs, inner, is_default_group in xml_property_definitions(code, name_re):
                    definitions.setdefault(f, set()).add((tag, attrs, inner, is_default_group))
                    values.setdefault(tag, set()).add(inner)
                    found |= _property_names(inner)
            out.append((definitions, values))
        grown = names | (found - builtin)
        if grown == names:
            return out, names
        names = grown


def _is_default_definition(name, attrs):
    """An unconditional definition, or one guarded by `'$(name)' == ''`: after it, the property has its value."""
    conds = [v for k, v in attrs if k == "condition"]
    if not conds:
        return True
    if len(conds) != 1:
        return False
    condition = re.sub(r"\s+", "", conds[0]).replace('"', "'").lower()
    return condition in ("'$({})'==''".format(name), "''=='$({})'".format(name))


def possibly_empty(definitions, names, shared_only=True):
    """The names a project can evaluate as empty (review of PR #304): those with no default definition of a value in
    a shared build file (not a project file). A project's own definition does not reach the other projects. With
    shared_only False, definitions holds the files of one project (#311), its own file among them, and every file
    counts. Only top-level unconditional <Project>/<PropertyGroup> definitions count as defaults (#332 review)."""
    defaults = {tag for f, defs in definitions.items() if not (shared_only and f.lower().endswith(".csproj"))
                for tag, attrs, inner, is_default_group in defs
                if is_default_group and inner and _is_default_definition(tag, attrs)}
    return set(names) - defaults


def expand_path_properties(entry, values, depth=0):
    """Every expansion of entry with the defined values of its properties (the assumed and built-in ones stay for
    resolve_msbuild_path). A property with no definition, or one that refers to itself, stays unexpanded, so the
    result does not resolve (fail closed)."""
    assumed = {name.lower() for name in ASSUMED_PATH_PROPERTIES + BUILTIN_PATH_PROPERTIES}
    for m in PROPERTY_REF.finditer(entry):
        name = m.group(1).lower()
        if name in assumed or name not in values or depth >= EXPANSION_DEPTH:
            continue
        out = set()
        for value in sorted(values[name]):
            replaced = re.sub(r"\$\(\s*" + re.escape(name) + r"\s*\)", lambda _, v=value: v, entry, flags=re.IGNORECASE)
            out |= expand_path_properties(replaced, values, depth + 1)
            if len(out) > EXPANSION_LIMIT:
                return {entry}
        return out
    return {entry}


def compile_scope_problems(includes, values):
    """{(owner, entry): {parts}} of the compile items whose expansion has a part outside the suite scope, or a part
    that does not resolve."""
    problems = {}
    for owner, entries in includes.items():
        for entry in entries:
            for expanded in expand_path_properties(entry, values):
                for part in expanded.split(";"):
                    part = part.strip()
                    if part and not is_in_suite_compile_scope(owner, part):
                        problems.setdefault((owner, entry), set()).add(part)
    return problems


def project_files(project, imports, paths):
    """The build files MSBuild evaluates for project, as far as Ratchet resolves them (#311): the project, the first
    Directory.Build.props and Directory.Build.targets above it (the edges watched_build_files() adds), the first
    Directory.Packages.props above it, and every file they import, transitively. An import Ratchet cannot resolve has
    no edge, so a default definition in its file does not count for the project (fail closed)."""
    lowered = {p.lower(): p for p in paths}
    queue = [project]
    for d in _ancestor_dirs(project):
        hit = lowered.get(posixpath.join(d, "directory.packages.props") if d else "directory.packages.props")
        if hit:
            queue.append(hit)
            break
    seen = set()
    while queue:
        f = queue.pop()
        if f in seen or is_ruleset_or_rsp(f):
            continue
        seen.add(f)
        queue.extend(imports.get(f, ()))
    return seen


def scope_evaluation(base, tree, shared_only=True):
    """Both sides' ({file: definitions}, {(owner, entry): parts outside the suite scope}) of the compile items of a set of
    files, and the path property names (#279). base and tree are ({file: code}, {file: compile_includes}). A property
    with no default definition (possibly_empty) also expands to the empty value."""
    (base_codes, base_includes), (tree_codes, tree_includes) = base, tree
    names = set()
    for entries in list(base_includes.values()) + list(tree_includes.values()):
        for entry in entries:
            names |= _property_names(entry)
    ((base_defs, base_values), (tree_defs, tree_values)), names = path_property_definitions(
        (base_codes, tree_codes), names)
    unexpanded = {name.lower() for name in ASSUMED_PATH_PROPERTIES + BUILTIN_PATH_PROPERTIES}
    for defs, values in ((base_defs, base_values), (tree_defs, tree_values)):
        for name in possibly_empty(defs, names - unexpanded, shared_only):
            values.setdefault(name, set()).add("")
    return ((base_defs, compile_scope_problems(base_includes, base_values)),
            (tree_defs, compile_scope_problems(tree_includes, tree_values)), names)


def path_properties_loosened(files, read_base, read_tree, closures=()):
    """The path properties of the watched compile items (#279): an added, changed or removed definition of an assumed
    one (RepoRoot, NopeTestsDir, NopeRuntimeDir), and an added, changed or removed definition that makes a compile item
    the base already had reach outside the suite scope (`<NopeSuiteDir>Suite/;$(RepoRoot)docs/kit/</NopeSuiteDir>`).
    A property no shared build file gives a default can be empty for a project that does not set it, so its expansion
    also tries the empty value: without `<NopeSuiteDir Condition="'$(NopeSuiteDir)' == ''">Suite/</NopeSuiteDir>`,
    `$(NopeTestsDir)$(NopeSuiteDir)**/*.cs` is `Assets/Tests/**/*.cs` (review of PR #304). Both sides read the same
    files (watched in the base or in the tree), so a file that only becomes watched is compared with itself.

    closures: (project, its files in the base or None when the base has no such project, its files in the tree) for each
    analyzed project (project_files). Each project is evaluated again over its own files alone, its own definitions
    counting, and compared with its own evaluation in the base (a new project with the base's evaluation over every
    watched file): a default in a file the project does not import no longer counts for it, nor does a file whose
    import it dropped (#311). Returns (flags, the path property names, lowercase)."""
    every = set(files).union(*[set(b or ()) | set(t) for _, b, t in closures])
    all_base = compile_items_of(every, read_base, "the base")
    all_tree = compile_items_of(every, read_tree, "the working tree")

    def of(side, these):
        codes, includes = side
        return ({f: codes[f] for f in these if f in codes}, {f: includes[f] for f in these if f in includes})

    base_includes = all_base[1]
    (base_defs, base_problems), (tree_defs, tree_problems), names = scope_evaluation(
        of(all_base, files), of(all_tree, files))
    flags = []
    assumed = {name.lower() for name in ASSUMED_PATH_PROPERTIES}
    changed = []
    for f in sorted(set(base_defs) | set(tree_defs)):
        old, new = base_defs.get(f, set()), tree_defs.get(f, set())
        for tag, attrs, inner, _ in sorted(new - old):
            changed.append((f, tag))
            if tag in assumed:
                flags.append("{}: `<{}>` was added or changed to `{}` (Ratchet takes this path property as known when it "
                             "checks the suite scope of compile items)".format(f, tag, inner))
        kept = {(tag, attrs) for tag, attrs, _, _ in new}
        for tag, attrs, inner, _ in sorted(old - new):
            if (tag, attrs) in kept:
                continue  # changed in place: the new value is above
            changed.append((f, tag))
            if tag in assumed:
                flags.append("{}: `<{}>{}</{}>` was removed (Ratchet takes this path property as known when it checks "
                             "the suite scope of compile items)".format(f, tag, inner, tag))
    flagged = set()
    if changed:
        described = ", ".join("{} in {}".format(tag, f) for f, tag in dict.fromkeys(changed))
        for (owner, entry), parts in sorted(tree_problems.items()):
            if entry not in base_includes.get(owner, set()):
                continue  # a new compile item is analyzer_loosened()'s to flag
            for part in sorted(parts - base_problems.get((owner, entry), set())):
                flagged.add((owner, entry, part))
                flags.append("{}: `{}` now compiles `{}`, outside the suite scope or unresolved, after a path property "
                             "was added, changed or removed ({}); it can compile code outside Gate 7's suppression "
                             "scope".format(owner, entry, part, described))
    reached = {}
    for project, base_files, tree_files in closures:
        (_, project_base), (_, project_tree), more = scope_evaluation(
            of(all_base, base_files or ()), of(all_tree, tree_files), shared_only=False)
        names |= more
        if base_files is None:
            project_base = base_problems
        for (owner, entry), parts in project_tree.items():
            if entry not in base_includes.get(owner, set()):
                continue  # a new compile item is analyzer_loosened()'s to flag
            for part in parts - project_base.get((owner, entry), set()):
                if (owner, entry, part) not in flagged:
                    reached.setdefault((owner, entry, part), set()).add(project)
    for (owner, entry, part), projects in sorted(reached.items()):
        flags.append("{}: `{}` now compiles `{}` for {}, outside the suite scope or unresolved, when its path "
                     "properties are evaluated over the files that project imports (a default in a file it does not "
                     "import does not count, #311); it can compile code outside Gate 7's suppression scope".format(
                         owner, entry, part, ", ".join(sorted(projects))))
    return flags, names


def package_items(code):
    """(risky, banned): the package items that remove or select by an expression, and those that name the banned-API
    analyzer; each a set of (tag, attrs_tuple, metadata) (#279). metadata is the item's child elements, spaces
    collapsed: `<ExcludeAssets>analyzers</ExcludeAssets>` inside the item sets what the attribute sets, so an edit of a
    child element changes the item as an edit of its attribute does (#311)."""
    risky, banned = set(), set()
    for tag, attrs_key, metadata in xml_property_elements(code, PACKAGE_ITEM_RE):
        attrs = dict(attrs_key)
        key = (tag, attrs_key, metadata)
        if "remove" in attrs or any(ITEM_EXPRESSION_RE.search(attrs.get(a) or "") for a in ("include", "update")):
            risky.add(key)
        if any(BANNED_PACKAGE in (attrs.get(a) or "").lower() for a in ("include", "update", "remove")):
            banned.add(key)
    return risky, banned


def describe_item(tag, attrs_key, metadata):
    return "<{} {}>{}".format(tag, " ".join('{}="{}"'.format(k, v) for k, v in attrs_key), metadata)


def lock_entries(text_, where):
    """({framework: entry_json}, frameworks) of the banned-API analyzer in a packages.lock.json; fails closed."""
    data = parse_json(text_, where, strict=True)
    deps = data.get("dependencies") if isinstance(data, dict) else None
    if not isinstance(deps, dict):
        raise CannotRead("{} has no \"dependencies\" object (not a NuGet lock file)".format(where))
    out = {}
    for framework, packages in deps.items():
        if not isinstance(packages, dict):
            raise CannotRead("{}: dependencies.{} is not an object".format(where, framework))
        for name, entry in packages.items():
            if name.lower() == BANNED_PACKAGE:
                out[framework] = json.dumps(entry, sort_keys=True)
    return out, set(deps)


def lock_loosened(path, old, new):
    """An analyzed project's packages.lock.json (#279): CI restores in locked mode, so a route that drops the banned-API
    analyzer has to drop it here too. Flags the file deleted, the analyzer's entry removed from a framework that stays
    (or from every framework) or changed, and a framework added without it (review of PR #304; a runtime-specific
    section such as net9.0/linux-x64 lists only runtime packages)."""
    if old is None:
        return []
    old_entries, old_frameworks = lock_entries(old, "the base's " + path)
    if not old_entries:
        return []
    if new is None:
        return ["{}: was deleted (it pins Microsoft.CodeAnalysis.BannedApiAnalyzers for the locked restore)".format(path)]
    new_entries, new_frameworks = lock_entries(new, path)
    flags = []
    for framework, entry in sorted(old_entries.items()):
        if framework not in new_entries:
            if framework in new_frameworks or not new_entries:
                flags.append("{}: Microsoft.CodeAnalysis.BannedApiAnalyzers is no longer locked for {}".format(
                    path, framework))
        elif new_entries[framework] != entry:
            flags.append("{}: the lock entry of Microsoft.CodeAnalysis.BannedApiAnalyzers changed for {}: {} before, {} "
                         "now".format(path, framework, entry, new_entries[framework]))
    for framework in sorted(new_frameworks - old_frameworks - set(new_entries)):
        if "/" not in framework:
            flags.append("{}: {} was added without Microsoft.CodeAnalysis.BannedApiAnalyzers".format(path, framework))
    return flags


def project_locks_loosened(proj, paths, read_base, read_tree):
    """The lock files of an analyzed project (#279): packages.lock.json, and any packages.<name>.lock.json next to it,
    which NuGet takes in its place (review of PR #304). Each lock file of the tree is compared with its base, and one
    that is new, or that stays when another goes, also with every lock file the base had (NuGet may have used any).
    packages.lock.json deleted is flagged even when another lock file stays."""
    d = posixpath.dirname(proj)
    generic = posixpath.join(d, LOCK_FILE) if d else LOCK_FILE
    named = sorted(p for p in paths if posixpath.dirname(p) == d
                   and PROJECT_LOCK_FILE.fullmatch(posixpath.basename(p).lower()))
    candidates = [generic] + named
    in_base = [p for p in candidates if read_base(p) is not None]
    in_tree = [p for p in candidates if read_tree(p) is not None]
    gone = [p for p in in_base if p not in in_tree]
    flags = []

    def add(more):
        flags.extend(flag for flag in more if flag not in flags)

    for p in gone:
        if p == generic or not in_tree:  # packages.lock.json deleted stays a flag: NuGet may not take another file
            add(lock_loosened(p, read_base(p), None))
    for t in in_tree:
        for b in dict.fromkeys(([t] if t in in_base else in_base) + gone):
            add(lock_loosened(t, read_base(b), read_tree(t)))
    return flags


def nuget_folders(text_, where):
    """The package folders a NuGet.config sets (review of PR #304): the globalPackagesFolder key and the
    fallbackPackageFolders section, each as (kind, value)."""
    code = strip_xml_comments(text_, where)
    out = set()
    for tag, attrs in xml_start_tags(code):
        if tag == "add" and (attrs.get("key") or "").strip().lower() == "globalpackagesfolder":
            out.add(("globalPackagesFolder", attrs.get("value") or ""))
    for _, _, inner in xml_property_elements(code, re.compile("fallbackPackageFolders", re.IGNORECASE)):
        out.add(("fallbackPackageFolders", inner))
    return out


def nuget_config_files(paths, projects):
    """The tracked NuGet.config files (any case) in the directory of an analyzed project or above it: NuGet reads every
    one of them for the project's restore."""
    lowered = {p.lower(): p for p in paths}
    out = set()
    for proj in projects:
        for anc in _ancestor_dirs(proj):
            hit = lowered.get((posixpath.join(anc, NUGET_CONFIG) if anc else NUGET_CONFIG).lower())
            if hit:
                out.add(hit)
    return out


def implicit_import_files(paths, projects):
    """Files MSBuild imports without an <Import> that the watched set does not cover (#279), for the analyzed projects:
    anything under the project's obj/ ($(MSBuildProjectExtensionsPath)$(MSBuildProjectFile).*.props/.targets and
    NuGet's generated imports), the project's .user file ($(MSBuildProjectFullPath).user), and for every solution
    (*.sln, *.slnx) its Directory.Solution.{props,targets} up the tree and before./after.<solution>.targets."""
    lowered = {p.lower(): p for p in paths}
    out = set()
    for proj in projects:
        d = posixpath.dirname(proj)
        obj = (posixpath.join(d, "obj") + "/").lower() if d else "obj/"
        out |= {p for low, p in lowered.items() if low.startswith(obj)}
        user = lowered.get((proj + ".user").lower())
        if user:
            out.add(user)
    for sln in (p for p in paths if p.lower().endswith((".sln", ".slnx"))):
        d = posixpath.dirname(sln)
        name = posixpath.basename(sln)
        for low in ("before.{}.targets".format(name), "after.{}.targets".format(name)):
            hit = lowered.get(posixpath.join(d, low).lower() if d else low.lower())
            if hit:
                out.add(hit)
        for anc in _ancestor_dirs(sln):
            for low in ("directory.solution.props", "directory.solution.targets"):
                hit = lowered.get((posixpath.join(anc, low) if anc else low).lower())
                if hit:
                    out.add(hit)
    return out


def watched_build_files(paths, reader, where, require_non_empty, seed_projects=(), extra_roots=()):
    """Derives the MSBuild and ruleset/rsp files that can affect projects running BannedApiAnalyzers (#161).

    Returns (watched_msbuild, watched_ruleset_rsp, analyzed_projects, imports), imports being {file: files it imports}
    over every build file of paths (project_files() follows it, #311). Fails closed (CannotRead) when
    require_non_empty is True and no .csproj references BannedApiAnalyzers or BannedSymbols.txt."""
    path_map = {p.lower(): p for p in paths}

    def lookup(rel):
        return path_map.get(rel.lower()) if rel else None

    queue = [p for p in sorted(paths) if is_msbuild(p)] + [p for p in sorted(extra_roots) if p in paths]
    visited = set()
    imports = {}
    reverse_imports = {}
    seeds = set()

    def add_edge(src, dst):
        imports.setdefault(src, set()).add(dst)
        reverse_imports.setdefault(dst, set()).add(src)

    while queue:
        f = queue.pop(0)
        if f in visited:
            continue
        visited.add(f)
        txt = reader(f)
        if txt is None:
            continue
        code = strip_xml_comments(txt, "{}:{}".format(where, f))
        for tag, attrs in xml_start_tags(code):
            if tag == "packagereference":
                inc = (attrs.get("include") or attrs.get("update") or "").lower()
                if "microsoft.codeanalysis.bannedapianalyzers" in inc:
                    seeds.add(f)
            elif tag == "additionalfiles":
                inc = (attrs.get("include") or attrs.get("update") or "").lower()
                if "bannedsymbols.txt" in inc:
                    seeds.add(f)
            elif tag == "import":
                for raw in (attrs.get("project") or "").split(";"):
                    target = lookup(resolve_msbuild_path(f, raw, paths))
                    if target:
                        add_edge(f, target)
                        if target not in visited and not is_ruleset_or_rsp(target):
                            queue.append(target)
        # Treat path-valued import-redirecting properties (e.g. CustomAfterMicrosoftCommonTargets) as import edges too.
        for _, _, val in xml_property_elements(code, IMPORT_REDIRECT_RE):
            for raw in val.split(";"):
                target = lookup(resolve_msbuild_path(f, raw, paths))
                if target:
                    add_edge(f, target)
                    if target not in visited and not is_ruleset_or_rsp(target):
                        queue.append(target)

    # Implicit MSBuild auto-imports (first ancestor Directory.Build.{props,targets} for each .csproj).
    for csproj in sorted(p for p in paths if p.lower().endswith(".csproj")):
        for implicit in ("directory.build.props", "directory.build.targets"):
            for d in _ancestor_dirs(csproj):
                cand = lookup(posixpath.join(d, implicit) if d else implicit)
                if cand:
                    add_edge(csproj, cand)
                    break

    # Reverse-BFS from seed files to find every .csproj that runs the banned-API analyzer.
    rev_seen = set(seeds)
    rev_q = list(seeds)
    while rev_q:
        cur = rev_q.pop(0)
        for importer in reverse_imports.get(cur, ()):
            if importer not in rev_seen:
                rev_seen.add(importer)
                rev_q.append(importer)
    analyzed_projects = {f for f in rev_seen if f.lower().endswith(".csproj")}
    if require_non_empty and not analyzed_projects:
        raise CannotRead("{}: {} exists but no .csproj imports BannedApiAnalyzers or BannedSymbols.txt; "
                         "refusing to watch zero build files".format(where, BANNED))

    # Forward-BFS from analyzed projects, seeds and ancestor Directory.Build.* / Directory.Packages.props files.
    watched_msbuild = set()
    watched_ruleset_rsp = set()
    fwd_q = list(analyzed_projects | seeds | {p for p in seed_projects if p in paths}
                 | {p for p in extra_roots if p in paths})
    for csproj in analyzed_projects | set(seed_projects):
        for d in _ancestor_dirs(csproj):
            for name in AUTO_IMPORT_BUILD_FILES:
                cand = lookup(posixpath.join(d, name) if d else name)
                if cand:
                    fwd_q.append(cand)
            for name in AUTO_IMPORT_RSP_FILES:
                cand = lookup(posixpath.join(d, name) if d else name)
                if cand:
                    watched_ruleset_rsp.add(cand)
    while fwd_q:
        cur = fwd_q.pop(0)
        if cur in watched_msbuild:
            continue
        watched_msbuild.add(cur)
        for dst in imports.get(cur, ()):
            if is_ruleset_or_rsp(dst):
                watched_ruleset_rsp.add(dst)
            elif dst not in watched_msbuild:
                fwd_q.append(dst)

    # Watch every .ruleset / .rsp outside AnalyzerProbe and docs (matching Gate 7's scope).
    for p in paths:
        if is_ruleset_or_rsp(p) and not p.startswith(RULESET_RSP_EXEMPT_PREFIXES):
            watched_ruleset_rsp.add(p)

    return watched_msbuild, watched_ruleset_rsp, analyzed_projects, imports


def xml_element_structure(code):
    """Returns (structural_tags, keyword_chains) for comment-stripped MSBuild XML (#161 / #255 delta 2 B1).

    structural_tags: set of (tag_lower, attrs_tuple) for every MSBUILD_STRUCTURAL_SET element.
    keyword_chains: {normalized_open_tag: set of 'a/b/c' ancestor chains} for elements matching MSBUILD_REMOVED."""
    structural = set()
    chains = {}
    stack = []
    i, n = 0, len(code)
    while i < n:
        lt = code.find("<", i)
        if lt < 0:
            break
        if code.startswith("<![CDATA[", lt):
            end = code.find("]]>", lt + 9)
            i = n if end < 0 else end + 3
            continue
        if code.startswith("<?", lt):
            end = code.find("?>", lt + 2)
            i = n if end < 0 else end + 2
            continue
        if code[lt:lt + 9].upper() == "<!DOCTYPE" and (lt + 9 == n or code[lt + 9] in " \t\r\n[>"):
            i = _skip_xml_doctype(code, lt, "xml")
            continue
        if code[lt:lt + 8].upper() == "<!ENTITY" and (lt + 8 == n or code[lt + 8] in " \t\r\n>"):
            i = _skip_xml_entity(code, lt, "xml")
            continue
        if lt + 1 >= n:
            break
        if code[lt + 1] == "/":
            j = lt + 2
            while j < n and (code[j].isalnum() or code[j] in "_.:-"):
                j += 1
            close_tag = code[lt + 2:j].lower()
            gt = code.find(">", j)
            i = n if gt < 0 else gt + 1
            for idx in range(len(stack) - 1, -1, -1):
                if stack[idx] == close_tag:
                    del stack[idx:]
                    break
            continue
        if not (code[lt + 1].isalpha() or code[lt + 1] == "_"):
            i = lt + 1
            continue
        j = lt + 1
        while j < n and (code[j].isalnum() or code[j] in "_.:-"):
            j += 1
        tag = code[lt + 1:j].lower()
        k = j
        quote = None
        while k < n:
            ch = code[k]
            if quote:
                if ch == quote:
                    quote = None
            elif ch in "\"'":
                quote = ch
            elif ch == ">":
                break
            k += 1
        if k >= n:
            break
        self_closing = k > j and code[k - 1] == "/"
        snippet = re.sub(r"\s+", " ", _unescape_tag_attr_values(code[lt:k + 1]).strip())
        if tag in MSBUILD_STRUCTURAL_SET:
            attrs = {}
            for m in XML_ATTR.finditer(code[j:k]):
                raw_val = m.group(2) if m.group(2) is not None else m.group(3)
                attrs[m.group(1).lower()] = html.unescape(raw_val)
            structural.add((tag, tuple(sorted(attrs.items()))))
        if MSBUILD_REMOVED.search(snippet):
            chains.setdefault(snippet, set()).add("/".join(stack + [tag]))
        if not self_closing:
            stack.append(tag)
        i = k + 1
    return structural, chains


def msbuild_lines(text_, where="build file"):
    """Returns (raw_lines, decoded_lines, raw_code) for an MSBuild/ruleset XML file.

    raw_code has only XML comments stripped (never html-unescaped) so XML structure parsers see the exact same
    elements as MSBuild; decoded_lines unescapes only text-node character data and quoted attribute values for
    keyword matching (#161 / #255 delta 3 B1)."""
    raw_code = strip_xml_comments(text_, where)
    decoded_code = unescape_xml_data(raw_code)
    raw_lines = {re.sub(r"\s+", " ", line.strip()) for line in raw_code.splitlines() if line.strip()}
    decoded_lines = {re.sub(r"\s+", " ", line.strip()) for line in decoded_code.splitlines() if line.strip()}
    return raw_lines, decoded_lines, raw_code


def rsp_lines(text_):
    out = set()
    for line in text_.splitlines():
        s = line.strip()
        if s and not s.startswith("#"):
            out.add(re.sub(r"\s+", " ", s))
    return out


def analyzer_loosened(path, old, new):
    if is_config(path):
        then, now = config_switches(old or ""), config_switches(new or "")
        if then == now:
            return []
        return ["{}: the switches of the banned-API analyzer (RS0030) changed: {} before, {} now".format(
            path, [line for _, line in then] or "none", [line for _, line in now] or "none")]
    if is_ruleset_or_rsp(path):
        if new is None:
            return []  # deleting a .ruleset or .rsp file cannot turn RS0030 off
        flags = []
        if path.lower().endswith(".ruleset"):
            _, then, _ = msbuild_lines(old or "", "the base's " + path)
            _, now, new_code = msbuild_lines(new, path)
            if XML_DTD_RE.search(new_code):
                flags.append("{}: contains <!DOCTYPE or <!ENTITY (XML DTDs and entities can hide or rewrite "
                             "ruleset entries)".format(path))
        else:
            then, now = rsp_lines(old or ""), rsp_lines(new)
        added = sorted(now - then)
        flags += ["{}: `{}` was added (a {} file can switch the banned-API analyzer RS0030 off)".format(
            path, line, os.path.splitext(path)[1].lower()) for line in added]
        return flags
    old_raw, then, old_code = msbuild_lines(old or "", "the base's " + path)
    new_raw, now, new_code = msbuild_lines(new or "", path)
    flags = []
    if new is not None and XML_DTD_RE.search(new_code):
        flags.append("{}: contains <!DOCTYPE or <!ENTITY (XML DTDs and entities can hide or rewrite MSBuild "
                     "settings)".format(path))
    flags += ["{}: `{}` was removed (the banned-API analyzer, its list or warnings as errors)".format(path, line)
              for line in sorted(then - now) if MSBUILD_REMOVED.search(line)]
    redirect_flagged_tags = set()
    structural_flagged_tags = set()
    for line in sorted(new_raw - old_raw):
        if MSBUILD_STRUCTURAL_RE.search(line):
            flags.append("{}: `{}` was added or changed (structural MSBuild wrapper can defer, skip, or gate "
                         "analyzer evaluation)".format(path, line))
            for sm in MSBUILD_STRUCTURAL_RE.finditer(line):
                structural_flagged_tags.add(sm.group(0).lstrip("< /").lower())
    for line in sorted(now - then):
        m = IMPORT_REDIRECT_RE.search(line)
        if m:
            flags.append("{}: `{}` was added or changed (import-redirecting MSBuild property can load unwatched "
                         "build files or skip analyzer imports)".format(path, line))
            redirect_flagged_tags.add(m.group(0).lower())
        elif MSBUILD_ADDED.search(line):
            flags.append("{}: `{}` was added (it can switch the banned-API analyzer off)".format(path, line))
    # Also catch multi-line value/attribute edits to an existing import-redirecting property where only its inner
    # text changed (so the property name was not on the diffed line).
    old_redirects = set(xml_property_elements(old_code, IMPORT_REDIRECT_RE))
    new_redirects = set(xml_property_elements(new_code, IMPORT_REDIRECT_RE))
    for tag, attrs_key, inner in sorted(new_redirects - old_redirects):
        if tag not in redirect_flagged_tags:
            flags.append("{}: `<{}>` was added or changed to `{}` (import-redirecting MSBuild property can load "
                         "unwatched build files or skip analyzer imports)".format(path, tag, inner))
    # Also catch multi-line edits to structural wrapper elements and any keyword element whose ancestor chain changed.
    old_structural, old_chains = xml_element_structure(old_code)
    new_structural, new_chains = xml_element_structure(new_code)
    for tag, attrs_key in sorted(new_structural - old_structural):
        if tag not in structural_flagged_tags:
            attrs_desc = " ".join('{}="{}"'.format(k, v) for k, v in attrs_key)
            flags.append("{}: `<{}{}>` was added or changed (structural MSBuild wrapper can defer, skip, or gate "
                         "analyzer evaluation)".format(path, tag, (" " + attrs_desc) if attrs_desc else ""))
    for elem in sorted(set(old_chains) & set(new_chains)):
        moved_from = sorted(old_chains[elem] - new_chains[elem])
        if moved_from:
            flags.append("{}: `{}` moved from `{}` to `{}` (XML ancestor chain changed, which can prevent MSBuild "
                         "from evaluating it)".format(path, elem, ", ".join(moved_from), ", ".join(sorted(new_chains[elem]))))
    for entry in sorted(compile_includes(new_code) - compile_includes(old_code)):
        if not is_in_suite_compile_scope(path, entry):
            flags.append("{}: `<Compile Include=\"{}\">` was added outside the suite scope "
                         "(it can compile code outside Gate 7's suppression scope)".format(path, entry))
    old_risky, old_banned = package_items(old_code)
    new_risky, new_banned = package_items(new_code)
    for item in sorted(new_risky - old_risky):
        flags.append("{}: `{}` was added or changed (a package item that removes, or selects by a wildcard or an "
                     "item, property or metadata expression, can drop the banned-API analyzer without naming it)".format(
                         path, describe_item(*item)))
    # A changed attribute on a line of its own (IncludeAssets, ExcludeAssets, PrivateAssets), or a changed child element
    # of the item (#311), leaves the line that names the analyzer as it was; a removed or rewritten line that names it
    # is flagged above already.
    if not any(BANNED_PACKAGE in line.lower() for line in then - now):
        for item in sorted(old_banned - new_banned):
            flags.append("{}: `{}` was changed or removed (the banned-API analyzer's package item)".format(
                path, describe_item(*item)))
    old_lock = set(xml_property_elements(old_code, LOCK_PROPERTIES_RE))
    for tag, attrs_key, inner in sorted(set(xml_property_elements(new_code, LOCK_PROPERTIES_RE)) - old_lock):
        if attrs_key or inner.strip().lower() != "true":
            flags.append("{}: `<{}>` was added or changed to `{}`{} (the locked restore pins the banned-API analyzer)"
                         .format(path, tag, inner, " with a condition" if attrs_key else ""))
    old_restore = set(xml_property_elements(old_code, RESTORE_REDIRECT_RE))
    for tag, attrs_key, inner in sorted(set(xml_property_elements(new_code, RESTORE_REDIRECT_RE)) - old_restore):
        if attrs_key or tag != "restoreforceevaluate" or inner.strip().lower() != "false":
            flags.append("{}: `<{}>` was added or changed to `{}`{} (it re-resolves in place of the locked restore, or "
                         "takes packages or NuGet settings from another folder, which can drop the banned-API "
                         "analyzer)".format(path, tag, inner, " with a condition" if attrs_key else ""))
    if not flags and old is None and new is not None and os.path.basename(path).lower() in AUTO_IMPORT_BUILD_FILES:
        flags.append("{}: new auto-imported build file on an analyzed project's path can shadow parent "
                     "analyzer settings".format(path))
    return flags


def package_files_added(base_paths, tree_paths):
    """A NuGet package file added to the repository (#311): the workflows point NUGET_PACKAGES at a folder of the checkout
    (${{ github.workspace }}/.nuget/packages), and the locked restore takes a package folder whose hash marker
    (.nupkg.metadata, or .nupkg.sha512 for older NuGet) matches the lock file as the package, its DLLs there or not.
    Also flags any path segment (folder or symlink) named after the analyzer and any file under .nuget/ (#332 review)."""
    return ["{}: was added (a NuGet package file in the repository: a restore into a package folder of the checkout "
            "takes it as the package, which can leave out the banned-API analyzer's DLLs)".format(p)
            for p in sorted(tree_paths - base_paths)
            if NUGET_PACKAGE_FILE.search(p) or BANNED_PACKAGE in p.lower().split("/") or p.lower().startswith(".nuget/")]


def is_workflow(path):
    """A GitHub Actions workflow or composite action, which can hand properties and switches to MSBuild (#311)."""
    low = path.lower()
    if low.startswith(".github/workflows/"):
        return low.endswith((".yml", ".yaml"))
    return low.startswith(".github/actions/") and posixpath.basename(low) in ("action.yml", "action.yaml")


def workflow_switches(path_names):
    """The pattern of the path properties of the watched compile items (and the assumed ones), as a workflow names them:
    `-p:NopeTestsDir=...` or an environment variable of that name overrides their definitions (#311)."""
    names = sorted({n.lower() for n in path_names} | {n.lower() for n in ASSUMED_PATH_PROPERTIES})
    return re.compile(r"\b(?:" + "|".join(re.escape(n) for n in names) + r")\b", re.IGNORECASE)


def _decode_yaml_double_quoted(inner):
    """Decodes YAML 1.2 double-quoted escapes (\\xHH, \\uHHHH, \\UHHHHHHHH, \\<newline> folding, etc.)."""
    out = []
    i, n = 0, len(inner)
    while i < n:
        ch = inner[i]
        if ch == "\\" and i + 1 < n:
            nxt = inner[i + 1]
            if nxt in "\r\n":
                i += 2
                if nxt == "\r" and i < n and inner[i] == "\n":
                    i += 1
                while i < n and inner[i] in " \t":
                    i += 1
                continue
            if nxt in YAML_ESCAPES:
                out.append(YAML_ESCAPES[nxt])
                i += 2
                continue
            hex_len = {"x": 2, "u": 4, "U": 8}.get(nxt)
            if hex_len and i + 2 + hex_len <= n:
                chunk = inner[i + 2:i + 2 + hex_len]
                if all(c in "0123456789abcdefABCDEF" for c in chunk):
                    code = int(chunk, 16)
                    if code <= 0x10FFFF:
                        out.append(chr(code))
                        i += 2 + hex_len
                        continue
            out.append(ch)
            i += 1
        elif ch in "\r\n":
            out.append(" ")
            i += 1
            if ch == "\r" and i < n and inner[i] == "\n":
                i += 1
            while i < n and inner[i] in " \t":
                i += 1
        else:
            out.append(ch)
            i += 1
    return "".join(out)


def _decode_yaml_quoted_scalars(line):
    """Decodes complete double-quoted YAML escapes and single-quoted '' on a non-block YAML line, stopping at an
    unquoted YAML comment (# preceded by whitespace or at start of line)."""
    out = []
    i, n = 0, len(line)
    while i < n:
        ch = line[i]
        if ch == "#" and (i == 0 or line[i - 1] in " \t"):
            out.append(line[i:])
            break
        if ch == '"' and (i == 0 or line[i - 1] in " \t:,-[{"):
            j = i + 1
            closed = False
            while j < n:
                if line[j] == "\\" and j + 1 < n:
                    j += 2
                elif line[j] == '"':
                    closed = True
                    break
                else:
                    j += 1
            if closed:
                out.append('"' + _decode_yaml_double_quoted(line[i + 1:j]) + '"')
                i = j + 1
                continue
        elif ch == "'" and (i == 0 or line[i - 1] in " \t:,-[{"):
            j = i + 1
            closed = False
            while j < n:
                if line[j] == "'":
                    if j + 1 < n and line[j + 1] == "'":
                        j += 2
                    else:
                        closed = True
                        break
                else:
                    j += 1
            if closed:
                out.append("'" + line[i + 1:j].replace("''", "'") + "'")
                i = j + 1
                continue
        out.append(ch)
        i += 1
    return "".join(out)


def _advance_shell_quote(line, quote):
    """Updates an open single/double shell quote state across one line of a run: block scalar."""
    i, n = 0, len(line)
    while i < n:
        ch = line[i]
        if quote is None:
            if ch == "#" and (i == 0 or line[i - 1] in " \t;&|("):
                break
            if ch == "\\" and i + 1 < n:
                i += 2
                continue
            if ch in "\"'":
                quote = ch
            i += 1
        elif quote == '"':
            if ch == "\\" and i + 1 < n:
                i += 2
                continue
            if ch == '"':
                quote = None
            i += 1
        else:
            if ch == "'":
                quote = None
            i += 1
    return quote


def _is_shell_continuation(stripped):
    """Whether a shell line continues on the next line via a trailing unescaped backslash or an odd PowerShell
    backtick (even backticks such as ``x=`cmd` `` are bash command substitutions, not PowerShell continuations)."""
    if stripped.endswith("\\"):
        bs = len(stripped) - len(stripped.rstrip("\\"))
        return bs % 2 == 1
    return stripped.endswith("`") and stripped.count("`") % 2 == 1


def _yaml_line_state(text_, flow_stack=(), can_start_scalar=True):
    """(flow_stack, can_start_scalar, open_quote, ambiguous, trailing) after YAML text that starts with open flow
    delimiters `flow_stack` (#335):
      - flow_stack: tuple of open `'{'` / `'['` delimiters left unclosed at the end;
      - can_start_scalar: whether the next line inside an open flow collection may start a quoted scalar or node
        property (False when the line ended inside a plain scalar, so `[a\\n  'b]` does not open a fake quote);
      - open_quote: `'"'` or `"'"` if a quoted scalar is left open at the end, else None;
      - ambiguous: whether a flow collection has mismatched delimiters, is used as a block mapping key (`[a]: ...`),
        or holds a plain-scalar `:` / `?` immediately before a quote or node property (`[a:"b]"]`) that YAML 1.1 and
        1.2 parsers split differently;
      - trailing: whether a multiline quoted scalar or multiline flow collection closed on a line that still carries
        non-comment content after its closing delimiter (e.g. `"a\\nb": ...` or `b]: |`).

    A quoted scalar or a flow collection starts only where YAML starts a node: at the start of a line or after `- ` /
    `? ` there, after a block key's `: `, after an anchor or a tag, and inside a flow collection after `[`, `{`, `,`,
    `?` or `:` (including JSON-style `:` immediately after a quoted scalar or inner flow collection on the same line,
    such as `{"os":"ubuntu-latest"}`, which YAML 1.1 and YAML 1.2 both read as a mapping separator). Never inside a
    plain scalar: `name: Restore,'x`, `run: echo a:'b` and `if: ${{ x }}` open nothing."""
    stack = list(flow_stack) if not isinstance(flow_stack, int) else ["["] * flow_stack
    started_in_flow = bool(stack)
    i, n = 0, len(text_)
    expect_node = True
    seen_colon = False
    just_closed_json = False
    ambiguous = False
    trailing = False

    def end_of_quote(pos, q):
        pos += 1
        while pos < n:
            if q == '"' and text_[pos] == "\\" and pos + 1 < n:
                pos += 2
            elif q == "'" and text_[pos] == "'" and pos + 1 < n and text_[pos + 1] == "'":
                pos += 2
            elif text_[pos] == q:
                return pos + 1
            else:
                pos += 1
        return None

    def has_trailing_non_comment(pos):
        k = pos
        while k < n and text_[k] in " \t":
            k += 1
        if k >= n or text_[k] in "\r\n":
            return False
        if text_[k] == "#" and k > pos:
            return False
        return True

    while i < n:
        ch = text_[i]
        if not stack:
            if ch in "\r\n":
                expect_node = True
                seen_colon = False
                i += 1
                continue
            if ch in " \t":
                i += 1
                continue
            if ch == "#" and (i == 0 or text_[i - 1] in " \t\r\n"):
                nl = text_.find("\n", i)
                i = n if nl < 0 else nl + 1
                expect_node = True
                seen_colon = False
                continue
            if not expect_node:
                nl = text_.find("\n", i)
                i = n if nl < 0 else nl + 1
                expect_node = True
                seen_colon = False
                continue
            if not seen_colon and ch in "-?" and (i + 1 == n or text_[i + 1] in " \t\r\n"):
                i += 1
                continue
            if ch in "&!":
                while i < n and text_[i] not in " \t\r\n":
                    i += 1
                continue
            if ch in "{[":
                stack.append(ch)
                can_start_scalar = True
                just_closed_json = False
                i += 1
                continue
            if ch in "\"'":
                end = end_of_quote(i, ch)
                if end is None:
                    return tuple(stack), can_start_scalar, ch, ambiguous, trailing
                spanned_lines = ("\n" in text_[i:end] or "\r" in text_[i:end])
                i = end
                if spanned_lines:
                    if has_trailing_non_comment(i):
                        trailing = True
                    expect_node = False
                    continue
                if not seen_colon:
                    k = i
                    while k < n and text_[k] in " \t":
                        k += 1
                    if k < n and text_[k] == ":" and (k + 1 == n or text_[k + 1] in " \t\r\n"):
                        i = k + 1
                        seen_colon = True
                        expect_node = True
                        continue
                expect_node = False
                continue
            if not seen_colon:
                j = i
                colon = -1
                while j < n and text_[j] not in "\r\n":
                    if text_[j] == "#" and j > i and text_[j - 1] in " \t":
                        break
                    if text_[j] == ":" and (j + 1 == n or text_[j + 1] in " \t\r\n"):
                        colon = j
                        break
                    j += 1
                if colon >= 0:
                    i = colon + 1
                    seen_colon = True
                    expect_node = True
                    continue
            expect_node = False
            i += 1
        else:
            if ch == "#" and (i == 0 or text_[i - 1] in " \t\r\n"):
                nl = text_.find("\n", i)
                i = n if nl < 0 else nl + 1
                just_closed_json = False
                continue
            if ch in "\r\n":
                just_closed_json = False
                i += 1
                continue
            if ch in " \t":
                i += 1
                continue
            if can_start_scalar and ch in "\"'":
                end = end_of_quote(i, ch)
                if end is None:
                    return tuple(stack), can_start_scalar, ch, ambiguous, trailing
                i = end
                can_start_scalar = False
                just_closed_json = True
                continue
            if can_start_scalar and ch in "&!":
                while i < n and text_[i] not in " \t\r\n,[]{}":
                    i += 1
                just_closed_json = False
                continue
            if ch in "{[":
                stack.append(ch)
                can_start_scalar = True
                just_closed_json = False
                i += 1
                continue
            if ch in "}]":
                expected = "{" if ch == "}" else "["
                if stack[-1] != expected:
                    ambiguous = True
                    stack.clear()
                    i += 1
                    expect_node = False
                    continue
                stack.pop()
                can_start_scalar = False
                just_closed_json = True
                i += 1
                if not stack:
                    k = i
                    while k < n and text_[k] in " \t":
                        k += 1
                    if (not started_in_flow and not seen_colon and k < n and text_[k] == ":"
                            and (k + 1 == n or text_[k + 1] in " \t\r\n")):
                        ambiguous = True
                        i = k + 1
                        seen_colon = True
                        expect_node = True
                    else:
                        if (started_in_flow or "\n" in text_[:i] or "\r" in text_[:i]) and has_trailing_non_comment(i):
                            trailing = True
                        expect_node = False
                continue
            if ch == ":":
                if i + 1 == n or text_[i + 1] in " \t\r\n,[]{}":
                    can_start_scalar = True
                elif just_closed_json:
                    can_start_scalar = True
                elif text_[i + 1] in "\"'&!":
                    ambiguous = True
                    can_start_scalar = True
                else:
                    can_start_scalar = False
                just_closed_json = False
                i += 1
                continue
            if ch == "?":
                if i + 1 == n or text_[i + 1] in " \t\r\n,[]{}":
                    can_start_scalar = True
                elif text_[i + 1] in "\"'&!":
                    ambiguous = True
                    can_start_scalar = True
                else:
                    can_start_scalar = False
                just_closed_json = False
                i += 1
                continue
            if ch == ",":
                can_start_scalar = True
                just_closed_json = False
                i += 1
                continue
            can_start_scalar = False
            just_closed_json = False
            i += 1
    return tuple(stack), can_start_scalar, None, ambiguous, trailing


def _advance_yaml_flow(text_, flow_depth):
    """The flow-collection nesting depth after YAML text that starts at flow_depth (#335; see _yaml_line_state)."""
    return len(_yaml_line_state(text_, flow_depth)[0])


def _unclosed_yaml_quote(text_, flow_depth=0):
    """'"' or "'" when YAML text that starts at flow_depth leaves a quoted scalar open at its end, else None (#335; see
    _yaml_line_state: a quote opens only where YAML starts a node, so `Don't`, `a,'b` and `a:'b` open nothing)."""
    return _yaml_line_state(text_, flow_depth)[2]


def _parse_yaml_line(raw_line):
    """Parses block-level YAML structure on one non-empty, non-comment line outside block scalars, multiline quotes
    and flow collections (#335).

    Returns (indent, dashes, key_col, key, after_colon, val_anchored, is_doc_marker):
      - indent: leading whitespace width.
      - dashes: columns of leading `-` block sequence indicators (`- ` or bare `-`).
      - key_col: column of the mapping key (or first non-dash content).
      - key: lowercased unquoted mapping key, or the raw quoted token (keeping its quotes so quoted keys occupy their
        nesting level without impersonating unquoted `jobs`/`steps`/`runs`/`name`), or None when there is no key.
      - after_colon: text after the key's `:` (stripped of leading spaces/tabs), or remaining content when key is None.
      - val_anchored: whether the value (or sequence item / container) carries a YAML `&anchor`.
      - is_doc_marker: whether the line starts with a YAML document marker (`---` or `...` in column 0; an indented
        one is a plain scalar)."""
    n = len(raw_line)
    indent = n - len(raw_line.lstrip(" \t"))
    rest = raw_line[indent:]
    if indent == 0 and re.match(r"^(?:---|\.\.\.)(?:\s|$)", rest):
        return (indent, [], indent, None, rest, False, True)
    pos = indent
    dashes = []
    while pos < n and raw_line[pos] == "-" and (pos + 1 == n or raw_line[pos + 1] in " \t"):
        dashes.append(pos)
        pos += 1
        while pos < n and raw_line[pos] in " \t":
            pos += 1
    key_col = pos
    rem = raw_line[pos:]
    if not rem or rem.startswith("#"):
        return (indent, dashes, key_col, None, "", False, False)
    if rem[0] in "&!":
        return (indent, dashes, key_col, None, rem, bool(WORKFLOW_ANCHOR_PREFIX.match(rem)), False)
    if rem[0] in "{[":
        return (indent, dashes, key_col, None, rem, False, False)
    if rem[0] in "?:" and (len(rem) == 1 or rem[1] in " \t"):
        return (indent, dashes, key_col, None, rem, False, False)
    if rem[0] in "\"'":
        q = rem[0]
        j = 1
        closed = False
        while j < len(rem):
            if q == '"' and rem[j] == "\\" and j + 1 < len(rem):
                j += 2
            elif q == "'" and rem[j] == "'" and j + 1 < len(rem) and rem[j + 1] == "'":
                j += 2
            elif rem[j] == q:
                closed = True
                break
            else:
                j += 1
        if closed:
            k = j + 1
            while k < len(rem) and rem[k] in " \t":
                k += 1
            if k < len(rem) and rem[k] == ":" and (k + 1 == len(rem) or rem[k + 1] in " \t"):
                after_colon = rem[k + 1:].lstrip(" \t")
                return (indent, dashes, key_col, rem[:j + 1], after_colon,
                        bool(WORKFLOW_ANCHOR_PREFIX.match(after_colon)), False)
        return (indent, dashes, key_col, None, rem, False, False)
    j = 0
    colon = -1
    while j < len(rem):
        ch = rem[j]
        if ch == "#" and j > 0 and rem[j - 1] in " \t":
            break
        if ch == ":" and (j + 1 == len(rem) or rem[j + 1] in " \t"):
            colon = j
            break
        j += 1
    if colon > 0:
        raw_key = rem[:colon].rstrip(" \t")
        if raw_key:
            after_colon = rem[colon + 1:].lstrip(" \t")
            return (indent, dashes, key_col, raw_key.lower(), after_colon,
                    bool(WORKFLOW_ANCHOR_PREFIX.match(after_colon)), False)
    return (indent, dashes, key_col, None, rem, False, False)


def _is_step_stack(stack, composite):
    """Whether the YAML block ancestor stack sits directly inside a step mapping item (`jobs.<id>.steps[]` in a
    workflow, `runs.steps[]` in a composite action, or either when composite is None) (#335)."""
    if composite is not True and (
            len(stack) == 4 and stack[0][0] == "key" and stack[0][2] == "jobs"
            and stack[1][0] == "key"
            and stack[2][0] == "key" and stack[2][2] == "steps"
            and stack[3][0] == "seq"):
        return True
    if composite is not False and (
            len(stack) == 3 and stack[0][0] == "key" and stack[0][2] == "runs"
            and stack[1][0] == "key" and stack[1][2] == "steps"
            and stack[2][0] == "seq"):
        return True
    return False


def _is_skippable_name_stack(stack, composite):
    """Whether an unquoted, unanchored `name:` key with this ancestor stack belongs to a composite action itself (top
    level), a job (`jobs.<id>`), or a step (`steps[]`) (#335). A workflow's own name is read back: `github.workflow`,
    `GITHUB_WORKFLOW`, and `github.event.workflow_run.name` in the workflows it triggers."""
    if not stack:
        return composite is True
    if composite is not True and (
            len(stack) == 2 and stack[0][0] == "key" and stack[0][2] == "jobs"
            and stack[1][0] == "key"):
        return True
    return _is_step_stack(stack, composite)


def _workflow_scan_entries(text_, composite=None):
    """Set of (normalized_line, in_with) from a workflow (#311, #332 review, #335); in_with is "" outside a step's
    `with:` block, else the action of its step (`actions/cache`, "with" when the step names none before its `with:`).

    Tracks YAML block structure (mapping keys, sequence items, flow collections), block scalars (`|`/`>`), multiline
    quoted scalars, plain multiline scalars, and step `uses:`/`with:` bindings:
    - Only unanchored `name:` values of a job (`jobs.<id>`), a step (`jobs.<id>.steps[]` in a workflow, `runs.steps[]`
      in a composite action) or a composite action itself (top level) are skipped (single-line, block scalar, or
      multiline quoted; the lines that continue a plain one are scanned). Any `name:` elsewhere (the workflow's own,
      matrix, `env:`, `with:`, `environment:`, inside flow collections, anchored, or inside a `run:` block) is
      scanned like any other value.
    - A quote or flow collection opens only where YAML starts a node (_yaml_line_state), a line that continues a plain
      scalar is never read as structure, and `---`/`...` is a document marker only in column 0.
    - Where the block structure can no longer be trusted — after an ambiguous or mismatched flow collection, a flow
      collection used as a block mapping key, a multiline flow collection or quoted scalar whose closing line carries
      non-comment text or stays unclosed at EOF, a node on a `---`/`...` line, or a line break parsers split
      differently (U+0085, U+2028, U+2029, and the control characters str.splitlines() breaks at) — no `name:` is
      skipped, the `with:` exemptions stop, and every later line is also scanned whole, comments included (#335). Clean
      multiline flow collections, JSON-style flow mappings (`{"os":"ubuntu-latest"}`) and multiline quoted values scan
      their own content without tainting the rest of the file.
    - `#` comments are skipped only when outside open YAML or shell quotes.
    - YAML 1.2 double-quoted escapes (`\\xHH`, `\\uHHHH`, `\\UHHHHHHHH`, `\\<newline>`) are decoded.
    - Folded block scalars (`>`/`>-`), plain multiline scalars, multiline quotes, and bash `\\` / PowerShell `` ` ``
      continuations are emitted both per line and joined."""
    out = set()

    def emit(raw, in_with=""):
        s = re.sub(r"\s+", " ", raw.strip())
        if s:
            out.add((s, in_with))

    # Lines that YAML parsers split differently from str.splitlines() are scanned whole, and nothing is trusted.
    tainted = False
    for physical in re.split(r"\r\n|\r|\n", text_):
        if WORKFLOW_ODD_BREAKS.search(physical):
            emit(physical, "")
            tainted = True

    block_indent = None
    block_style = None
    is_name_block = False
    block_in_with = ""
    shell_quote = None
    cont_buf = ""
    fold_buf = []
    quote_buf = []

    yaml_quote = None
    yaml_quote_lines = []
    yaml_quote_in_with = ""
    yaml_quote_is_name = False
    yaml_quote_flow_can_start = True

    plain_scalar_indent = None
    plain_scalar_buf = []
    plain_scalar_extended = False
    plain_scalar_in_with = ""

    # Block structure stack: [kind, col, name, anchored, child_col, step_uses].
    stack = []
    root_col = None
    flow_stack = ()
    flow_can_start = True

    with_indent = None
    with_action = ""

    def flush_block():
        nonlocal cont_buf, fold_buf, quote_buf, shell_quote
        if cont_buf:
            emit(cont_buf, block_in_with)
            cont_buf = ""
        if fold_buf:
            emit(" ".join(fold_buf), block_in_with)
            fold_buf = []
        if quote_buf:
            emit(" ".join(quote_buf), block_in_with)
            quote_buf = []
        shell_quote = None

    def flush_plain_scalar():
        nonlocal plain_scalar_indent, plain_scalar_buf, plain_scalar_extended, plain_scalar_in_with
        if plain_scalar_extended and plain_scalar_buf:
            emit(" ".join(plain_scalar_buf), plain_scalar_in_with)
        plain_scalar_indent = None
        plain_scalar_buf = []
        plain_scalar_extended = False
        plain_scalar_in_with = ""

    def finish_yaml_quote():
        nonlocal yaml_quote, yaml_quote_lines, yaml_quote_in_with, yaml_quote_is_name
        nonlocal flow_stack, flow_can_start, tainted
        joined = "\n".join(yaml_quote_lines)
        next_stack, next_can_start, open_q, ambiguous, trailing = _yaml_line_state(
            joined, flow_stack, yaml_quote_flow_can_start
        )
        if ambiguous or trailing or open_q is not None:
            tainted = True
        if not yaml_quote_is_name or tainted:
            emit(_decode_yaml_quoted_scalars(joined), yaml_quote_in_with if not tainted else "")
        flow_stack = next_stack
        flow_can_start = next_can_start
        yaml_quote = None
        yaml_quote_lines = []
        yaml_quote_is_name = False

    def plain_value(value):
        """Whether a node's text after its key or dash is a plain scalar (which can continue on the next lines)."""
        if not value or WORKFLOW_NODE_PROPS_ONLY.match(value):
            return False
        body = re.sub(r"^(?:(?:!\S+|&[^\s,\[\]{}]+)\s+)*", "", value)
        return bool(body) and body[0] not in "#\"'{[|>" and not re.match(r"^[?:](?:\s|$)", body)

    def start_plain_scalar(n, first, in_with):
        nonlocal plain_scalar_indent, plain_scalar_buf, plain_scalar_extended, plain_scalar_in_with
        plain_scalar_indent = n
        plain_scalar_buf = [first] if first else []
        plain_scalar_extended = False
        plain_scalar_in_with = in_with

    for raw_line in text_.splitlines():
        stripped = raw_line.strip()
        indent = len(raw_line) - len(raw_line.lstrip(" \t"))
        if tainted and stripped:
            emit(stripped, "")

        # 1. Inside a YAML block scalar (`|` or `>`).
        if block_indent is not None:
            if not stripped:
                if fold_buf:
                    emit(" ".join(fold_buf), block_in_with)
                    fold_buf = []
                continue
            if indent > block_indent and not (block_indent < 0 and indent == 0
                                              and re.match(r"^(?:---|\.\.\.)(?:\s|$)", raw_line)):
                if is_name_block:
                    continue
                started_in_quote = shell_quote is not None
                shell_quote = _advance_shell_quote(stripped, shell_quote)
                if not started_in_quote and not cont_buf and stripped.startswith("#"):
                    if fold_buf:
                        emit(" ".join(fold_buf), block_in_with)
                        fold_buf = []
                    continue
                emit(stripped, block_in_with)
                if _is_shell_continuation(stripped):
                    cont_buf += stripped[:-1]
                elif cont_buf:
                    emit(cont_buf + stripped, block_in_with)
                    cont_buf = ""
                if block_style == ">":
                    fold_buf.append(stripped)
                if started_in_quote or shell_quote is not None:
                    quote_buf.append(stripped)
                    if shell_quote is None:
                        emit(" ".join(quote_buf), block_in_with)
                        quote_buf = []
                continue
            flush_block()
            block_indent = None

        # 2. Inside a multiline YAML quoted scalar (outside block scalars).
        if yaml_quote is not None:
            yaml_quote_lines.append(raw_line)
            if _yaml_line_state("\n".join(yaml_quote_lines), flow_stack, yaml_quote_flow_can_start)[2] is None:
                finish_yaml_quote()
            continue

        # 3. Continuation of a plain (unquoted) multiline scalar: any more-indented line without a `key: ` is text,
        # even one that starts with `- `, a quote, `[` or `{` (YAML reads `run: a` + `  [b` as "a [b"). Blank lines
        # inside a plain scalar fold to a newline without ending it.
        if plain_scalar_indent is not None:
            if not stripped:
                continue
            parsed_plain = _parse_yaml_line(raw_line)
            if (indent > plain_scalar_indent and not stripped.startswith("#")
                    and parsed_plain[3] is None and not parsed_plain[6]):
                emit(stripped, plain_scalar_in_with)
                plain_scalar_extended = True
                if plain_scalar_buf and _is_shell_continuation(plain_scalar_buf[-1]):
                    plain_scalar_buf[-1] = plain_scalar_buf[-1][:-1] + stripped
                else:
                    plain_scalar_buf.append(stripped)
                continue
            flush_plain_scalar()

        if not stripped or stripped.startswith("#"):
            continue

        # 4. Inside an open YAML flow collection (`{...}` / `[...]`). Indentation inside flow collections is
        # arbitrary in YAML, so block structure is untouched and `name:` is never skipped here.
        if flow_stack:
            if indent == 0 and re.match(r"^(?:---|\.\.\.)(?:\s|$)", raw_line):
                tainted = True
            in_with = "with" if with_indent is not None else ""
            next_stack, next_can_start, open_q, ambiguous, trailing = _yaml_line_state(
                stripped, flow_stack, flow_can_start
            )
            if ambiguous or trailing:
                tainted = True
            if open_q is not None:
                yaml_quote = open_q
                yaml_quote_lines = [stripped]
                yaml_quote_in_with = in_with
                yaml_quote_is_name = False
                yaml_quote_flow_can_start = flow_can_start
                continue
            flow_stack = next_stack
            flow_can_start = next_can_start
            decoded = _decode_yaml_quoted_scalars(stripped)
            emit(decoded, in_with if not tainted else "")
            if decoded != stripped:
                emit(stripped, in_with if not tainted else "")
            continue

        if with_indent is not None and indent <= with_indent:
            with_indent = None
            with_action = ""

        indent, dashes, key_col, key, after_colon, val_anchored, is_doc_marker = _parse_yaml_line(raw_line)
        if is_doc_marker:
            stack.clear()
            root_col = None
            with_indent = None
            with_action = ""
            if not re.match(r"^(?:---|\.\.\.)\s*(?:#.*)?$", stripped):
                # A node on the marker's line (`--- {`, `--- |`) is not followed as structure.
                tainted = True
                decoded = _decode_yaml_quoted_scalars(stripped)
                emit(decoded, "")
                if decoded != stripped:
                    emit(stripped, "")
            continue

        # Update block-structure stack for any leading `-` sequence items, or pop for a non-dash line.
        block_parent_col = -1
        if dashes:
            for d_idx, dash_col in enumerate(dashes):
                while stack and ((stack[-1][0] == "seq" and stack[-1][1] >= dash_col)
                                 or (stack[-1][0] != "seq" and stack[-1][1] > dash_col)):
                    stack.pop()
                dash_anchored = (d_idx == len(dashes) - 1 and key is None and val_anchored)
                stack.append(["seq", dash_col, None, dash_anchored, None, ""])
        else:
            while stack and stack[-1][1] >= indent:
                stack.pop()
            for frame in reversed(stack):
                if frame[0] != "prop":
                    block_parent_col = frame[1]
                    break
            if key is None:
                if val_anchored and stack:
                    stack[-1][3] = True
                else:
                    frame_kind = "prop" if WORKFLOW_NODE_PROPS_ONLY.match(after_colon) else "other"
                    stack.append([frame_kind, indent, "", val_anchored, None, ""])

        in_with = ((with_action or "with") if not tainted else "with") if with_indent is not None else ""
        has_tab_indent = "\t" in raw_line[:key_col]

        in_step = False
        is_skippable_name_pos = False
        step_frame_uses = ""
        if key is not None:
            if not stack:
                if root_col is None:
                    root_col = key_col
                col_ok = (key_col == root_col)
            else:
                parent = stack[-1]
                if parent[4] is None:
                    parent[4] = key_col
                col_ok = (key_col == parent[4])
            in_step = (not has_tab_indent and col_ok and _is_step_stack(stack, composite))
            is_skippable_name_pos = (
                not tainted and not has_tab_indent and col_ok and key == "name"
                and not val_anchored and not any(f[3] for f in stack)
                and _is_skippable_name_stack(stack, composite)
            )
            if in_step:
                if key == "uses":
                    um = WORKFLOW_USES_VALUE.match(after_colon)
                    if um:
                        stack[-1][5] = um.group(1).lower()
                step_frame_uses = stack[-1][5]
            stack.append(["key", key_col, key, val_anchored, None, ""])

        # Step `with:` header binds its inputs to the step's earlier `uses:` action (#332 delta).
        if in_step and key == "with" and (not after_colon or after_colon.startswith("#")):
            with_indent = key_col
            with_action = step_frame_uses
            continue

        explicit_ind = (
            key is None and bool(after_colon) and after_colon[0] in "?:"
            and (len(after_colon) == 1 or after_colon[1] in " \t")
        )
        val_after = after_colon[1:].lstrip(" \t") if explicit_ind else after_colon

        # Check for a YAML block scalar header (`run: |`, `run: >-`, `name: >-`, `name: &a |`, `- >-`, `: |`, etc.).
        bm = WORKFLOW_BLOCK_VALUE.match(val_after) if val_after else None
        if bm:
            block_style = bm.group(1)
            if key is not None or explicit_ind:
                block_indent = key_col
            elif dashes:
                block_indent = dashes[-1]
            else:
                block_indent = block_parent_col
            is_name_block = is_skippable_name_pos
            block_in_with = in_with
            if not is_name_block:
                emit(stripped, in_with)
            continue

        val_body = re.sub(r"^(?:(?:!\S+|&[^\s,\[\]{}]+)\s+)*", "", val_after) if val_after else ""
        is_flow_val = bool(val_body and val_body[0] in "{[")

        # Check if this line opens a multiline YAML quoted scalar or flow collection.
        new_flow_stack, new_flow_can_start, open_q, ambiguous, trailing = _yaml_line_state(stripped, (), True)
        if ambiguous or trailing:
            tainted = True
        if open_q is not None:
            yaml_quote = open_q
            yaml_quote_lines = [stripped]
            yaml_quote_in_with = in_with
            yaml_quote_is_name = (is_skippable_name_pos and not is_flow_val and not tainted)
            yaml_quote_flow_can_start = True
            continue

        flow_stack = new_flow_stack
        flow_can_start = new_flow_can_start
        # A plain value, or a plain `- item`, `: value` or line of its own, can continue on more-indented lines below:
        # those are its text, not keys, items or the start of a quote or flow collection.
        if not flow_stack and plain_value(val_after):
            if key is not None or explicit_ind:
                plain_n = key_col
            elif dashes:
                plain_n = dashes[-1]
            else:
                plain_n = block_parent_col
        else:
            plain_n = None

        if is_skippable_name_pos and not is_flow_val and not flow_stack and not tainted:
            if plain_n is not None:
                start_plain_scalar(plain_n, "", in_with)
            continue

        decoded = _decode_yaml_quoted_scalars(stripped)
        emit(decoded, in_with if not tainted else "")
        if decoded != stripped:
            emit(stripped, in_with if not tainted else "")

        if plain_n is not None:
            start_plain_scalar(plain_n, decoded, in_with if not tainted else "")

    if block_indent is not None:
        flush_block()
    if yaml_quote is not None:
        finish_yaml_quote()
    if plain_scalar_indent is not None:
        flush_plain_scalar()
    return out


def workflow_lines(text_):
    """The lines of a workflow as a set, spaces collapsed (#311, #332 review, #335)."""
    return {line for line, _ in _workflow_scan_entries(text_)}


def _workflow_restore_tool_flags(line):
    """Whether any shell command segment of line invokes dotnet, msbuild or nuget as its command word with
    --packages / -PackagesDirectory or an @<file> MSBuild response file (#311, #332 review, #335)."""
    body = WORKFLOW_YAML_KEY_PREFIX.sub("", line)
    is_flow = body.startswith(("[", "{"))
    sep_re = r"&&|\|\||[;|(`,]" if is_flow else r"&&|\|\||[;|(`]"
    for seg in re.split(sep_re, body):
        if is_flow:
            seg = WORKFLOW_YAML_KEY_PREFIX.sub("", seg.lstrip(" \t[{"))
        tokens = [t.strip("\"'[]{},") for t in seg.split()]
        idx = 0
        while idx < len(tokens):
            tok = tokens[idx]
            if not tok:
                idx += 1
            elif tok.lower() in WORKFLOW_CMD_WRAPPERS:
                wrapper = tok.lower()
                idx += 1
                while idx < len(tokens) and tokens[idx].startswith("-"):
                    opt = tokens[idx]
                    idx += 1
                    if wrapper == "env" and opt in ("-u", "-C", "--unset", "--chdir") and idx < len(tokens):
                        idx += 1
            elif re.match(r"^[A-Za-z_][A-Za-z0-9_]*=", tok):
                idx += 1
            else:
                break
        if idx >= len(tokens):
            continue
        cmd = re.split(r"[/\\]", tokens[idx])[-1].lower()
        if cmd not in WORKFLOW_RESTORE_TOOLS:
            continue
        rest = tokens[idx + 1:]
        if WORKFLOW_PACKAGES.search(" ".join(rest)):
            return True
        if any(arg.startswith("@") and len(arg) > 1 for arg in rest):
            return True
    return False


def _input_of(in_with, actions):
    """Whether a scan entry is a `with:` input of one of actions (an owner such as `game-ci`, or an action such as
    `actions/cache`, which also covers `actions/cache/restore`)."""
    return any(in_with == a or in_with.startswith(a + "/") for a in actions)


def workflow_loosened(path, old, new, names_re):
    """The lines added to a workflow that hand an analyzer switch, a restore switch or a package folder to MSBuild or
    NuGet (#311, #161, #335). A static scan of the text: what the shell builds at run time is out of its reach."""
    if new is None:
        return []
    composite = path.lower().startswith(".github/actions/")
    old_entries = _workflow_scan_entries(old or "", composite=composite)
    old_lines = {line for line, _ in old_entries}
    new_entries = _workflow_scan_entries(new, composite=composite)
    flags = []
    seen = set()
    for line, in_with in sorted(new_entries):
        if line in old_lines or line in seen:
            continue
        artifacts_hit = (not _input_of(in_with, WORKFLOW_ARTIFACTS_PATH_ACTIONS)
                         and WORKFLOW_ARTIFACTS_PATH.search(WORKFLOW_OUTPUTS_ARTIFACTS_PATH.sub("", line)))
        package_hit = not _input_of(in_with, WORKFLOW_PACKAGE_FOLDER_ACTIONS) and WORKFLOW_PACKAGE_FOLDER.search(line)
        if (WORKFLOW_SWITCH.search(line) or names_re.search(line) or artifacts_hit or package_hit
                or _workflow_restore_tool_flags(line)):
            seen.add(line)
            flags.append("{}: `{}` was added (a workflow hands it to MSBuild or NuGet: an environment variable or a -p: "
                         "is a property of every project the job builds, and a restore switch or package folder can "
                         "take the banned-API analyzer from elsewhere)".format(path, line))
    return flags


def unity_region_allowed_files(text_, where, check_guards=True):
    """Set of paths in BuildRegions.UnityRegionAllowedFiles (#150/#161); fails closed if missing or weakened."""
    try:
        return cs_source.unity_region_allowed_files(text_, where, check_guards=check_guards)
    except ValueError as e:
        raise CannotRead(str(e))


def tracked(root, sha=None):
    """The paths of a commit, or of the working tree (tracked and untracked files git does not ignore)."""
    if sha:
        r = git(root, "ls-tree", "-r", "--name-only", "-z", sha)
    else:
        r = git(root, "ls-files", "-z", "--cached", "--others", "--exclude-standard")
    if r.returncode != 0:
        raise CannotRead("git ls-files / ls-tree: {}".format(r.stderr.strip()))
    return {p for p in r.stdout.split("\0") if p}


def floors_of(spec):
    """[(framework, floor)] of a project entry of test-floors.json."""
    if not isinstance(spec, dict):
        return []
    value = spec.get("minPassed")
    if isinstance(value, dict):
        return sorted(value.items())
    return [(f, value) for f in (spec.get("frameworks") or [])]


# The roots of baseline.json's files (its "root", and the files of check_baseline.PREFIXES under dotnet/src/).
RUNTIME_ROOT = "Packages/Unity-NOPE/Runtime/Core/"
ANALYZER_ROOT = "dotnet/src/"
# What a message calls a file of baseline.json, by check_baseline.prefix_of.
SIDES = {None: "a runtime file", ANALYZER_PREFIX: "an analyzer file", CODE_FIX_PREFIX: "a code fix file"}
# The numbers of an entry that a move must keep or raise, and the one it must keep or lower.
MOVE_AT_LEAST = ("mutants", "killed", "lines", "linesCovered", "branches", "branchesCovered", "members")
MOVE_AT_MOST = ("unreferenced",)


def entry_path(file):
    """The repository path of a file of baseline.json."""
    return (ANALYZER_ROOT if is_analyzer(file) else RUNTIME_ROOT) + file


def baseline_moves(old, new, files):
    """(moved, flags): the base's entries that moved to an entry new at the head (#206), and what is wrong with the
    head's "movedFrom" claims. files(file) gives (in the base's tree, in the head's tree) for a file of baseline.json.
    Only an entry that is new at the head may claim: an entry the base has keeps its own key, and its movedFrom (left
    over from the PR that moved it) is not read. A claim keeps its region (it is part of the claimed key) and its
    side: runtime to runtime, analyzers to analyzers, or code fixes to code fixes, as check_baseline.BUILDS splits
    the entries; the region none is in all three."""
    moved, flags, claims = set(), [], {}
    for key in sorted(set(new) - set(old)):
        entry = new[key]
        if "movedFrom" not in entry:
            continue
        source = entry["movedFrom"]
        if not isinstance(source, str) or not source:
            raise CannotRead("baseline.json: the movedFrom of {} ({}) is not a file name: {!r}".format(key[0], key[1], source))
        claims.setdefault((source, key[1]), []).append(key)
    for claimed, by in sorted(claims.items()):
        file, region = claimed
        who = ", ".join("{} ({})".format(*k) for k in by)
        problems = []
        if len(by) > 1:
            problems.append("{} entries claim it ({}); one old entry moves to one new entry".format(len(by), who))
        if claimed not in old:
            regions = sorted(r for f, r in old if f == file)
            problems.append("the base has no {} entry of {}{}".format(
                region, file, " (it has {}; a move keeps its region)".format(", ".join(regions)) if regions else ""))
        elif claimed in new:
            problems.append("the head still has that entry")
        for key in by:
            if prefix_of(key[0]) != prefix_of(file):
                problems.append("{} ({}) is {} and {} is {}: a move stays on its side".format(
                    key[0], key[1], SIDES[prefix_of(key[0])], file, SIDES[prefix_of(file)]))
            if not files(key[0])[1]:
                problems.append("{}, the file of {} ({}), is not there at the head".format(entry_path(key[0]), *key))
        in_base, in_head = files(file)
        if not in_base:
            problems.append("{} is not a file of the base".format(entry_path(file)))
        if in_head:
            problems.append("{} is still there at the head".format(entry_path(file)))
        if not problems:
            before, after = old[claimed], new[by[0]]
            where = "baseline.json: {} ({})".format(*by[0])
            for field in MOVE_AT_LEAST + MOVE_AT_MOST:
                then = number_ends(before, field, "the base's baseline.json: {} ({})".format(*claimed))
                now = number_ends(after, field, where)
                lower = now[0] < then[0] or now[1] < then[1]
                if lower if field in MOVE_AT_LEAST else (now[0] > then[0] or now[1] > then[1]):
                    problems.append("its {} is {} {} the old entry's {}".format(
                        field, list(now) if now[0] != now[1] else now[0], "below" if field in MOVE_AT_LEAST else "above",
                        list(then) if then[0] != then[1] else then[0]))
            for label, num, den in METRICS:
                if lowest_ratio(after, num, den) < lowest_ratio(before, num, den):
                    problems.append("its {} is lower: {} against {}".format(label, text(after, num, den), text(before, num, den)))
        if problems:
            flags.append("baseline.json: {} claims to be the moved entry {} ({}), but {}".format(
                who, file, region, "; ".join(problems)))
        else:
            moved.add(claimed)
    return moved, flags


def baseline_loosened(before, after, where, files=None):
    """files: as baseline_moves; without it, no move is accepted (every removed entry is a loosening)."""
    flags = []
    old = read_entries(before, where)
    new = read_entries(after, BASELINE)
    moved, move_flags = baseline_moves(old, new, files) if files else (set(), [])
    flags += move_flags
    for key in sorted(set(old) - set(new) - moved):
        flags.append("baseline.json: the entry {} ({}) was removed".format(*key))
    for key in sorted(set(old) & set(new)):
        for label, num, den in METRICS:
            try:
                then, now = lowest_ratio(old[key], num, den), lowest_ratio(new[key], num, den)
                emptied = high(old[key][den]) > 0 and high(new[key][den]) == 0
            except (KeyError, TypeError, IndexError) as e:
                raise CannotRead("baseline.json: the entry {} ({}) has no valid {}: {!r}".format(key[0], key[1], label, e))
            if now < then:
                flags.append("baseline.json: the {} of {} ({}) was lowered from {} to {}".format(
                    label, key[0], key[1], text(old[key], num, den), text(new[key], num, den)))
            elif emptied:
                flags.append("baseline.json: the {} of {} ({}) has nothing to measure any more: {} before, {} now".format(
                    label, key[0], key[1], text(old[key], num, den), text(new[key], num, den)))
    return flags


def smoke_loosened(before, after):
    flags = []
    for flavor, names in sorted(before.items()):
        if not isinstance(names, list):
            continue
        now = after.get(flavor)
        if not isinstance(now, list):
            flags.append("unity-smoke-tests.json: the {} smoke set was removed".format(flavor))
            continue
        for name in sorted(set(names) - set(now)):
            flags.append("unity-smoke-tests.json: the {} smoke test {} was removed".format(flavor, name))
    return flags


# Optimized twin of each Unity job/platform whose pinned skipped count may rise without a label when new
# allocation tests are added (#163): raising unitySkipped[job][platform] by skip_rise is allowed only when
# the same diff does not lower unity[job][platform] and raises unity[twin_job][twin_platform] by at least
# skip_rise + debug_rise (so the extra skips are newly added tests executing in the optimized twin).
UNITY_SKIPPED_TWINS = {
    ("ci-mono-debug-6000.0.85f2", "playmode"): ("ci-mono-6000.0.85f2", "playmode"),
}


def floors_loosened(before, after):
    flags = []
    old_max, new_max = before.get("maxAboveFloor"), after.get("maxAboveFloor")
    if old_max is not None and new_max is None:
        flags.append("test-floors.json: maxAboveFloor was removed")
    elif isinstance(old_max, int) and (not isinstance(new_max, int) or new_max > old_max):
        flags.append("test-floors.json: maxAboveFloor was raised from {} to {!r}".format(old_max, new_max))
    old_projects, new_projects = before.get("projects") or {}, after.get("projects") or {}
    for name, spec in sorted(old_projects.items()):
        if name not in new_projects:
            flags.append("test-floors.json: the project {} was removed".format(name))
            continue
        now = dict(floors_of(new_projects[name]))
        for framework, floor in floors_of(spec):
            if framework not in now:
                flags.append("test-floors.json: the floor of {} ({}) was removed".format(name, framework))
            elif not isinstance(now[framework], int) or isinstance(now[framework], bool):
                flags.append("test-floors.json: the floor of {} ({}) is not a number any more: {!r}".format(
                    name, framework, now[framework]))
            elif isinstance(floor, int) and now[framework] < floor:
                flags.append("test-floors.json: the floor of {} ({}) was lowered from {} to {}".format(
                    name, framework, floor, now[framework]))
    old_unity, new_unity = before.get("unity") or {}, after.get("unity") or {}
    for job, platforms in sorted(old_unity.items()):
        if not isinstance(platforms, dict):
            continue
        if job not in new_unity:
            flags.append("test-floors.json: the Unity job {} was removed".format(job))
            continue
        for platform, floor in sorted(platforms.items()):
            now = (new_unity.get(job) or {}).get(platform)
            if now is None:
                flags.append("test-floors.json: the floor of {} {} was removed".format(job, platform))
            elif not isinstance(now, int) or isinstance(now, bool):
                flags.append("test-floors.json: the floor of {} {} is not a number any more: {!r}".format(job, platform, now))
            elif isinstance(floor, int) and now < floor:
                flags.append("test-floors.json: the floor of {} {} was lowered from {} to {}".format(job, platform, floor, now))
    old_skipped, new_skipped = before.get("unitySkipped") or {}, after.get("unitySkipped") or {}
    if not isinstance(old_skipped, dict) or not isinstance(new_skipped, dict):
        raise TypeError("unitySkipped must be an object")
    for job, platforms in sorted(old_skipped.items()):
        if not isinstance(platforms, dict):
            continue
        if job not in new_skipped:
            flags.append("test-floors.json: the pinned skip count of Unity job {} was removed".format(job))
            continue
        new_platforms = new_skipped.get(job)
        if not isinstance(new_platforms, dict):
            raise TypeError("unitySkipped.{} must be an object".format(job))
        for platform, count in sorted(platforms.items()):
            now = new_platforms.get(platform)
            if now is None:
                flags.append("test-floors.json: the pinned skip count of {} {} was removed".format(job, platform))
            elif not isinstance(now, int) or isinstance(now, bool):
                flags.append("test-floors.json: the pinned skip count of {} {} is not a number any more: {!r}".format(
                    job, platform, now))
            elif isinstance(count, int) and not isinstance(count, bool) and now > count:
                skip_rise = now - count
                twin = UNITY_SKIPPED_TWINS.get((job, platform))
                covered = False
                if twin is not None:
                    twin_job, twin_platform = twin
                    old_debug = (old_unity.get(job) or {}).get(platform)
                    new_debug = (new_unity.get(job) or {}).get(platform)
                    old_twin = (old_unity.get(twin_job) or {}).get(twin_platform)
                    new_twin = (new_unity.get(twin_job) or {}).get(twin_platform)
                    if all(isinstance(v, int) and not isinstance(v, bool)
                           for v in (old_debug, new_debug, old_twin, new_twin)):
                        debug_rise = new_debug - old_debug
                        twin_rise = new_twin - old_twin
                        covered = debug_rise >= 0 and twin_rise >= skip_rise + debug_rise
                if not covered:
                    flags.append("test-floors.json: the pinned skip count of {} {} was raised from {} to {}".format(
                        job, platform, count, now))
    return flags


def release_key(tag, where):
    m = re.fullmatch(r"v(\d+)\.(\d+)\.(\d+)", tag) if isinstance(tag, str) else None
    if not m:
        raise CannotRead("{}: 'release' is not a release tag such as v1.6.0: {!r}".format(where, tag))
    return tuple(int(x) for x in m.groups())


def finite(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)


def pin(cfg, where):
    """(release key, commit) of a benchmark baseline: the release tag and the 40 lowercase hex digits of its commit."""
    key = release_key(cfg.get("release"), where)
    commit = cfg.get("commit")
    if not (isinstance(commit, str) and COMMIT.fullmatch(commit)):
        raise CannotRead("{}: 'commit' is not the 40 lowercase hex digits of the release's commit: {!r}".format(
            where, commit))
    return key, commit


def catalogue(cfg, where):
    """The scenarios of a benchmark baseline, in their order; every `ops` is a whole number above 0, every mark and
    `since` is one regression.py reads (zero_frameworks, since_key)."""
    cat = cfg.get("catalogue", {})
    if not isinstance(cat, dict) or not all(isinstance(e, dict) for e in cat.values()):
        raise CannotRead("{}: 'catalogue' is not an object of scenarios".format(where))
    for sid, e in cat.items():
        ops = e.get("ops")
        if not (isinstance(ops, int) and not isinstance(ops, bool) and ops > 0):
            raise CannotRead("{}: the ops of {} are not a whole number above 0: {!r}".format(where, sid, ops))
        zero_frameworks(e, sid, where)
        since_key(e, sid, where)
    return cat


def zero_frameworks(entry, sid, where):
    """The frameworks on which a scenario's zero-allocation mark holds (#182): true is every framework, false none, a
    list the frameworks it names. regression.py's is_mark: a list names some but not all of FRAMEWORKS, each once, in
    that order (all of them is written true). Anything else, a missing mark included, cannot be read."""
    mark = entry.get("zero_allocation")
    if mark is True:
        return set(FRAMEWORKS)
    if mark is False:
        return set()
    if (isinstance(mark, list) and 0 < len(mark) < len(FRAMEWORKS) and all(isinstance(f, str) for f in mark)
            and mark == [f for f in FRAMEWORKS if f in mark]):
        return set(mark)
    raise CannotRead("{}: the zero_allocation of {} is not true, false or a list of some of {} (each once, in that "
                     "order): {!r}".format(where, sid, ", ".join(FRAMEWORKS), mark))


def since_key(entry, sid, where):
    """The release whose API a scenario needs (`since`, #182), or None. Whether it is newer than `release` is not read
    here: a release move makes an open PR's `since` stale, and regression.py check-baseline refuses that when the job
    measures; refusing it here would fail the ratchet of every PR (the base is develop) until someone fixes it."""
    if "since" not in entry:
        return None
    m = re.fullmatch(r"v(\d+)\.(\d+)\.(\d+)", entry["since"]) if isinstance(entry["since"], str) else None
    if not m:
        raise CannotRead("{}: the since of {} is not a release tag such as v1.7.0: {!r}".format(where, sid, entry["since"]))
    return tuple(int(x) for x in m.groups())


def allowances(cfg, key, where):
    """{(scenario, framework): bytes per op} of allocation_ceilings or allocation_increases. An entry without
    `framework` holds for both. Entries that overlap (regression.py refuses them) count with the larger number."""
    entries = cfg.get(key, [])
    if not isinstance(entries, list):
        raise CannotRead("{}: '{}' is not a list".format(where, key))
    out = {}
    for e in entries:
        if not (isinstance(e, dict) and isinstance(e.get("scenario"), str) and finite(e.get("bytes_per_op"))
                and e.get("framework", FRAMEWORKS[0]) in FRAMEWORKS):
            raise CannotRead("{}: an entry of '{}' has no scenario, finite bytes_per_op or known framework: {!r}".format(
                where, key, e)[:300])
        for fw in ([e["framework"]] if "framework" in e else FRAMEWORKS):
            k = (e["scenario"], fw)
            out[k] = max(out.get(k, e["bytes_per_op"]), e["bytes_per_op"])
    return out


def increase_against(cfg):
    """{(scenario, framework): the `against` of each allocation increase that covers it}, after allowances() has read
    the entries. Compared as JSON text: any change to an entry's `against` counts."""
    out = {}
    for e in cfg.get("allocation_increases", []):
        for fw in ([e["framework"]] if "framework" in e else FRAMEWORKS):
            out.setdefault((e["scenario"], fw), set()).add(json.dumps(e.get("against")))
    return out


def declarations(cfg, where):
    """{(kind, scenario): entry} of `declared`, and the keys that appear more than once."""
    entries = cfg.get("declared", [])
    if not isinstance(entries, list):
        raise CannotRead("{}: 'declared' is not a list".format(where))
    out, repeated = {}, set()
    for e in entries:
        if not (isinstance(e, dict) and isinstance(e.get("kind"), str) and isinstance(e.get("scenario"), str)
                and isinstance(e.get("players", {}), dict) and isinstance(e.get("targets", []), list)):
            raise CannotRead("{}: an entry of 'declared' has no kind, scenario, players or targets: {!r}".format(
                where, e)[:300])
        key = (e["kind"], e["scenario"])
        if key in out:
            repeated.add(key)
        out[key] = e
    return out, repeated


def player_ratio(entry, name, where):
    p = entry.get("players", {}).get(name)
    if not (isinstance(p, dict) and finite(p.get("ratio"))):
        raise CannotRead("{}: players.{} of {} {} has no finite ratio".format(where, name, entry["kind"], entry["scenario"]))
    return p["ratio"]


def bound(entry, key, default, where):
    value = entry.get(key, default)
    if not finite(value):
        raise CannotRead("{}: '{}' of the worst case {} is not a finite number: {!r}".format(where, key, entry["scenario"],
                                                                                           value))
    return value


def regression_loosened(before, after):
    """What a change to the regression suite's baseline.json loosens (#97; its README, "baseline.json"). `before` is
    {} when the base has no such file, so a new file that arrives with records is judged like any other change."""
    old_where, new_where = "the base's " + REGRESSION, REGRESSION
    for where, cfg in ((old_where, before), (new_where, after)):
        if not isinstance(cfg, dict):
            raise CannotRead("{} is not a JSON object".format(where))
    old_cat, new_cat = catalogue(before, old_where), catalogue(after, new_where)
    name = REGRESSION_NAME
    flags = []

    # The pin: a valid release and commit on both sides (a new file too). Under the same release, another commit is
    # another baseline; across a release move, every increase and declaration is judged as new (they were approved
    # against the last release), while a ceiling may go (the release now holds the gain, or the move drops it).
    now_release, now_commit = pin(after, new_where)
    moved_up = moved = False
    if before:
        then_release, then_commit = pin(before, old_where)
        if now_release < then_release:
            flags.append("{}: release was moved down from {} to {}".format(name, before["release"], after["release"]))
        moved_up, moved = now_release > then_release, now_release != then_release
        if not moved and now_commit != then_commit:
            flags.append("{}: the pin of {} changed from {} to {}: the baseline is another commit".format(
                name, after["release"], then_commit, now_commit))
    again = " (the release moved to {}: an entry kept across the move is approved again)".format(
        after["release"]) if moved else ""

    for sid, e in old_cat.items():
        now = new_cat.get(sid)
        if now is None:
            flags.append("{}: the scenario {} was removed from the catalogue".format(name, sid))
            continue
        # Per framework (#182): a framework that leaves the mark's list clears the mark there; one that joins it, or
        # a list that becomes true, tightens.
        was, kept = zero_frameworks(e, sid, old_where), zero_frameworks(now, sid, new_where)
        if was and not kept and was == set(FRAMEWORKS):
            flags.append("{}: the zero-allocation mark of {} was cleared".format(name, sid))
        elif was - kept:
            flags.append("{}: the zero-allocation mark of {} was cleared on {}".format(
                name, sid, ", ".join(f for f in FRAMEWORKS if f in was - kept)))
        # `since` (#182) exempts the baseline role, which runs a release without the scenario's API. Kept longer (raised)
        # or put on a scenario the baseline ran, it exempts more; removed, the scenario counts for both roles again,
        # which is the job of the release move that reaches `since` (step 5) and a loosening before it.
        then_since, now_since = since_key(e, sid, old_where), since_key(now, sid, new_where)
        if then_since is None and now_since is not None:
            flags.append("{}: since {} was added to {}, which the baseline role ran: it no longer does".format(
                name, now["since"], sid))
        elif then_since is not None and now_since is None and now_release < then_since:
            flags.append("{}: the since of {} ({}) was removed while the release is {}, which lacks its API".format(
                name, sid, e["since"], after["release"]))
        elif then_since is not None and now_since is not None and now_since > then_since:
            flags.append("{}: the since of {} was raised from {} to {}: the baseline role skips it longer".format(
                name, sid, e["since"], now["since"]))
        if now.get("kind") != e.get("kind"):
            flags.append("{}: the kind of {} changed from {} to {}".format(name, sid, e.get("kind"), now.get("kind")))
        if now["ops"] != e["ops"]:
            flags.append("{}: the ops of {} changed from {} to {} (AllocAssert's window and every B/op figure depend "
                         "on them)".format(name, sid, e["ops"], now["ops"]))
    then_order = [sid for sid in old_cat if sid in new_cat]
    now_order = [sid for sid in new_cat if sid in old_cat]
    if now_order != then_order:
        k = next(i for i, (a, b) in enumerate(zip(then_order, now_order)) if a != b)
        flags.append("{}: the order of the catalogue changed: {} now comes where {} was (mixed mode runs the scenarios "
                     "in catalogue order, B-4)".format(name, now_order[k], then_order[k]))

    old_ceil, new_ceil = allowances(before, "allocation_ceilings", old_where), allowances(after, "allocation_ceilings",
                                                                                          new_where)
    for (sid, fw), value in sorted(old_ceil.items()):
        if (sid, fw) not in new_ceil:
            if not moved_up:
                flags.append("{}: the allocation ceiling of {} ({}, {:g} B/op) was removed".format(name, sid, fw, value))
        elif new_ceil[(sid, fw)] > value:
            flags.append("{}: the allocation ceiling of {} ({}) was raised from {:g} to {:g} B/op".format(
                name, sid, fw, value, new_ceil[(sid, fw)]))

    old_inc, new_inc = allowances(before, "allocation_increases", old_where), allowances(after, "allocation_increases",
                                                                                         new_where)
    if moved:
        old_inc = {}
    # An entry re-pointed to another release without a move (#183 review, N4: the fix-up of a stale entry that a pull
    # request merged after the move) is approved again, as the move itself would have it.
    old_at, new_at = increase_against(before), increase_against(after)
    for (sid, fw), value in sorted(new_inc.items()):
        if (sid, fw) not in old_inc:
            flags.append("{}: an allocation increase of {} ({}, {:g} B/op) was added{}".format(name, sid, fw, value,
                                                                                               again))
        elif value > old_inc[(sid, fw)]:
            flags.append("{}: the allocation increase of {} ({}) was raised from {:g} to {:g} B/op".format(
                name, sid, fw, old_inc[(sid, fw)], value))
        elif new_at[(sid, fw)] != old_at[(sid, fw)]:
            flags.append("{}: the allocation increase of {} ({}) was re-pointed from {} to {}: an entry approved "
                         "against one release is approved again for another".format(
                             name, sid, fw, ", ".join(sorted(old_at[(sid, fw)])), ", ".join(sorted(new_at[(sid, fw)]))))

    old_dec, _ = declarations(before, old_where)
    new_dec, repeated = declarations(after, new_where)
    if moved:
        old_dec = {}
    for kind, sid in sorted(repeated):
        flags.append("{}: there are two {} declarations for {}".format(name, kind, sid))
    for (kind, sid), e in sorted(new_dec.items()):
        then = old_dec.get((kind, sid))
        if then is None:
            flags.append("{}: a {} declaration for {} was added{}".format(name, kind, sid, again))
            continue
        if e.get("against") != then.get("against"):
            flags.append("{}: the {} declaration for {} was re-pointed from {} to {}: an entry approved against one "
                         "release is approved again for another".format(name, kind, sid, json.dumps(then.get("against")),
                                                                        json.dumps(e.get("against"))))
        if kind == "worst-case":
            for key, default in (("bound", None), ("player_bound", PLAYER_BOUND)):
                was, now = bound(then, key, default, old_where), bound(e, key, default, new_where)
                if now > was:
                    flags.append("{}: the {} of the worst case {} was raised from {:g} to {:g}".format(
                        name, key, sid, was, now))
            for target in sorted(set(then.get("targets", [])) - set(e.get("targets", []))):
                flags.append("{}: the target {} of the worst case {} was removed".format(name, target, sid))
        for player in sorted(then.get("players", {})):
            if player not in e.get("players", {}):
                flags.append("{}: players.{} of the {} {} was removed".format(name, player, kind, sid))
            elif player_ratio(e, player, new_where) > player_ratio(then, player, old_where):
                flags.append("{}: players.{}.ratio of the {} {} was raised from {:g} to {:g}".format(
                    name, player, kind, sid, player_ratio(then, player, old_where), player_ratio(e, player, new_where)))
    return flags


def player_gate_floor(e, config, where):
    """The `gate` of a floor entry (#188: the floor of the statistic the time gate compares, players.py gate_floor) as
    {statistic, confirmed, range, p90}; None when the entry has none (a floor from before #188)."""
    g = e.get("gate")
    if g is None:
        return None
    what = "{}: the gate floor of {}".format(where, config)
    if not isinstance(g, dict):
        raise CannotRead("{} is not an object: {!r}".format(what, g))
    rng, p90 = g.get("range"), g.get("p90_deviation")
    if not (isinstance(g.get("statistic"), str) and g["statistic"].strip() and isinstance(g.get("confirmed"), bool)):
        raise CannotRead("{} has no statistic (words) or confirmed (true or false)".format(what))
    if rng is not None and not (isinstance(rng, list) and len(rng) == 2 and all(finite(v) for v in rng)
                                and rng[0] <= rng[1]):
        raise CannotRead("{}: range is not two finite numbers, the lower first: {!r}".format(what, rng))
    if p90 is not None and not (finite(p90) and p90 >= 0):
        raise CannotRead("{}: p90_deviation is not a finite number, 0 or more: {!r}".format(what, p90))
    if (rng is None) != (p90 is None):
        raise CannotRead("{}: range and p90_deviation are both numbers or both null".format(what))
    return {"statistic": g["statistic"], "confirmed": g["confirmed"], "range": rng, "p90": p90}


def player_floor(floor, config, where):
    """(low, high, p90, gate) of a configuration's entry in the players' noise floor; CannotRead for another shape."""
    e = floor[config]
    if not isinstance(e, dict):
        raise CannotRead("{}: the entry of {} is not an object".format(where, config))
    rng, p90, gate = e.get("mixed_range"), e.get("mixed_p90_deviation"), e.get("time_gate")
    if not (isinstance(rng, list) and len(rng) == 2 and all(finite(v) for v in rng) and rng[0] <= rng[1]):
        raise CannotRead("{}: the mixed_range of {} is not two finite numbers, the lower first: {!r}".format(
            where, config, rng))
    if not (finite(p90) and p90 >= 0):
        raise CannotRead("{}: the mixed_p90_deviation of {} is not a finite number, 0 or more: {!r}".format(
            where, config, p90))
    if not (isinstance(gate, list) and len(gate) == 2 and gate[0] in PLAYER_GATES):
        raise CannotRead("{}: the time_gate of {} is not [{}, why]: {!r}".format(where, config, " | ".join(PLAYER_GATES),
                                                                                  gate))
    return rng[0], rng[1], p90, gate[0]


def player_floor_loosened(before, after):
    """What a change to the players' noise floor loosens (#97 phase 2; the regression README, "The players' noise
    floor"): the floor decides whether a configuration's time gate blocks, so a gate moved down, a floor widened or an
    entry removed is a loosening. `before` is {} when the base has no such file."""
    old_where, new_where = "the base's " + PLAYER_FLOOR, PLAYER_FLOOR
    for where, floor in ((old_where, before), (new_where, after)):
        if not isinstance(floor, dict):
            raise CannotRead("{} is not a JSON object".format(where))
    for config in after:
        player_floor(after, config, new_where)
        player_gate_floor(after[config], config, new_where)
    flags = []
    for config in sorted(before):
        low, high, p90, gate = player_floor(before, config, old_where)
        if config not in after:
            flags.append("{}: the floor of {} was removed (its time gate was {})".format(PLAYER_FLOOR_NAME, config, gate))
            continue
        new_low, new_high, new_p90, new_gate = player_floor(after, config, new_where)
        if PLAYER_GATES[new_gate] < PLAYER_GATES[gate]:
            flags.append("{}: the time gate of {} went from {} to {}".format(PLAYER_FLOOR_NAME, config, gate, new_gate))
        if new_low < low or new_high > high:
            flags.append("{}: the floor of {} widened: {:g} to {:g}, was {:g} to {:g}".format(
                PLAYER_FLOOR_NAME, config, new_low, new_high, low, high))
        if new_p90 > p90:
            flags.append("{}: the 90% deviation of {} rose to {:g} from {:g}".format(PLAYER_FLOOR_NAME, config, new_p90, p90))
        flags += gate_floor_loosened(config, player_gate_floor(before[config], config, old_where),
                                     player_gate_floor(after[config], config, new_where))
    return flags


def gate_floor_loosened(config, old, new):
    """The floor of the statistic the players' time gate compares (#188): removed, its statistic changed (another
    statistic is the maintainer's call), no longer confirmed by a second run, widened, or a higher 90% deviation."""
    if old is None:
        return []
    name = "{}: the gate floor of {}".format(PLAYER_FLOOR_NAME, config)
    if new is None:
        return [name + " was removed"]
    flags = []
    if new["statistic"] != old["statistic"]:
        flags.append("{} is of another statistic: {!r}, was {!r}".format(name, new["statistic"], old["statistic"]))
    if old["confirmed"] and not new["confirmed"]:
        flags.append(name + " is no longer of runs confirmed by a second run")
    if old["range"] is not None:
        if new["range"] is None:
            flags.append(name + " lost its figures")
            return flags
        if new["range"][0] < old["range"][0] or new["range"][1] > old["range"][1]:
            flags.append("{} widened: {:g} to {:g}, was {:g} to {:g}".format(name, new["range"][0], new["range"][1],
                                                                             old["range"][0], old["range"][1]))
        if new["p90"] > old["p90"]:
            flags.append("{}: its 90% deviation rose to {:g} from {:g}".format(name, new["p90"], old["p90"]))
    return flags


def code_size_numbers(budget, where):
    """{what: number} of the code-size budget that the gate compares with (#83): its two percentages and every
    reference ("nope over base at minimal (sections)"); {} for None, the missing file a new budget is compared with.
    An empty object is not a budget (#222 review)."""
    if budget is None:
        return {}
    if not isinstance(budget, dict):
        raise CannotRead("{} is not a JSON object".format(where))
    out = {}
    for key in CODE_SIZE_PERCENTS:
        v = budget.get(key)
        if not (isinstance(v, int) and not isinstance(v, bool) and v >= 0):
            raise CannotRead("{}: {} is not a whole number, 0 or more: {!r}".format(where, key, v))
        out[key] = v
    deltas = budget.get("deltas")
    if not isinstance(deltas, dict):
        raise CannotRead("{}: `deltas` is not an object".format(where))
    for name, levels in deltas.items():
        for level, measures in (levels.items() if isinstance(levels, dict) else [(None, None)]):
            if not isinstance(measures, dict):
                raise CannotRead("{}: the references of {} are not {{level: {{measure: bytes}}}}".format(where, name))
            for measure, n in measures.items():
                if not (isinstance(n, int) and not isinstance(n, bool) and n > 0):
                    raise CannotRead("{}: the reference of {} at {} ({}) is not a whole number above 0: {!r}".format(
                        where, name, level, measure, n))
                out["{} at {} ({})".format(name, level, measure)] = n
    return out


# The build settings of `measured` that the size depends on (#222 review round 2): (key, name in the scope).
CODE_SIZE_SETTINGS = (("target", "the target"), ("format", "the binary format"),
                      ("il2cpp_compiler_configuration", "the IL2CPP compiler configuration"),
                      ("il2cpp_code_generation", "the IL2CPP code generation"))


def code_size_scope(budget, where):
    """What the code-size budget's references measure (#222 review), as a set of names: each configuration of
    `measured`, each define and row of each, each Unity package the projects resolved, each level of `deltas`, and
    the target, binary format and IL2CPP settings with their values ("the target StandaloneLinux64"). A name the base
    has and the change drops narrows or changes the measurement: fewer rows or defines make the deltas shrink, and the
    stale rule then asks for lower references, which need no label; another target or IL2CPP setting measures other
    code. Versions are not part of it: a new Unity, UniTask or toolchain re-measures, and the references it records are
    judged as numbers. A setting the budget does not record adds no name. Empty for None, the missing file."""
    if budget is None:
        return set()
    m = budget.get("measured")
    if not isinstance(m, dict):
        raise CannotRead("{}: `measured` is not an object".format(where))
    out = set()

    def names(field, value):
        if not (isinstance(value, list) and all(isinstance(x, str) for x in value)):
            raise CannotRead("{}: `measured.{}` is not {{configuration: [names]}}".format(where, field))
        return value

    for field, what in (("defines", "define"), ("rows", "row")):
        value = m.get(field, {}) if field == "rows" else m.get(field)
        if not isinstance(value, dict):
            raise CannotRead("{}: `measured.{}` is not an object".format(where, field))
        for config, items in value.items():
            out.add("the configuration {}".format(config))
            out.update("the {} {} of {}".format(what, x, config) for x in names(field, items))
    packages = m.get("unity_packages")
    if not isinstance(packages, dict):
        raise CannotRead("{}: `measured.unity_packages` is not an object".format(where))
    out.update("the Unity package {}".format(k) for k in packages)
    for key, what in CODE_SIZE_SETTINGS:
        if key in m:
            if not (isinstance(m[key], str) and m[key]):
                raise CannotRead("{}: `measured.{}` is not a name: {!r}".format(where, key, m[key]))
            out.add("{} {}".format(what, m[key]))
    deltas = budget.get("deltas")
    if isinstance(deltas, dict):
        out.update("the level {}".format(level) for levels in deltas.values() if isinstance(levels, dict)
                   for level in levels)
    return out


def code_size_loosened(before, after):
    """What a change to the code-size budget loosens (#83): a number that rose, or one removed; and what narrows or
    changes its measurement (code_size_scope, #222 review). `before` is None when the base has no such file."""
    old = code_size_numbers(before, "the base's " + CODE_SIZE)
    new = code_size_numbers(after, CODE_SIZE)
    flags = []
    for key, value in old.items():
        if key not in new:
            flags.append("{}: {} was removed (it was {:,})".format(CODE_SIZE_NAME, key, value))
        elif new[key] > value:
            flags.append("{}: {} rose to {:,} from {:,}".format(CODE_SIZE_NAME, key, new[key], value))
    kept = code_size_scope(after, CODE_SIZE)
    for name in sorted(code_size_scope(before, "the base's " + CODE_SIZE) - kept):
        flags.append("{}: the measurement changed: it no longer covers {}".format(CODE_SIZE_NAME, name))
    return flags


def loosened(root, sha):
    """What the working tree loosens compared with the commit sha, one line each."""
    flags = []

    def pair(path):
        return at_base(root, sha, path), in_tree(root, path)

    old, new = pair(BASELINE)
    if old is not None and new is None:
        flags.append("{} was deleted".format(BASELINE))
    elif old is not None:
        base_files = tracked(root, sha)

        def files(file):
            path = entry_path(file)
            # lexists: a symbolic link left at the old path, even a broken one, is still there.
            return path in base_files, os.path.lexists(os.path.join(root, path))

        try:
            flags += baseline_loosened(parse_json(old, "the base's " + BASELINE), parse_json(new, BASELINE),
                                       "the base's " + BASELINE, files)
        except (ValueError, KeyError, TypeError, IndexError) as e:
            raise CannotRead("{}: {!r}".format(BASELINE, e))

    for path in LISTS:
        old, new = pair(path)
        if new is None:
            continue
        added = sorted(set(list_keys(new)) - set(list_keys(old or "")))
        if old is None and added:
            flags.append("{} is new, with {} line(s)".format(path, len(added)))
            continue
        for key in added:
            flags.append("{}: {} was added".format(os.path.basename(path), key))

    old, new = pair(SMOKE)
    if old is not None and new is None:
        flags.append("{} was deleted".format(SMOKE))
    elif old is not None:
        try:
            flags += smoke_loosened(parse_json(old, "the base's " + SMOKE), parse_json(new, SMOKE))
        except (AttributeError, TypeError) as e:
            raise CannotRead("{} does not have the shape of the smoke list: {!r}".format(SMOKE, e))

    old, new = pair(FLOORS)
    if old is not None and new is None:
        flags.append("{} was deleted".format(FLOORS))
    elif old is not None:
        try:
            flags += floors_loosened(parse_json(old, "the base's " + FLOORS), parse_json(new, FLOORS))
        except (AttributeError, TypeError) as e:
            raise CannotRead("{} does not have the shape of the floors: {!r}".format(FLOORS, e))

    old, new = pair(BANNED)
    if old is not None:
        for key in sorted(banned_keys(old) - banned_keys(new or "")):
            flags.append("BannedSymbols.txt: {} is no longer banned".format(key))

    old, new = pair(REGRESSION)
    if old is not None and new is None:
        flags.append("{} was deleted".format(REGRESSION))
    elif new is not None:
        try:
            flags += regression_loosened(parse_json(old, "the base's " + REGRESSION, strict=True) if old is not None
                                         else {}, parse_json(new, REGRESSION, strict=True))
        except (AttributeError, TypeError, ValueError) as e:
            raise CannotRead("{} does not have the shape of the benchmark baseline: {!r}".format(REGRESSION, e))

    old, new = pair(PLAYER_FLOOR)
    if old is not None and new is None:
        flags.append("{} was deleted".format(PLAYER_FLOOR))
    elif new is not None:
        try:
            flags += player_floor_loosened(parse_json(old, "the base's " + PLAYER_FLOOR, strict=True) if old is not None
                                           else {}, parse_json(new, PLAYER_FLOOR, strict=True))
        except (AttributeError, TypeError, ValueError) as e:
            raise CannotRead("{} does not have the shape of the players' noise floor: {!r}".format(PLAYER_FLOOR, e))

    old, new = pair(CODE_SIZE)
    if old is not None and new is None:
        flags.append("{} was deleted".format(CODE_SIZE))
    elif new is not None:
        try:
            flags += code_size_loosened(parse_json(old, "the base's " + CODE_SIZE, strict=True) if old is not None
                                        else None, parse_json(new, CODE_SIZE, strict=True))
        except (AttributeError, TypeError, ValueError) as e:
            raise CannotRead("{} does not have the shape of the code-size budget: {!r}".format(CODE_SIZE, e))

    old, new = pair(BUILD_REGIONS)
    if old is not None and new is None:
        flags.append("{} was deleted".format(BUILD_REGIONS))
    elif old is not None:
        old_allowed = unity_region_allowed_files(old, "the base's " + BUILD_REGIONS, check_guards=False)
        new_allowed = unity_region_allowed_files(new, BUILD_REGIONS, check_guards=True)
        for item in sorted(new_allowed - old_allowed):
            flags.append("BuildRegions.cs: {} was added to UnityRegionAllowedFiles "
                         "(code inside #if UNITY_5_3_OR_NEWER is not compiled by .NET gates 2 to 4)".format(item))

    base_paths = tracked(root, sha)
    tree_paths = tracked(root)
    base_cache = at_base_many(root, sha, sorted(p for p in base_paths
                                                if is_config(p) or is_msbuild(p) or is_ruleset_or_rsp(p)))
    tree_cache = {}

    def read_base(p):
        if p not in base_cache:
            base_cache[p] = at_base(root, sha, p) if p in base_paths else None
        return base_cache[p]

    def read_tree(p):
        if p not in tree_cache:
            tree_cache[p] = in_tree(root, p) if p in tree_paths else None
        return tree_cache[p]

    base_msbuild, base_ruleset_rsp, base_projects, base_imports = watched_build_files(
        base_paths, read_base, "the base", require_non_empty=(BANNED in base_paths))
    tree_msbuild, tree_ruleset_rsp, tree_projects, tree_imports = watched_build_files(
        tree_paths, read_tree, "the working tree",
        require_non_empty=(BANNED in tree_paths and BANNED not in base_paths),
        seed_projects=base_projects, extra_roots=base_msbuild)

    watched_analyzer_paths = ({p for p in base_paths | tree_paths if is_config(p)}
                              | base_msbuild | tree_msbuild | base_ruleset_rsp | tree_ruleset_rsp)
    for path in sorted(watched_analyzer_paths):
        flags += analyzer_loosened(path, read_base(path), read_tree(path))

    projects = base_projects | tree_projects
    for path in sorted(implicit_import_files(base_paths | tree_paths, projects)):
        if read_base(path) != read_tree(path):
            flags.append("{}: was {} (MSBuild imports it into an analyzed project without an <Import>, outside the "
                         "watched build files)".format(path, "added" if read_base(path) is None else
                                                       "deleted" if read_tree(path) is None else "changed"))
    all_paths = base_paths | tree_paths
    for proj in sorted(projects):
        flags += project_locks_loosened(proj, all_paths, read_base, read_tree)
    for path in sorted(nuget_config_files(all_paths, projects)):
        old, new = read_base(path), read_tree(path)
        then = nuget_folders(old, "the base's " + path) if old is not None else set()
        now = nuget_folders(new, path) if new is not None else set()
        for kind, value in sorted(now - then):
            flags.append("{}: {} `{}` was added or changed (the restore can take the banned-API analyzer from a package "
                         "folder of the repository, where its hash marker passes the locked restore without its "
                         "DLLs)".format(path, kind, value))
    closures = [(p, project_files(p, base_imports, base_paths) if p in base_paths else None,
                 project_files(p, tree_imports, tree_paths)) for p in sorted(tree_projects)]
    more, path_names = path_properties_loosened(base_msbuild | tree_msbuild, read_base, read_tree, closures)
    flags += more
    flags += package_files_added(base_paths, tree_paths)
    names_re = workflow_switches(path_names)
    for path in sorted(p for p in all_paths if is_workflow(p)):
        flags += workflow_loosened(path, read_base(path), read_tree(path), names_re)
    return flags


# --- The open PRs on a commit, and a fresh merge -----------------------------------------------------------------

def json_values(text_, what="the pull request list"):
    """Every JSON value of text_, one after the other (gh api --paginate writes one array per page).

    Fails closed on a text with no value at all (#237): the API prints [] when no PR is open, so an empty file means
    the listing printed nothing, and reading it as "no open PR" would skip the required check."""
    if not text_.strip():
        if what == "the pull request list":
            raise CannotRead("the pull request list is empty: the API printed nothing, not even [] (no open PR)")
        raise CannotRead("{} is empty".format(what))
    decoder, k, values = json.JSONDecoder(), 0, []
    while True:
        while k < len(text_) and text_[k].isspace():
            k += 1
        if k >= len(text_):
            return values
        try:
            value, k = decoder.raw_decode(text_, k)
        except ValueError as e:
            raise CannotRead("{} is not JSON: {}".format(what, e))
        values.append(value)


def is_pr_number(value):
    """A whole number that is not a JSON true or false (bool is an int in Python, #237)."""
    return isinstance(value, int) and not isinstance(value, bool)


def open_prs(pulls_text, head_sha):
    """[{number, labels}] of the open PRs into develop whose head is head_sha, a later copy of a PR winning.

    Fails closed on an entry that is not a pull request as the API lists it (#237, #161): missing or invalid number,
    state, labels, head.sha, or base.ref. And on a text without a list (the review of #240): the listing prints a
    list, [] when no PR is open, so a listing that printed nothing plus the event's PR, which the workflow appends,
    is not the list of open PRs."""
    if not isinstance(head_sha, str) or not head_sha:
        raise CannotRead("head_sha is empty")
    latest = {}
    values = json_values(pulls_text)
    for value in values:
        for pr in value if isinstance(value, list) else [value]:
            if not isinstance(pr, dict) or not is_pr_number(pr.get("number")):
                raise CannotRead("the pull request list has an entry without a number: {!r}".format(pr)[:300])
            number = pr["number"]
            if not isinstance(pr.get("state"), str) or not pr["state"]:
                raise CannotRead("PR #{} has no valid state: {!r}".format(number, pr.get("state"))[:300])
            head = pr.get("head")
            if not isinstance(head, dict) or not isinstance(head.get("sha"), str) or not head["sha"]:
                raise CannotRead("PR #{} has no valid head.sha: {!r}".format(number, head)[:300])
            base = pr.get("base")
            if not isinstance(base, dict) or not isinstance(base.get("ref"), str) or not base["ref"]:
                raise CannotRead("PR #{} has no valid base.ref: {!r}".format(number, base)[:300])
            labels = pr.get("labels", [])
            if not isinstance(labels, list) or not all(
                    isinstance(lab, dict) and isinstance(lab.get("name"), str) for lab in labels):
                raise CannotRead("the labels of #{} cannot be read: {!r}".format(number, labels)[:300])
            latest[number] = pr
    if not any(isinstance(value, list) for value in values):
        raise CannotRead("the pull request list has no list of the open pull requests, only {} pull request(s) "
                         "fetched on their own: the listing prints a list ([] when none is open), so its answer is "
                         "missing".format(len(values)))
    return [{"number": number, "labels": sorted(lab["name"] for lab in pr.get("labels", []))}
            for number, pr in sorted(latest.items())
            if pr["state"] == "open" and pr["head"]["sha"] == head_sha and pr["base"]["ref"] == BASE_BRANCH]


def read_prs(text_):
    prs = parse_json(text_ or "", "--prs")
    if not isinstance(prs, list) or not prs or not all(
            isinstance(pr, dict) and is_pr_number(pr.get("number")) and isinstance(pr.get("labels"), list)
            and all(isinstance(lab, str) for lab in pr["labels"]) for pr in prs):
        raise CannotRead("--prs is not a non-empty list that --list-prs writes: {!r}".format(text_)[:300])
    return prs


def merge_into_base(root, head_sha):
    """Merges head_sha into the tip of develop as origin has it now; returns that tip. Changes the working tree."""
    fetched = git(root, "fetch", "-q", "--no-tags", "origin",
                  "+refs/heads/{0}:refs/remotes/origin/{0}".format(BASE_BRANCH))
    if fetched.returncode != 0:
        raise CannotRead("git fetch origin {}: {}".format(BASE_BRANCH, fetched.stderr.strip()))
    tip = resolve(root, "refs/remotes/origin/" + BASE_BRANCH)
    if git(root, "cat-file", "-e", head_sha + "^{commit}").returncode != 0:
        git(root, "fetch", "-q", "--no-tags", "origin", head_sha)  # a re-run whose merge commit is gone, say
    head = resolve(root, head_sha)
    for args in (["checkout", "-q", "--detach", tip], IDENTITY + ["merge", "-q", "--no-ff", "--no-edit", head]):
        done = git(root, *args)
        if done.returncode != 0:
            git(root, "merge", "--abort")
            raise CannotRead("{} does not merge cleanly into {} {} ({}); merge {} into the branch".format(
                head_sha[:12], BASE_BRANCH, tip[:12], (done.stdout + done.stderr).strip().splitlines()[-1:],
                BASE_BRANCH))
    return tip


# --- Who allowed it ----------------------------------------------------------------------------------------------

REVIEW_APPROVAL_STATES = ("APPROVED", "COMMENTED")
WRITER_PERMISSIONS = ("write", "maintain", "admin")


def gh_api(endpoint, paginate=False):
    """Calls `gh api [--paginate] <endpoint>` and returns stdout; raises CannotRead on failure."""
    cmd = ["gh", "api"] + (["--paginate"] if paginate else []) + [endpoint]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        raise CannotRead("gh api{} {} failed: {}".format(" --paginate" if paginate else "", endpoint,
                                                         (r.stderr or r.stdout).strip()))
    return r.stdout


def approval_line_for(head_sha, label=LABEL):
    return "Approve {} for {}".format(label, head_sha)


def review_body_approves(body, head_sha, label=LABEL):
    """Whether the first line of a review body is the exact case-sensitive approval line
    `Approve <label> for <40-hex head_sha>` after splitting on LF only, stripping one trailing CR,
    rejecting 4+ leading spaces (Markdown indented code block), and trimming spaces (#161)."""
    if not isinstance(body, str) or not body:
        return False
    if not isinstance(head_sha, str) or not COMMIT.fullmatch(head_sha):
        return False
    first = body.split("\n", 1)[0]
    if first.endswith("\r"):
        first = first[:-1]
    if first.startswith("    "):
        return False
    return first.strip(" ") == approval_line_for(head_sha, label)


def user_permission(repo, login):
    """Repository permission string ('admin', 'maintain', 'write', 'read', 'none') for `login`.

    An unknown login (HTTP 404) counts as 'none' (unauthorized); any other API error fails closed (CannotRead)."""
    quoted = urllib.parse.quote(login, safe="")
    endpoint = "repos/{}/collaborators/{}/permission".format(repo, quoted)
    try:
        raw = gh_api(endpoint)
    except CannotRead as e:
        msg = str(e)
        if "HTTP 404" in msg or ("404" in msg and "Not Found" in msg):
            return "none"
        raise
    data = parse_json(raw, "collaborator permission for {}".format(login))
    if not isinstance(data, dict) or not isinstance(data.get("permission"), str):
        raise CannotRead("collaborator permission response for {} has no 'permission' string: {!r}".format(
            login, data)[:300])
    return data["permission"]


def check_review_approval(reviews_text, pr_number, head_sha, permission_of, label=LABEL):
    """Decides whether PR #pr_number has a commit-bound approval review for `head_sha` (#161).

    Approval holds only when a non-dismissed review (state APPROVED or COMMENTED) has `commit_id == head_sha`,
    its first line is `Approve <label> for <40-hex head_sha>`,
    and its author has write, maintain, or admin permission on the repository.

    Returns (approved: bool, detail: str). Raises CannotRead on unreadable JSON or permission lookup errors.
    """
    if not isinstance(head_sha, str) or not COMMIT.fullmatch(head_sha):
        raise CannotRead("PR #{} head_sha is not a 40-hex commit SHA: {!r}".format(pr_number, head_sha))
    pages = json_values(reviews_text, what="PR #{} reviews response".format(pr_number))
    reviews = []
    for page in pages:
        if not isinstance(page, list):
            raise CannotRead("PR #{} reviews page is not a JSON list".format(pr_number))
        for review in page:
            if not isinstance(review, dict) or not isinstance(review.get("state"), str):
                raise CannotRead("PR #{} reviews response contains an invalid entry: {!r}".format(pr_number, review)[:300])
            reviews.append(review)

    permissions = {}
    stale_commits = []
    dismissed_on_head = 0
    changes_requested_on_head = 0
    unauthorized = []

    for review in reviews:
        state = review["state"]
        commit_id = review.get("commit_id")
        body = review.get("body")
        body_ok = review_body_approves(body, head_sha, label)
        if state == "DISMISSED":
            if commit_id == head_sha and body_ok:
                dismissed_on_head += 1
            continue
        if state == "CHANGES_REQUESTED":
            if commit_id == head_sha and body_ok:
                changes_requested_on_head += 1
            continue
        if state not in REVIEW_APPROVAL_STATES:
            continue
        if commit_id != head_sha:
            if isinstance(commit_id, str) and COMMIT.fullmatch(commit_id) and (
                    body_ok or review_body_approves(body, commit_id, label)):
                stale_commits.append(commit_id[:12])
            continue
        if not body_ok:
            continue
        user = review.get("user")
        login = user.get("login") if isinstance(user, dict) else None
        if not isinstance(login, str) or not login:
            unauthorized.append(("ghost", "none"))
            continue
        if login not in permissions:
            permissions[login] = permission_of(login)
        perm = permissions[login]
        if perm in WRITER_PERMISSIONS:
            return True, "review {} by @{} ({}) on commit {}".format(review.get("id", "?"), login, perm, head_sha[:12])
        unauthorized.append((login, perm))

    reasons = []
    if unauthorized:
        who = ", ".join("@{} ({})".format(u, p) for u, p in unauthorized)
        reasons.append("review(s) on head {} by user(s) without write/maintain/admin access: {}".format(head_sha[:12], who))
    if dismissed_on_head:
        reasons.append("{} matching review(s) on head {} were dismissed".format(dismissed_on_head, head_sha[:12]))
    if changes_requested_on_head:
        reasons.append("{} review(s) on head {} requested changes".format(changes_requested_on_head, head_sha[:12]))
    if stale_commits:
        reasons.append("only earlier commit(s) {} had an approval review (head is now {})".format(
            ", ".join(sorted(set(stale_commits))), head_sha[:12]))
    suffix = " ({})".format("; ".join(reasons)) if reasons else ""
    line_to_paste = approval_line_for(head_sha, label)
    return False, (
        "PR #{} has no non-dismissed review by a maintainer (write/maintain/admin) on head {} whose first line is "
        "`{}`{}; review Ratchet's summary for head {} and submit a COMMENT or APPROVE review with `{}` as its "
        "first line"
    ).format(pr_number, head_sha[:12], line_to_paste, suffix, head_sha[:12], line_to_paste)


def review_approval(repo, pr_number, head_sha, label=LABEL):
    """Fetches PR #pr_number's paginated reviews and checks commit-bound approval for `head_sha` (#161)."""
    reviews_text = gh_api("repos/{}/pulls/{}/reviews?per_page=100".format(repo, pr_number), paginate=True)
    return check_review_approval(reviews_text, pr_number, head_sha,
                                 lambda login: user_permission(repo, login), label=label)


def labelled_pr(repo, sha, label=LABEL):
    """(number, labelled, head_sha) of the merged PR whose merge commit is sha, or None. Raises CannotRead."""
    raw = gh_api("repos/{}/commits/{}/pulls?per_page=100".format(repo, sha), paginate=True)
    for page in json_values(raw, what="merged pull requests for {}".format(sha[:12])):
        if not isinstance(page, list):
            raise CannotRead("commits/{}/pulls response is not a JSON list".format(sha[:12]))
        for pr in page:
            if not isinstance(pr, dict) or not is_pr_number(pr.get("number")):
                raise CannotRead("commits/{}/pulls contains an invalid entry: {!r}".format(sha[:12], pr)[:300])
            if pr.get("merged_at") and pr.get("merge_commit_sha") == sha:
                labels = pr.get("labels")
                if not isinstance(labels, list) or not all(
                        isinstance(lab, dict) and isinstance(lab.get("name"), str) for lab in labels):
                    raise CannotRead("PR #{} labels cannot be read".format(pr["number"]))
                head = pr.get("head")
                head_sha = head.get("sha") if isinstance(head, dict) else None
                if not isinstance(head_sha, str) or not head_sha:
                    raise CannotRead("merged PR #{} has no valid head.sha".format(pr["number"]))
                return pr["number"], label in [lab["name"] for lab in labels], head_sha
    return None


def list_prs(args):
    try:
        with open(args.pulls, encoding="utf-8") as fh:
            prs = open_prs(fh.read(), args.list_prs)
    except (OSError, CannotRead) as e:
        print("::error title=Ratchet::cannot list the open pull requests: {}".format(e))
        return 2
    for pr in prs:
        print("PR #{} into {}, labels {}".format(pr["number"], BASE_BRANCH, pr["labels"]))
    print("{} open PR(s) into {} with head {}".format(len(prs), BASE_BRANCH, args.list_prs[:12]))
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as fh:
            fh.write("prs={}\ncount={}\n".format(json.dumps(prs, separators=(",", ":")), len(prs)))
    return 0


def main(argv=None, lookup=labelled_pr, approval=review_approval):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    mode = p.add_mutually_exclusive_group(required=True)
    mode.add_argument("--base-ref")
    mode.add_argument("--judge-head", metavar="HEAD_SHA")
    mode.add_argument("--list-prs", metavar="HEAD_SHA")
    p.add_argument("--prs", metavar="JSON")
    p.add_argument("--pulls", metavar="FILE")
    p.add_argument("--github-output", metavar="FILE")
    p.add_argument("--root", default=".")
    p.add_argument("--allow-loosening", metavar="WHY")
    p.add_argument("--allow-if-merged-pr-labelled", metavar="SHA")
    p.add_argument("--repo", default=os.environ.get("GITHUB_REPOSITORY", "kwan3854/Unity-NOPE"))
    p.add_argument("--summary")
    args = p.parse_args(argv)
    if args.list_prs is not None:
        if not args.pulls:
            p.error("--list-prs needs --pulls")
        return list_prs(args)
    root = os.path.abspath(args.root)
    out = ["## Ratchet", ""]
    prs = []
    unlabelled = []
    try:
        if args.judge_head is not None:
            prs = read_prs(args.prs)
            sha = merge_into_base(root, args.judge_head)
            compared = "{} merged into {}".format(args.judge_head[:12], BASE_BRANCH)
            unlabelled = [pr["number"] for pr in prs if LABEL not in pr["labels"]]
            names = ", ".join("#{}".format(pr["number"]) for pr in prs)
        else:
            sha = resolve(root, args.base_ref)
            compared = args.base_ref
        flags = loosened(root, sha)
    except CannotRead as e:
        print("::error title=Ratchet::cannot compare the gate files with the base: {}".format(e))
        write(args.summary, out + ["The ratchet failed closed: {}".format(e)])
        return 2
    if args.judge_head is not None:
        out.append("Merged {} into {} ({}) and compared the merge with that tip; open PRs on the head: {}.".format(
            args.judge_head[:12], BASE_BRANCH, sha[:12], names))
    else:
        out.append("Compared the working tree with {} ({}).".format(args.base_ref, sha[:12]))
    if not flags:
        print("ratchet: nothing loosened (compared with {} {})".format(compared, sha[:12]))
        write(args.summary, out + ["", "No gate is loosened."])
        return 0
    allowed = args.allow_loosening
    unapproved_reasons = []
    if args.judge_head is not None:
        for number in unlabelled:
            print("::error title=Ratchet::the pull request #{} does not carry the label {}".format(number, LABEL))
        if not unlabelled:
            details = []
            try:
                for pr in prs:
                    ok, detail = approval(args.repo, pr["number"], args.judge_head, LABEL)
                    if ok:
                        details.append("#{} ({})".format(pr["number"], detail))
                    else:
                        unapproved_reasons.append(detail)
                        print("::error title=Ratchet::{}".format(detail))
            except CannotRead as e:
                print("::error title=Ratchet::cannot verify {} approval for head {}: {}".format(
                    LABEL, args.judge_head[:12], e))
                write(args.summary, out + ["", "The ratchet failed closed while checking {} approval: {}".format(LABEL, e)])
                return 2
            if not unapproved_reasons:
                allowed = "{} carr{} the label {} and commit-bound review for head {} ({})".format(
                    names, "ies" if len(prs) == 1 else "y", LABEL, args.judge_head[:12], "; ".join(details))
    elif not allowed and args.allow_if_merged_pr_labelled:
        try:
            found = lookup(args.repo, args.allow_if_merged_pr_labelled)
        except (CannotRead, RuntimeError, ValueError) as e:
            print("::error title=Ratchet::cannot find the pull request of {}: {}".format(args.allow_if_merged_pr_labelled, e))
            write(args.summary, out + ["", "The ratchet failed closed while looking up {}: {}".format(
                args.allow_if_merged_pr_labelled[:12], e)])
            return 2
        if found and found[1]:
            if len(found) < 3 or not isinstance(found[2], str) or not found[2]:
                msg = "merged pull request #{} has no head SHA to verify commit-bound review".format(found[0])
                print("::error title=Ratchet::{}".format(msg))
                write(args.summary, out + ["", "The ratchet failed closed: {}".format(msg)])
                return 2
            pr_number, _, pr_head = found[0], found[1], found[2]
            try:
                ok, detail = approval(args.repo, pr_number, pr_head, LABEL)
            except CannotRead as e:
                print("::error title=Ratchet::cannot verify {} review on merged PR #{}: {}".format(LABEL, pr_number, e))
                write(args.summary, out + ["", "The ratchet failed closed while checking {} review on #{}: {}".format(
                    LABEL, pr_number, e)])
                return 2
            if ok:
                allowed = "the merged pull request #{} carries the label {} and {}".format(pr_number, LABEL, detail)
            else:
                unapproved_reasons.append(detail)
                print("::error title=Ratchet::{}".format(detail))
        elif found:
            print("::error title=Ratchet::the merged pull request #{} does not carry the label {}".format(found[0], LABEL))
        else:
            print("::error title=Ratchet::no merged pull request has {} as its merge commit, so nothing allowed the "
                  "loosening".format(args.allow_if_merged_pr_labelled))
    kind = "warning" if allowed else "error"
    for line in flags:
        print("::{} title=Ratchet ({})::{}".format(kind, "allowed" if allowed else "loosened", line))
    if allowed:
        verdict = "{} change(s) loosen a gate, allowed: {}.".format(len(flags), allowed)
    elif unapproved_reasons and args.judge_head is not None:
        line_to_paste = approval_line_for(args.judge_head, LABEL)
        verdict = ("{} change(s) loosen a gate, and head {} has no commit-bound approval review ({}). "
                   "Read the list below, submit a COMMENT or APPROVE review with `{}` as its first line on head {}, "
                   "and keep {} on the PR (CONTRIBUTING.md).".format(
                       len(flags), args.judge_head[:12], "; ".join(unapproved_reasons), line_to_paste,
                       args.judge_head[:12], LABEL))
    elif unapproved_reasons and args.allow_if_merged_pr_labelled:
        verdict = ("{} change(s) loosen a gate, and the merged pull request has no commit-bound approval review ({}). "
                   "Submit a review with the exact approval line as its first line on the merged PR and re-run this "
                   "job, or revert the change (CONTRIBUTING.md).".format(len(flags), "; ".join(unapproved_reasons)))
    elif args.allow_if_merged_pr_labelled:
        verdict = ("{} change(s) loosen a gate, and no merged pull request with the label {} and a commit-bound review "
                   "brought them (CONTRIBUTING.md). Approval added to a merged pull request does not run this check "
                   "again: add it, then re-run this job, or revert the change.".format(len(flags), LABEL))
    else:
        exact_hint = ("`{}`".format(approval_line_for(args.judge_head, LABEL))
                      if args.judge_head is not None else "`Approve {} for <40-hex head sha>`".format(LABEL))
        verdict = ("{} change(s) loosen a gate. Each needs a maintainer's approval: read Ratchet's summary on the head "
                   "commit, submit a COMMENT or APPROVE review with {} as its first line, and add the label {} on the "
                   "pull request (CONTRIBUTING.md); either event runs this check again.".format(
                       len(flags), exact_hint, LABEL))
    print("ratchet: " + verdict)
    write(args.summary, out + ["", verdict, ""] + ["- " + line for line in flags])
    return 0 if allowed else 1


def write(path, lines):
    if path:
        with open(path, "a", encoding="utf-8") as fh:
            fh.write("\n".join(lines) + "\n")


if __name__ == "__main__":
    sys.exit(main())
