using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace NOPE.Tools.ApiCoverage
{
    /// <summary>
    /// Gate 5 of docs/testing/test-architecture.md, section 10: the public members that no test references yet,
    /// one file per flavor (docs/testing/not-yet-referenced.*.txt). A member that no test references and that the
    /// file does not list fails the gate, and so does a listed member that a test now references or that no
    /// longer exists: the list only shrinks, and every area PR removes the members its tests reach.
    ///
    /// Format: one member per line, its full name as the scan prints it, then <c>#&lt;issue&gt;</c> (the issue whose
    /// tests will reference it) and an optional note. Blank lines and lines starting with <c>//</c> are ignored.
    /// </summary>
    internal sealed class NotYetReferenced
    {
        private static readonly Regex Line = new Regex(@"^(?<name>.+?)\s+#(?<issue>\d+)\b(?<note>.*)$", RegexOptions.CultureInvariant);

        private NotYetReferenced(string path)
        {
            Path = path;
        }

        public string Path { get; }

        /// <summary>Member name -> (line, issue).</summary>
        public Dictionary<string, (int Line, int Issue)> Entries { get; } = new Dictionary<string, (int, int)>(StringComparer.Ordinal);

        public List<string> Problems { get; } = new List<string>();

        public static NotYetReferenced Read(string path)
        {
            var list = new NotYetReferenced(path);
            var number = 0;
            foreach (var raw in File.ReadAllLines(path))
            {
                number++;
                var text = raw.Trim();
                if (text.Length == 0 || text.StartsWith("//", StringComparison.Ordinal)) continue;
                var match = Line.Match(text);
                if (!match.Success)
                {
                    list.Problems.Add(path + ":" + number.ToString(CultureInfo.InvariantCulture) + ": expected '<member> #<issue> [note]'");
                    continue;
                }

                var name = match.Groups["name"].Value;
                if (list.Entries.ContainsKey(name))
                {
                    list.Problems.Add(path + ":" + number.ToString(CultureInfo.InvariantCulture) + ": " + name + " is listed twice");
                    continue;
                }

                list.Entries[name] = (number, int.Parse(match.Groups["issue"].Value, CultureInfo.InvariantCulture));
            }

            return list;
        }

        /// <summary>The problems of the gate for the members in scope (already restricted to the flavor's build regions).</summary>
        public List<string> Check(IReadOnlyList<ApiMember> members)
        {
            var problems = new List<string>(Problems);
            var byName = members.ToDictionary(member => member.Name, StringComparer.Ordinal);
            foreach (var member in members.Where(member => !member.Referenced && !Entries.ContainsKey(member.Name)))
            {
                problems.Add(
                    "no test references " + member.Name + Where(member) + ", and " + System.IO.Path.GetFileName(Path)
                    + " does not list it. Add a test that calls it (or, with an issue that will, add the line '"
                    + member.Name + " #<issue>'; the job summary flags a longer list)");
            }

            foreach (var entry in Entries.OrderBy(entry => entry.Value.Line))
            {
                var line = System.IO.Path.GetFileName(Path) + ":" + entry.Value.Line.ToString(CultureInfo.InvariantCulture) + ": ";
                if (!byName.TryGetValue(entry.Key, out var member))
                {
                    problems.Add(line + entry.Key + " is not a public member of this flavor any more; remove the line");
                }
                else if (member.Referenced)
                {
                    problems.Add(line + entry.Key + " is referenced by a test now; remove the line (the list only shrinks)");
                }
            }

            return problems;
        }

        private static string Where(ApiMember member)
        {
            return member.File == null ? string.Empty : " (" + System.IO.Path.GetFileName(member.File) + ":" + member.Line.ToString(CultureInfo.InvariantCulture) + ", " + member.Region + ")";
        }
    }
}
