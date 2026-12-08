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

        private const string MemberHeader = "Member";

        public readonly List<BaselineSection> Sections = new List<BaselineSection>();

        /// <summary>The lines under <see cref="ExemptionsTitle"/>, kept as they are (only .NET knows the list).</summary>
        public readonly List<string> Exemptions = new List<string>();

        public static bool IsDotNetColumn(string column)
        {
            return column.StartsWith(".NET", StringComparison.Ordinal);
        }

        public BaselineSection Find(string title)
        {
            foreach (var section in Sections)
                if (section.Title == title) return section;
            return null;
        }

        public static BaselineDocument Parse(string text)
        {
            var document = new BaselineDocument();
            BaselineSection section = null;
            var inExemptions = false;
            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.TrimEnd();
                if (line.StartsWith("## ", StringComparison.Ordinal))
                {
                    var title = line.Substring(3);
                    inExemptions = title == ExemptionsTitle;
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
                default:
                    return count;
            }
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
            "- A number is bytes per call, measured over 64 calls after 16 warm-up calls. `0` is asserted as zero.",
            "- **.NET 8**, **.NET 9**: `GC.GetAllocatedBytesForCurrentThread`, exact. The suite asserts the number to the byte,",
            "  per target framework where they differ.",
            "- **Unity** columns: the suite asserts *nothing* or *something*, and the number is recorded with it. Mono and",
            "  IL2CPP: the GC.Alloc recorder of the profiler for the calling thread, and for the bytes the profiler counter",
            "  \"GC Allocated In Frame\", which counts every thread (the number is the smallest of repeated measurements).",
            "  CoreCLR: the counter of .NET. Object headers differ between runtimes, so the bytes differ where the objects",
            "  are the same. Where a Unity runtime allocates and .NET does not, or the other way round, the Notes column",
            "  says why.",
            "- Editor and player of one Unity version and scripting backend share a column: they run the same code, and the",
            "  suite passes with the same expectations in both. Where the Notes column says that the editor differs from",
            "  the player, the number is the player's.",
            "- Unity runs with optimized C# (editor: `-releaseCodeOptimization`; test players: `-optimize+`, added by the test",
            "  runner for the test build only). Without it every `async` method allocates its state machine, and the suite fails.",
            "- `" + NotMeasured + "` means not measured there: a path that throws, a pending input in Unity, or a runtime the suite has",
            "  not been recorded on yet. `alloc` means the runtime saw an allocation but cannot count its bytes.",
            "- **Unity 7000.0 is an alpha** (7000.0.0a23). Its columns say what that build does and may change with any later build.",
            "",
            "## Regenerating",
            "",
            "```bash",
            "# .NET: every row, the .NET columns, the notes. Unity columns are kept.",
            "export NOPE_ALLOCATION_BASELINE=\"$PWD/docs/testing/allocation-baseline.md\"",
            "for p in NOPE.Tests.Plain NOPE.Tests NOPE.Tests.Awaitable; do",
            "  dotnet test dotnet/tests/$p -c Release -f net9.0 --filter \"FullyQualifiedName~NOPE.Tests.Suite.Allocation.\"",
            "done",
            "# Unity: the column of the runtime that runs (add --awaitable for the Awaitable table).",
            "scripts/test-mono   --filter NOPE.Tests.Suite.Allocation",
            "scripts/test-il2cpp --filter NOPE.Tests.Suite.Allocation",
            "scripts/test-coreclr --mode all --filter NOPE.Tests.Suite.Allocation",
            "```",
            "",
            "Without the variable the suite only checks: on .NET `Baseline_IsCurrent` fails when this file is not what the",
            "cases generate.",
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

        /// <summary>
        /// Writes the recorded cells into the column <paramref name="column"/>. Every recorded case must have its
        /// row already: the rows come from a run on .NET, which knows all of them.
        /// </summary>
        public static void Flush(string column)
        {
            var path = TargetPath;
            if (path == null || Recorded.Count == 0) return;

            var document = BaselineDocument.Parse(File.ReadAllText(path));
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

                section.AddColumn(column);
                row.Cells[column] = entry.Value.Value;
            }

            Recorded.Clear();
            File.WriteAllText(path, document.Render(), new UTF8Encoding(false));
        }
    }
}
