using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NOPE.TestKit;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>One row of a table of docs/testing/allocation-baseline.md.</summary>
    public sealed class BaselineRow
    {
        public string Member;
        public string Path;
        public string Note = string.Empty;

        /// <summary>Column name to cell text; a column without an entry is printed as <see cref="BaselineDocument.NotMeasured"/>.</summary>
        public readonly Dictionary<string, string> Cells = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    /// <summary>
    /// One line of "Where the Unity columns come from": the run that wrote a Unity column of one table. Every
    /// cell of that column in that table is from this run: a run that records a table replaces the column there.
    /// </summary>
    public sealed class BaselineSource
    {
        public string Column;
        public string Table;
        public string Unity;
        public string Backend;
        public string Run;
        public string System;
        public string Commit;
        public string Date;
        public string Rows;
    }

    /// <summary>One table: a part of the API in one flavor.</summary>
    public sealed class BaselineSection
    {
        public string Title;

        /// <summary>The runtime columns, between "Path" and "Notes": the .NET columns first, then the Unity columns by name.</summary>
        public readonly List<string> Columns = new List<string>();

        public readonly List<BaselineRow> Rows = new List<BaselineRow>();

        public BaselineRow Find(string member, string path)
        {
            foreach (var row in Rows)
                if (row.Member == member && row.Path == path) return row;
            return null;
        }

        /// <summary>Adds a Unity column at its place (after the .NET columns, Unity columns in ordinal order).</summary>
        public void AddColumn(string column)
        {
            if (Columns.Contains(column)) return;
            var at = Columns.Count;
            for (var i = 0; i < Columns.Count; i++)
            {
                if (BaselineDocument.IsDotNetColumn(Columns[i])) continue;
                if (string.CompareOrdinal(column, Columns[i]) < 0)
                {
                    at = i;
                    break;
                }
            }

            Columns.Insert(at, column);
        }
    }

    /// <summary>
    /// docs/testing/allocation-baseline.md. The text is a function of this model: <see cref="Parse"/> of
    /// <see cref="Render"/> gives the same model, and rendering an unchanged model gives the same bytes. So a
    /// run on .NET (which knows every case and its .NET numbers) and a run in Unity (which knows what it
    /// measured there) can both rewrite the file without disturbing the other's columns.
    /// </summary>
    public sealed class BaselineDocument
    {
        public const string NotMeasured = "–";
        public const string DotNet8 = ".NET 8";
        public const string DotNet9 = ".NET 9";
        public const string ExemptionsTitle = "Members without a measurement";
        public const string SourcesTitle = "Where the Unity columns come from";

        private const string MemberHeader = "Member";

        public readonly List<BaselineSection> Sections = new List<BaselineSection>();

        /// <summary>The lines under <see cref="ExemptionsTitle"/>, kept as they are (only .NET knows the list).</summary>
        public readonly List<string> Exemptions = new List<string>();

        /// <summary>The runs that wrote the Unity columns, one per column and table.</summary>
        public readonly List<BaselineSource> Sources = new List<BaselineSource>();

        public static bool IsDotNetColumn(string column)
        {
            return column.StartsWith(".NET", StringComparison.Ordinal);
        }

        /// <summary>
        /// The runtime whose expectations a Unity column holds. Editor and player share a column, and where the
        /// two differ (Unity 7 on CoreCLR) the column has the number of the player.
        /// </summary>
        public static On RuntimeOf(string column)
        {
            if (column.EndsWith(" IL2CPP", StringComparison.Ordinal)) return On.Il2Cpp;
            if (column.EndsWith(" CoreCLR", StringComparison.Ordinal)) return On.CoreClrPlayer;
            if (column.EndsWith(" Mono (debug C#)", StringComparison.Ordinal)) return On.MonoDebug;
            return column.EndsWith(" Mono", StringComparison.Ordinal) ? On.Mono : On.None;
        }

        /// <summary>
        /// True when a cell of a Unity column says the opposite of what the case expects on that runtime
        /// (allocation or none): the cell is older than the case, so it is not kept.
        /// </summary>
        public static bool IsStale(string cell, bool expectedToAllocate)
        {
            return cell != NotMeasured && (cell != "0") != expectedToAllocate;
        }

        public BaselineSection Find(string title)
        {
            foreach (var section in Sections)
                if (section.Title == title) return section;
            return null;
        }

        public BaselineSource FindSource(string column, string table)
        {
            foreach (var source in Sources)
                if (source.Column == column && source.Table == table) return source;
            return null;
        }

        /// <summary>Replaces the line of the same column and table.</summary>
        public void SetSource(BaselineSource source)
        {
            Sources.RemoveAll(s => s.Column == source.Column && s.Table == source.Table);
            Sources.Add(source);
        }

        public static BaselineDocument Parse(string text)
        {
            var document = new BaselineDocument();
            BaselineSection section = null;
            var inExemptions = false;
            var inSources = false;
            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.TrimEnd();
                if (line.StartsWith("## ", StringComparison.Ordinal))
                {
                    var title = line.Substring(3);
                    inExemptions = title == ExemptionsTitle;
                    inSources = title == SourcesTitle;
                    section = null;
                    if (IndexOf(Allocation.Sections.All, title) >= 0)
                    {
                        section = new BaselineSection { Title = title };
                        document.Sections.Add(section);
                    }

                    continue;
                }

                if (inExemptions)
                {
                    if (line.Length > 0) document.Exemptions.Add(line);
                    continue;
                }

                if (inSources)
                {
                    if (!line.StartsWith("|", StringComparison.Ordinal)) continue;
                    var parts = SplitRow(line);
                    if (parts[0] == SourceHeaders[0] || parts[0].StartsWith("---", StringComparison.Ordinal)) continue;
                    if (parts.Count != SourceHeaders.Length) throw new FormatException("allocation-baseline.md, " + SourcesTitle + ": not a line of the table: " + line);
                    document.Sources.Add(new BaselineSource
                    {
                        Column = parts[0],
                        Table = parts[1],
                        Unity = parts[2],
                        Backend = parts[3],
                        Run = parts[4],
                        System = parts[5],
                        Commit = parts[6],
                        Date = parts[7],
                        Rows = parts[8],
                    });
                    continue;
                }

                if (section == null || !line.StartsWith("|", StringComparison.Ordinal)) continue;

                var cells = SplitRow(line);
                if (cells.Count < 3) throw new FormatException("allocation-baseline.md, " + section.Title + ": not a table row: " + line);
                if (cells[0] == MemberHeader)
                {
                    for (var i = 2; i < cells.Count - 1; i++) section.Columns.Add(cells[i]);
                    continue;
                }

                if (cells[0].StartsWith("---", StringComparison.Ordinal)) continue;
                if (cells.Count != section.Columns.Count + 3)
                {
                    throw new FormatException("allocation-baseline.md, " + section.Title + ": a row with " + cells.Count + " cells under " + (section.Columns.Count + 3) + " headers: " + line);
                }

                var row = new BaselineRow { Member = cells[0].Trim('`'), Path = cells[1], Note = cells[cells.Count - 1] };
                for (var i = 0; i < section.Columns.Count; i++) row.Cells[section.Columns[i]] = cells[i + 2];
                section.Rows.Add(row);
            }

            return document;
        }

        public string Render()
        {
            var text = new StringBuilder();
            foreach (var line in Preamble) text.Append(line).Append('\n');
            text.Append('\n').Append("## ").Append(SourcesTitle).Append('\n').Append('\n');
            foreach (var line in SourcesIntro) text.Append(line).Append('\n');
            text.Append('\n');
            if (Sources.Count == 0)
            {
                text.Append("No Unity column has been recorded.").Append('\n');
            }
            else
            {
                text.Append("| ").Append(string.Join(" | ", SourceHeaders)).Append(" |").Append('\n');
                text.Append("|").Append(string.Concat(System.Linq.Enumerable.Repeat(" --- |", SourceHeaders.Length - 1))).Append(" ---: |").Append('\n');
                foreach (var source in SortedSources())
                {
                    text.Append("| ").Append(string.Join(" | ", new[]
                    {
                        source.Column, source.Table, source.Unity, source.Backend, source.Run, source.System, source.Commit, source.Date, source.Rows,
                    })).Append(" |").Append('\n');
                }
            }

            foreach (var title in Allocation.Sections.All)
            {
                var section = Find(title);
                if (section == null) continue;
                text.Append('\n').Append("## ").Append(title).Append('\n').Append('\n');
                text.Append(Intro(section)).Append('\n').Append('\n');

                text.Append("| ").Append(MemberHeader).Append(" | Path |");
                foreach (var column in section.Columns) text.Append(' ').Append(column).Append(" |");
                text.Append(" Notes |").Append('\n');
                text.Append("| --- | --- |");
                foreach (var unused in section.Columns) text.Append(" ---: |");
                text.Append(" --- |").Append('\n');

                foreach (var row in section.Rows)
                {
                    text.Append("| `").Append(row.Member).Append("` | ").Append(row.Path).Append(" |");
                    foreach (var column in section.Columns)
                    {
                        text.Append(' ').Append(row.Cells.TryGetValue(column, out var cell) ? cell : NotMeasured).Append(" |");
                    }

                    text.Append(row.Note.Length == 0 ? " |" : " " + row.Note + " |").Append('\n');
                }
            }

            text.Append('\n').Append("## ").Append(ExemptionsTitle).Append('\n').Append('\n');
            foreach (var line in Exemptions) text.Append(line).Append('\n');
            return text.ToString();
        }

        /// <summary>What a measurement looks like in a cell: bytes per call, or "alloc" where the runtime does not count bytes.</summary>
        public static string Cell(AllocMeasurement measured)
        {
            if (!measured.Allocated) return "0";
            if (!measured.HasBytes) return "alloc";
            var perCall = measured.BytesPerCall;
            return perCall >= 0
                ? perCall.ToString(CultureInfo.InvariantCulture)
                : "~" + (measured.TotalBytes / measured.Calls).ToString(CultureInfo.InvariantCulture);
        }

        private static string Intro(BaselineSection section)
        {
            var members = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in section.Rows)
                if (!row.Member.StartsWith("(", StringComparison.Ordinal)) members.Add(row.Member);
            var count = members.Count.ToString(CultureInfo.InvariantCulture) + " members, " + section.Rows.Count.ToString(CultureInfo.InvariantCulture) + " rows. ";
            switch (section.Title)
            {
                case Allocation.Sections.Sync:
                    return count + "Callbacks capture nothing; the payload is an `int`, the error a `string` that exists before the call.";
                case Allocation.Sections.UniTask:
                    return count + "Every input task is already completed and every callback returns a completed task, so the call "
                        + "completes synchronously. A completed `UniTask<T>` is a struct around its value: the inputs cost nothing.";
                case Allocation.Sections.Awaitable:
                    return count + "The same calls as in the UniTask table. On .NET the code runs against the `Awaitable` double of the test "
                        + "suite, which allocates every `Awaitable`: the .NET columns are the cost of the double plus the library's, and the "
                        + "rows in parentheses are what the inputs alone cost there. Unity takes an `Awaitable` from a pool, so its columns "
                        + "show what the library allocates.";
                case Allocation.Sections.UniTaskPending:
                case Allocation.Sections.AwaitablePending:
                    return count + "One overload per family, called on an input that is still pending and completed afterwards. .NET only, "
                        + "recorded as a baseline and not expected to be zero: the number includes the test's manual source, which the "
                        + "rows in parentheses show on its own.";
                case Allocation.Sections.AdapterError:
                    return count + "The error of the Unity adapters (#147), in every build. `NopeErrorKind` is an enum: its members are "
                        + "constants, which no call reads at run time, so it has no row. The row in parentheses compares two results whose "
                        + "error is a `NopeError`.";
                case Allocation.Sections.AdapterModules:
                    return count + "The synchronous members of the module adapters (#147), in a build with the module defines. On .NET, "
                        + "`JsonUtility` and `UnityWebRequest` are doubles of the test suite, and the rows in parentheses call the double "
                        + "directly: a member with their number adds nothing of its own. In Unity the numbers are the engine's and NOPE's "
                        + "together. `ToResult` reads a request that has finished; a request finishes in a later frame, which the suite "
                        + "does not wait for, so its test runs on .NET only and its Unity cells are not measured here: the release players "
                        + "of the code-size gate measure `ToResult` and the requests over frames, against the same calls by hand, in the "
                        + "gate's job summary on each pull request (#281; dotnet/benchmarks/HeadToHead/README.md). The Editor cannot "
                        + "measure them (#317).";
                case Allocation.Sections.AdapterUniTask:
                case Allocation.Sections.AdapterAwaitable:
                    return count + "One call that sends a request, which the `UnityWebRequest` double of .NET completes after the call, "
                        + "and its result read. The rows in parentheses make the same request by hand. .NET only: in Unity a request "
                        + "completes in a later frame, and the suite measures calls that complete within one frame, so Unity does not "
                        + "compile the test. The release players of the code-size gate measure the requests over frames, Mono and "
                        + "IL2CPP, against the same request by hand, in the gate's job summary on each pull request (#281; "
                        + "dotnet/benchmarks/HeadToHead/README.md). The Editor cannot measure them (#317).";
                default:
                    return count;
            }
        }

        private List<BaselineSource> SortedSources()
        {
            var sorted = new List<BaselineSource>(Sources);
            sorted.Sort((a, b) =>
            {
                var byColumn = string.CompareOrdinal(a.Column, b.Column);
                return byColumn != 0 ? byColumn : IndexOf(Allocation.Sections.All, a.Table).CompareTo(IndexOf(Allocation.Sections.All, b.Table));
            });
            return sorted;
        }

        private static List<string> SplitRow(string line)
        {
            var cells = new List<string>();
            var inner = line.Trim();
            inner = inner.Substring(1, inner.Length - (inner.EndsWith("|", StringComparison.Ordinal) ? 2 : 1));
            foreach (var cell in inner.Split('|')) cells.Add(cell.Trim());
            return cells;
        }

        private static int IndexOf(IReadOnlyList<string> list, string value)
        {
            for (var i = 0; i < list.Count; i++)
                if (list[i] == value) return i;
            return -1;
        }

        private static readonly string[] SourceHeaders =
        {
            "Column", "Table", "Unity", "Scripting backend", "Run", "System", "Commit", "Date (UTC)", "Rows",
        };

        private static readonly string[] SourcesIntro =
        {
            "One line per Unity column and table: the run that wrote it. Every cell of that column in that table is from",
            "that run, because a run replaces the column in the tables it measures, and a column without a line is not kept.",
            "**Commit** is the tree that was measured and **Rows** the number of cells the run wrote. The .NET columns have",
            "no line: every run on .NET measures them again and `Baseline_IsCurrent` compares them with this file.",
        };

        private static readonly string[] Preamble =
        {
            "# Allocation baseline",
            "",
            "<!-- Generated by the allocation suite (Assets/Tests/Suite/Allocation). Do not edit; see \"Regenerating\" below. -->",
            "",
            "What every public member of NOPE allocates on the managed heap **today**, per path, in bytes per call. The numbers",
            "are regression guards, not budgets: the allocation suite (#72) asserts each of them on every run, so a change that",
            "allocates more, or less, fails a test and has to change this file in the same commit.",
            "",
            "## How to read the tables",
            "",
            "- **Member** is the public signature; **Path** is the way through it (success or failure, value or none, ...).",
            "- A number is bytes per call, measured once over 64 calls in a row after 16 warm-up calls, for the calling",
            "  thread. `0` is asserted as zero: one allocation anywhere in the 64 calls fails it. Nothing is repeated.",
            "- **.NET 8**, **.NET 9**: `GC.GetAllocatedBytesForCurrentThread`, exact. The suite asserts the number to the byte,",
            "  per target framework where they differ.",
            "- **Unity** columns: the suite asserts *nothing* or *something*, and the number is recorded with it. Mono and",
            "  IL2CPP: whether the calling thread allocated is counted by a profiler recorder of that thread (one sample per",
            "  allocation, exact). The bytes come from the profiler counter \"GC Allocated In Frame\", which counts every",
            "  thread, so the number of a call that allocates is the smallest of repeated measurements and is a record, not",
            "  an assertion. CoreCLR: the counter of .NET. Object headers differ between runtimes, so the bytes differ where",
            "  the objects are the same. Where a Unity runtime allocates and .NET does not, or the other way round, the",
            "  Notes column says why.",
            "- Editor and player of one Unity version and scripting backend share a column: they run the same code, and the",
            "  suite passes with the same expectations in both. The table below says which of the two wrote the column.",
            "  Where the Notes column says that the editor differs from the player, the number is the player's.",
            "- Unity runs with optimized C# (editor: `-releaseCodeOptimization`; test players and the Mono jobs of CI:",
            "  `-optimize+`, added for the run only). Without it every `async` method allocates its state machine, and an",
            "  optimized run that loses `-optimize+` fails at once.",
            "- **Unity 6000.0 Mono (debug C#)** is the same Mono editor compiled without C# optimizations",
            "  (`-debugCodeOptimization` and `NOPE_DEBUG_CODE`, matching an Editor in Debug mode, development players and",
            "  the debug CI job, #162). Without `-optimize+`, the C# compiler emits every `async` state machine as a heap",
            "  class instead of a struct (104–560 B per call on completed UniTask overloads that enter an `async` method,",
            "  while synchronous methods and overloads on the synchronous fast path of #82 stay 0 B). The debug job asserts",
            "  whether each case allocates, as this column says; the bytes are recorded, not asserted. Optimized builds",
            "  (Release code optimization, non-development players) allocate 0 B on all of those paths.",
            "- `" + NotMeasured + "` means not measured there: a path that throws, a pending input in Unity, or a runtime the suite has",
            "  not been recorded on yet. `alloc` means the runtime saw an allocation but cannot count its bytes.",
            "- **Unity 7000.0 is an alpha.** Its columns say what the build named below does and may change with any later build.",
            "  Its IL2CPP player does not finish the whole test suite (#157), so the allocation suite runs there with the",
            "  filter of the commands below, as it does in every run that records a column.",
            "",
            "## Regenerating",
            "",
            "```bash",
            "# 1. .NET: every row, the .NET columns, the notes. A Unity column is kept with its line in the table below;",
            "#    a Unity cell that contradicts what its case expects today is dropped.",
            "export NOPE_ALLOCATION_BASELINE=\"$PWD/docs/testing/allocation-baseline.md\"",
            "for p in NOPE.Tests.Plain NOPE.Tests NOPE.Tests.Awaitable; do",
            "  dotnet test dotnet/tests/$p -c Release -f net9.0 --filter \"FullyQualifiedName~NOPE.Tests.Suite.Allocation.\"",
            "done",
            "# 2. Unity: each run replaces the column of its runtime in the tables it measures, and writes its line below.",
            "#    The commit must be named, and the tree must be that commit; the day too, since the suite never reads",
            "#    the clock. Run each line again with --awaitable for the Awaitable table (except --debug-code: the debug",
            "#    column is UniTask only).",
            "export NOPE_ALLOCATION_COMMIT=\"$(git rev-parse --short HEAD)\" NOPE_ALLOCATION_DATE=\"$(date -u +%F)\"",
            "scripts/test-mono    --playmode-only --filter NOPE.Tests.Suite.Allocation          # Unity 6000.0 Mono",
            "scripts/test-mono    --playmode-only --debug-code --filter NOPE.Tests.Suite.Allocation   # Unity 6000.0 Mono (debug C#)",
            "scripts/test-il2cpp  --filter NOPE.Tests.Suite.Allocation                           # Unity 6000.0 IL2CPP",
            "scripts/test-coreclr --mode player --filter NOPE.Tests.Suite.Allocation             # Unity 7000.0 alpha CoreCLR",
            "scripts/test-coreclr --mode player --backend IL2CPP --filter NOPE.Tests.Suite.Allocation   # Unity 7000.0 alpha IL2CPP",
            "# 3. .NET again, without the variables: Baseline_IsCurrent must pass.",
            "```",
            "",
            "Without `NOPE_ALLOCATION_BASELINE` the suite only checks: on .NET `Baseline_IsCurrent` fails when this file is not",
            "what the cases generate. No CI job sets the variable, so CI never writes this file; CI asserts the expectations",
            "(zero or not) of the Unity versions and backends it runs, on every run.",
        };
    }

    /// <summary>Records what a Unity run measured and writes it into its column of the baseline.</summary>
    public static class AllocationBaseline
    {
        /// <summary>The path of allocation-baseline.md to write; not set: nothing is written.</summary>
        public const string EnvironmentVariable = "NOPE_ALLOCATION_BASELINE";

        private static readonly List<KeyValuePair<string, KeyValuePair<AllocCase, string>>> Recorded =
            new List<KeyValuePair<string, KeyValuePair<AllocCase, string>>>();

        public static string TargetPath
        {
            get
            {
                var path = Environment.GetEnvironmentVariable(EnvironmentVariable);
                return string.IsNullOrEmpty(path) ? null : path;
            }
        }

        public static void Record(string section, AllocCase allocCase, AllocMeasurement measured)
        {
            if (TargetPath == null) return;
            Recorded.Add(new KeyValuePair<string, KeyValuePair<AllocCase, string>>(
                section, new KeyValuePair<AllocCase, string>(allocCase, BaselineDocument.Cell(measured))));
        }

        /// <summary>The commit of the tree that a recording run measures; a run that records must name it.</summary>
        public const string CommitVariable = "NOPE_ALLOCATION_COMMIT";

        /// <summary>
        /// The day of a recording run (UTC, yyyy-MM-dd). The run must name it: the suite never reads the
        /// clock (gate 7), so the date in the table is the one the run was given.
        /// </summary>
        public const string DateVariable = "NOPE_ALLOCATION_DATE";

        /// <summary>
        /// Writes the recorded cells into the column of <paramref name="source"/> (its Table is filled in here),
        /// with one line per table that says where they come from. In a table that this run recorded, the column
        /// is replaced: a cell the run did not measure is not kept, so every cell of a column and table is from
        /// the run of its line. Every recorded case must have its row already: the rows come from a run on .NET,
        /// which knows all of them.
        /// </summary>
        public static void Flush(BaselineSource source)
        {
            var path = TargetPath;
            if (path == null || Recorded.Count == 0) return;

            var commit = Environment.GetEnvironmentVariable(CommitVariable);
            if (string.IsNullOrEmpty(commit) || commit.IndexOf('|') >= 0)
            {
                throw new InvalidOperationException(
                    "A run that records into " + path + " must say which commit it measures: set " + CommitVariable
                    + " (for example to the output of `git rev-parse --short HEAD`). Nothing was written.");
            }

            var date = Environment.GetEnvironmentVariable(DateVariable);
            if (string.IsNullOrEmpty(date)
                || !DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                throw new InvalidOperationException(
                    "A run that records into " + path + " must say on which day it runs: set " + DateVariable
                    + " to the UTC date as yyyy-MM-dd (for example to the output of `date -u +%F`). Nothing was written.");
            }

            var document = BaselineDocument.Parse(File.ReadAllText(path));
            var written = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var entry in Recorded)
            {
                var section = document.Find(entry.Key);
                var allocCase = entry.Value.Key;
                var row = section == null ? null : section.Find(allocCase.Member, allocCase.Path);
                if (row == null)
                {
                    throw new InvalidOperationException(
                        path + " has no row for " + allocCase.Name + " in \"" + entry.Key + "\". Regenerate it on .NET first (see its \"Regenerating\").");
                }

                if (!written.ContainsKey(entry.Key))
                {
                    written.Add(entry.Key, 0);
                    section.AddColumn(source.Column);
                    foreach (var other in section.Rows) other.Cells.Remove(source.Column);
                }

                row.Cells[source.Column] = entry.Value.Value;
                written[entry.Key]++;
            }

            foreach (var table in written)
            {
                document.SetSource(new BaselineSource
                {
                    Column = source.Column,
                    Table = table.Key,
                    Unity = source.Unity,
                    Backend = source.Backend,
                    Run = source.Run,
                    System = source.System,
                    Commit = commit,
                    Date = date,
                    Rows = table.Value.ToString(CultureInfo.InvariantCulture),
                });
            }

            Recorded.Clear();
            File.WriteAllText(path, document.Render(), new UTF8Encoding(false));
        }
    }
}
