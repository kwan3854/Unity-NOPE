using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace NOPE.Migration.Tests
{
    /// <summary>One row of a table of the guide: an anchor in the first cell, then the other cells.</summary>
    internal sealed class GuideRow
    {
        public string Id { get; init; }
        public string Name { get; init; }
        public IReadOnlyList<string> Cells { get; init; }
        public string Line { get; init; }

        public string Cell(int index) => index < Cells.Count ? Cells[index] : "";

        public override string ToString() => Id;
    }

    /// <summary>
    /// Reads Packages/Unity-NOPE/Documentation~/migrating-from-csharpfunctionalextensions.md. A table of families sits
    /// between <c>&lt;!-- name:begin --&gt;</c> and <c>&lt;!-- name:end --&gt;</c>; its rows are
    /// <c>| &lt;a id="r-bind"&gt;&lt;/a&gt;`Bind` | status | `NOPE name` | notes |</c>.
    /// </summary>
    internal static class Guide
    {
        public static readonly Regex StatusPattern =
            new Regex(@"^(same name|renamed to|not yet \(#\d+\)|skipped \(.+\))$", RegexOptions.CultureInvariant);

        private static readonly Regex AnchorPattern =
            new Regex("<a id=\"([a-z0-9-]+)\"></a>", RegexOptions.CultureInvariant);

        private static readonly Regex CodeSpanPattern = new Regex("`([^`]+)`", RegexOptions.CultureInvariant);

        private static readonly Regex GenericArgumentsPattern = new Regex("<[^<>]*>", RegexOptions.CultureInvariant);

        public static string Text => Repo.ReadText(Repo.GuidePath);

        /// <summary>Every anchor id of the guide, in order, duplicates included.</summary>
        public static IReadOnlyList<string> Anchors() =>
            AnchorPattern.Matches(Text).Select(m => m.Groups[1].Value).ToList();

        public static string Section(string name)
        {
            var text = Text;
            string begin = "<!-- " + name + ":begin -->", end = "<!-- " + name + ":end -->";
            int b = text.IndexOf(begin, StringComparison.Ordinal);
            int e = text.IndexOf(end, StringComparison.Ordinal);
            Assert.That(b, Is.GreaterThanOrEqualTo(0), "the guide has no marker " + begin);
            Assert.That(e, Is.GreaterThan(b), "the guide has no marker " + end + " after " + begin);
            Assert.That(text.IndexOf(begin, b + 1, StringComparison.Ordinal), Is.LessThan(0), "the marker " + begin + " appears twice");
            return text.Substring(b + begin.Length, e - b - begin.Length);
        }

        /// <summary>The text from a level-2 heading to the next one.</summary>
        public static string Chapter(string heading)
        {
            var text = Text;
            string start = "\n## " + heading + "\n";
            int b = text.IndexOf(start, StringComparison.Ordinal);
            Assert.That(b, Is.GreaterThanOrEqualTo(0), "the guide has no heading '## " + heading + "'");
            int e = text.IndexOf("\n## ", b + start.Length, StringComparison.Ordinal);
            return e < 0 ? text.Substring(b) : text.Substring(b, e - b);
        }

        /// <summary>
        /// The rows of the tables in <paramref name="text"/>. Fails when a row other than a header or a separator has
        /// no anchor, so that a row cannot escape the checks.
        /// </summary>
        public static List<GuideRow> Rows(string text)
        {
            var rows = new List<GuideRow>();
            var lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (!line.StartsWith('|')) continue;
                bool header = i + 1 < lines.Length && lines[i + 1].Trim().StartsWith("|---", StringComparison.Ordinal);
                if (header || line.StartsWith("|---", StringComparison.Ordinal)) continue;

                var cells = line.Substring(1, line.Length - 2).Split('|').Select(c => c.Trim()).ToList();
                var anchor = AnchorPattern.Match(cells[0]);
                Assert.That(anchor.Success, Is.True, "a table row without an anchor: " + line);
                var rest = cells[0].Substring(anchor.Index + anchor.Length);
                var name = CodeSpanPattern.Match(rest);
                rows.Add(new GuideRow
                {
                    Id = anchor.Groups[1].Value,
                    Name = name.Success ? name.Groups[1].Value : rest.Trim(),
                    Cells = cells,
                    Line = line,
                });
            }

            return rows;
        }

        /// <summary>The method name of the first code span of a cell: <c>Result&lt;T, E&gt;.Success(value)</c> is Success.</summary>
        public static string MethodName(string cell)
        {
            var names = MethodNames(cell);
            return names.Count > 0 ? names[0] : "";
        }

        /// <summary>
        /// The method name of every code span of a cell, in order: <c>`Result.Combine(…)`, `Result.CombineValues(…)`</c>
        /// gives Combine and CombineValues.
        /// </summary>
        public static IReadOnlyList<string> MethodNames(string cell) =>
            CodeSpanPattern.Matches(cell).Select(m => NameOf(m.Groups[1].Value)).ToList();

        private static string NameOf(string code)
        {
            string previous;
            do
            {
                previous = code;
                code = GenericArgumentsPattern.Replace(code, "");
            }
            while (code != previous);

            int paren = code.IndexOf('(', StringComparison.Ordinal);
            if (paren >= 0) code = code.Substring(0, paren);
            int dot = code.LastIndexOf('.');
            return (dot >= 0 ? code.Substring(dot + 1) : code).Trim();
        }

        /// <summary>The number in a heading such as "## Maybe (27 families)" or in the text right after it.</summary>
        public static int CountAfter(string marker)
        {
            var text = Text;
            int at = text.IndexOf(marker, StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "the guide does not contain: " + marker);
            var number = Regex.Match(text.Substring(at + marker.Length), @"^\s*(\d+)");
            Assert.That(number.Success, Is.True, "no number after: " + marker);
            return int.Parse(number.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
