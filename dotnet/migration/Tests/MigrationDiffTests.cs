using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// The migrated scenarios (Migrated/*.Migrated.cs) differ from the experiment's CFE originals only in lines that
    /// say why: <c>// guide: &lt;row id&gt;</c> names the row of the guide that the change applies, and
    /// <c>// harness: &lt;reason&gt;</c> marks a change of the test harness (a namespace, a comment, a preprocessor
    /// switch). Every row named must exist in the guide. Lines are compared after CRLF normalisation and without
    /// trailing white space.
    /// </summary>
    public class MigrationDiffTests
    {
        private static readonly Regex Annotation =
            new Regex(@"\s*// (guide|harness): (.+)$", RegexOptions.CultureInvariant);

        public static IEnumerable<TestCaseData> Pairs()
        {
            yield return new TestCaseData("CfeScenarios.cs", "CfeScenarios.Migrated.cs");
            yield return new TestCaseData("AsyncCfeTask.cs", "AsyncCfeTask.Migrated.cs");
        }

        [TestCaseSource(nameof(Pairs))]
        public void EveryChangedLine_NamesAGuideRowOrAHarnessReason(string original, string migrated)
        {
            var before = Repo.ReadLines(Repo.ScenariosPath + "/" + original).Select(l => l.TrimEnd()).ToArray();
            var after = Repo.ReadLines(Repo.MigratedPath + "/" + migrated).Select(l => l.TrimEnd()).ToArray();
            var code = after.Select(l => Annotation.Replace(l, "")).ToArray();
            var anchors = new HashSet<string>(Guide.Anchors(), StringComparer.Ordinal);

            var problems = new List<string>();
            foreach (var hunk in Diff(before, code))
            {
                if (hunk.Added.Count == 0)
                {
                    problems.Add("line " + (hunk.RemovedAt + 1) + " of " + original + " was deleted without a replacement line that says why");
                    continue;
                }

                foreach (var index in hunk.Added)
                {
                    var match = Annotation.Match(after[index]);
                    if (!match.Success)
                    {
                        problems.Add(migrated + ":" + (index + 1) + " changed without '// guide: <row id>' or '// harness: <reason>': " + after[index].Trim());
                        continue;
                    }

                    if (match.Groups[1].Value != "guide") continue;
                    foreach (var id in match.Groups[2].Value.Split(',').Select(i => i.Trim()))
                    {
                        if (!anchors.Contains(id))
                            problems.Add(migrated + ":" + (index + 1) + " names the row '" + id + "', which the guide does not have");
                    }
                }
            }

            var unchanged = new HashSet<int>(Lcs(before, code).Select(p => p.After));
            for (int i = 0; i < after.Length; i++)
            {
                if (unchanged.Contains(i) && Annotation.IsMatch(after[i]))
                    problems.Add(migrated + ":" + (i + 1) + " is unchanged but annotated: " + after[i].Trim());
            }

            Assert.That(problems, Is.Empty);
        }

        [TestCaseSource(nameof(Pairs))]
        public void MigratedCode_DoesNotUseCfe(string original, string migrated)
        {
            _ = original;
            var code = Repo.ReadLines(Repo.MigratedPath + "/" + migrated)
                .Select(l => l.Contains("//", StringComparison.Ordinal) ? l.Substring(0, l.IndexOf("//", StringComparison.Ordinal)) : l);
            Assert.That(code.Where(l => l.Contains("CSharpFunctionalExtensions", StringComparison.Ordinal)), Is.Empty);

            var migratedTypes = typeof(MigrationDiffTests).Assembly.GetTypes()
                .Where(t => t.Namespace == "PositioningBench.Migrated").ToList();
            Assert.That(migratedTypes, Is.Not.Empty);
            foreach (var type in migratedTypes)
            {
                foreach (var method in type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
                                                       | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance
                                                       | System.Reflection.BindingFlags.DeclaredOnly))
                {
                    var types = method.GetParameters().Select(p => p.ParameterType).Append(method.ReturnType);
                    Assert.That(types.Where(t => t.ToString().Contains("CSharpFunctionalExtensions", StringComparison.Ordinal)), Is.Empty,
                        type.Name + "." + method.Name);
                }
            }
        }

        [Test]
        public void TheDiff_FindsAChange_ThatHasNoAnnotation()
        {
            // The check itself: a changed line without an annotation is reported, an unchanged one is not.
            var before = new[] { "a", "b", "c" };
            var after = new[] { "a", "B", "c" };
            var hunks = Diff(before, after).ToList();
            Assert.That(hunks, Has.Count.EqualTo(1));
            Assert.That(hunks[0].Added, Is.EqualTo(new[] { 1 }));
            Assert.That(Diff(before, before), Is.Empty);
            Assert.That(Diff(new[] { "a", "b" }, new[] { "a" }).Single().Added, Is.Empty, "a deletion is a hunk without added lines");
        }

        private sealed class Hunk
        {
            public int RemovedAt { get; set; } = -1;
            public List<int> Added { get; } = new List<int>();
        }

        // Runs of lines outside the longest common subsequence, each with the migrated lines it adds.
        private static IEnumerable<Hunk> Diff(string[] before, string[] after)
        {
            var common = Lcs(before, after);
            int b = 0, a = 0;
            foreach (var (keptBefore, keptAfter) in common.Append((before.Length, after.Length)))
            {
                if (keptBefore > b || keptAfter > a)
                {
                    var hunk = new Hunk { RemovedAt = keptBefore > b ? b : -1 };
                    for (int i = a; i < keptAfter; i++) hunk.Added.Add(i);
                    yield return hunk;
                }

                b = keptBefore + 1;
                a = keptAfter + 1;
            }
        }

        private static List<(int Before, int After)> Lcs(string[] before, string[] after)
        {
            var length = new int[before.Length + 1, after.Length + 1];
            for (int i = before.Length - 1; i >= 0; i--)
            {
                for (int j = after.Length - 1; j >= 0; j--)
                {
                    length[i, j] = string.Equals(before[i], after[j], StringComparison.Ordinal)
                        ? length[i + 1, j + 1] + 1
                        : Math.Max(length[i + 1, j], length[i, j + 1]);
                }
            }

            var pairs = new List<(int, int)>();
            for (int i = 0, j = 0; i < before.Length && j < after.Length;)
            {
                if (string.Equals(before[i], after[j], StringComparison.Ordinal))
                {
                    pairs.Add((i, j));
                    i++;
                    j++;
                }
                else if (length[i + 1, j] >= length[i, j + 1])
                {
                    i++;
                }
                else
                {
                    j++;
                }
            }

            return pairs;
        }
    }
}
