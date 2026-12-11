using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// The guide lists every family of CFE's netstandard2.0 asset, each once and with one of the four statuses, and
    /// every NOPE name it gives exists. When the pinned CFE version changes (dotnet/migration/Directory.Packages.props),
    /// these tests list the families that came or went.
    /// </summary>
    public class FamilyInventoryTests
    {
        private static readonly string[] FamilySections = { "families:result", "families:maybe" };

        [Test]
        public void TheCountedAssembly_IsTheNetStandard20Asset_OfTheLoadedVersion()
        {
            var framework = Surface.CfeNetStandard.GetCustomAttribute<TargetFrameworkAttribute>();
            Assert.That(framework?.FrameworkName, Is.EqualTo(".NETStandard,Version=v2.0"));
            Assert.That(Surface.CfeNetStandard.GetName().Version, Is.EqualTo(Surface.CfeLoaded.GetName().Version));
        }

        [TestCase("families:result", Surface.Result)]
        [TestCase("families:maybe", Surface.Maybe)]
        public void FamilyTable_ListsEveryFamily_ExactlyOnce(string section, string kind)
        {
            var expected = Surface.CfeFamilies(Surface.CfeNetStandard)[kind];
            var listed = Guide.Rows(Guide.Section(section)).Select(r => r.Name).ToList();

            var duplicates = listed.GroupBy(n => n, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key);
            Assert.That(duplicates, Is.Empty, "listed twice in " + section);
            Assert.That(expected.Except(listed, StringComparer.Ordinal), Is.Empty,
                "families of CFE that " + section + " does not list (a new CFE version? give each a row)");
            Assert.That(listed.Except(expected, StringComparer.Ordinal), Is.Empty,
                "rows of " + section + " that are not a family of CFE (gone in a new CFE version?)");
        }

        [Test]
        public void FamilyCounts_AreTheOnesTheGuideStates()
        {
            var families = Surface.CfeFamilies(Surface.CfeNetStandard);
            var text = Guide.Text;
            foreach (var (kind, title, sentence) in new[]
                     {
                         (Surface.Result, "Operators on the result types", "families of extension methods on `Result`"),
                         (Surface.Maybe, "Maybe", "families of extension methods on `Maybe<T>`"),
                     })
            {
                int count = families[kind].Count;
                StringAssert.Contains("[" + title + " (" + count + " families)]", text, "the contents line of " + title);
                StringAssert.Contains(" " + count + " " + sentence, text, "the first sentence of " + title);
            }
        }

        [Test]
        public void FamiliesOnlyInTheNet80Asset_AreNamedBelowTheResultTable()
        {
            // The tests run on CFE's net8.0 asset; what it has beyond the netstandard2.0 asset is not counted, and the
            // guide says so by name.
            var net80 = Surface.CfeFamilies(Surface.CfeLoaded);
            var netStandard = Surface.CfeFamilies(Surface.CfeNetStandard);
            Assert.That(net80[Surface.Maybe].Except(netStandard[Surface.Maybe]), Is.Empty);

            var extra = net80[Surface.Result].Except(netStandard[Surface.Result]).ToList();
            Assert.That(extra, Is.Not.Empty, "the net8.0 asset has no family of its own any more: drop the paragraph");
            var text = Guide.Text;
            int at = text.IndexOf("Not counted above, because the `netstandard2.0` assembly", StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThan(0), "the paragraph after the result table");
            var paragraph = text.Substring(at, text.IndexOf("\n\n", at, StringComparison.Ordinal) - at);
            foreach (var name in extra)
                StringAssert.Contains("`" + name + "`", paragraph);
        }

        [Test]
        public void MembersTable_ListsEveryMethodOfCfesTypes_ExactlyOnce()
        {
            var expected = Surface.CfeMembers(Surface.CfeNetStandard);
            var listed = Guide.Rows(Guide.Section("members")).Select(r => r.Name).ToList();

            Assert.That(listed.GroupBy(n => n, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key), Is.Empty);
            Assert.That(expected.Except(listed, StringComparer.Ordinal), Is.Empty, "methods of CFE's types the members table does not list");
            Assert.That(listed.Except(expected, StringComparer.Ordinal), Is.Empty, "rows of the members table that CFE's types do not declare");
        }

        [Test]
        public void EveryRow_HasOneOfTheFourStatuses()
        {
            foreach (var section in FamilySections.Append("members").Append("state-overloads"))
            {
                foreach (var row in Guide.Rows(Guide.Section(section)))
                {
                    Assert.That(Guide.StatusPattern.IsMatch(row.Cell(1)), Is.True,
                        section + ", row " + row.Id + ": status '" + row.Cell(1) + "'");
                }
            }
        }

        [Test]
        public void AnchorIds_AreUnique_AndRowIdsUseTheirTablesPrefix()
        {
            var anchors = Guide.Anchors();
            Assert.That(anchors.GroupBy(a => a, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key), Is.Empty);

            foreach (var (section, prefix) in new[] { ("families:result", "r-"), ("families:maybe", "m-"), ("members", "f-"), ("state-overloads", "s-") })
            {
                foreach (var row in Guide.Rows(Guide.Section(section)))
                    StringAssert.StartsWith(prefix, row.Id, section);
            }
        }

        [Test]
        public void SameNameAndRenamedRows_NameAPublicNopeMethod_AndTheOthersNameNone()
        {
            var nope = Surface.NopeMethodNames();
            foreach (var section in FamilySections.Append("members"))
            {
                foreach (var row in Guide.Rows(Guide.Section(section)))
                {
                    var status = row.Cell(1);
                    var names = Guide.MethodNames(row.Cell(2));
                    if (status == "same name" || status == "renamed to")
                    {
                        Assert.That(names, Is.Not.Empty, row.Id + ": the NOPE column names no method");
                        foreach (var name in names)
                            Assert.That(nope, Does.Contain(name), row.Id + ": NOPE has no public method " + name);
                        if (status == "same name")
                            Assert.That(names[0], Is.EqualTo(row.Name), row.Id + ": 'same name' with another name in the NOPE column");
                        else
                            Assert.That(names[0], Is.Not.EqualTo(row.Name), row.Id + ": 'renamed to' the same name");
                    }
                    else
                    {
                        Assert.That(row.Cell(2), Is.Empty, row.Id + ": a '" + status + "' row names a NOPE method");
                    }
                }
            }
        }

        [TestCase("families:result", Surface.Result)]
        [TestCase("families:maybe", Surface.Maybe)]
        public void SkippedAndNotYetRows_AreNotInNope(string section, string kind)
        {
            // When NOPE gets one of these, its row has to change to "same name".
            var nope = Surface.NopeFamilies()[kind];
            foreach (var row in Guide.Rows(Guide.Section(section)))
            {
                if (row.Cell(1).StartsWith("skipped", StringComparison.Ordinal) || row.Cell(1).StartsWith("not yet", StringComparison.Ordinal))
                    Assert.That(nope, Does.Not.Contain(row.Name), row.Id + " says '" + row.Cell(1) + "', but NOPE has " + row.Name);
            }
        }

        [TestCase("families:result")]
        [TestCase("families:maybe")]
        [TestCase("members")]
        public void SameNameAndRenamedRows_AreOnTheSameType_InNope(string section)
        {
            // A family acts on one kind of type; a member is on the kinds of CFE's types that declare it (TryGetValue on
            // the result types and on Maybe). Every NOPE name of the row must be on each of those kinds in NOPE.
            var nope = Surface.NopeMethodsByKind();
            var memberKinds = Surface.CfeMemberKinds(Surface.CfeNetStandard);
            foreach (var row in Guide.Rows(Guide.Section(section)).Where(r => r.Cell(1) is "same name" or "renamed to"))
            {
                var kinds = section switch
                {
                    "families:result" => new[] { Surface.Result },
                    "families:maybe" => new[] { Surface.Maybe },
                    _ => memberKinds[row.Name].ToArray(),
                };
                foreach (var kind in kinds)
                {
                    foreach (var name in Guide.MethodNames(row.Cell(2)))
                        Assert.That(nope[kind], Does.Contain(name), row.Id + ": NOPE has no " + name + " on the " + kind + " type");
                }
            }
        }

        [Test]
        public void NotYetRows_NameAnIssue_AndSkippedRowsAReason()
        {
            foreach (var section in FamilySections.Append("members").Append("state-overloads"))
            {
                foreach (var row in Guide.Rows(Guide.Section(section)))
                {
                    var status = row.Cell(1);
                    if (status.StartsWith("skipped", StringComparison.Ordinal))
                        Assert.That(Regex.Match(status, @"^skipped \((.+)\)$").Groups[1].Value.Trim(), Is.Not.Empty, row.Id);
                    if (status.StartsWith("not yet", StringComparison.Ordinal))
                        Assert.That(row.Cell(3), Is.Not.Empty, row.Id + ": a 'not yet' row says what to write until then");
                }
            }
        }

        [Test]
        public void GuideVersion_IsThePinnedAndLoadedCfeVersion()
        {
            // The first line under the title names the versions the guide was checked against.
            var line = Guide.Text.Split('\n').First(l => l.StartsWith("Written against:", StringComparison.Ordinal));
            var version = Regex.Match(line, @"CSharpFunctionalExtensions (\d+\.\d+\.\d+)").Groups[1].Value;
            Assert.That(version, Is.Not.Empty, line);

            var loaded = Surface.CfeLoaded.GetName().Version;
            Assert.That(loaded.ToString(3), Is.EqualTo(version), "the guide names CFE " + version + ", the tests load " + loaded);
            Assert.That(Surface.CfeNetStandard.GetName().Version.ToString(3), Is.EqualTo(version));

            var props = Repo.ReadText("dotnet/migration/Directory.Packages.props");
            StringAssert.Contains("<CfeVersion>" + version + "</CfeVersion>", props);
        }

        [Test]
        public void SampleReadme_NamesTheVersionTheGuideNames()
        {
            var line = Guide.Text.Split('\n').First(l => l.StartsWith("Written against:", StringComparison.Ordinal));
            var version = Regex.Match(line, @"CSharpFunctionalExtensions (\d+\.\d+\.\d+)").Groups[1].Value;
            StringAssert.Contains("CSharpFunctionalExtensions " + version, Repo.ReadText(Repo.SamplePath + "/README.md"));
        }

        [Test]
        public void InternalLinks_PointAtAnchorsOrHeadings()
        {
            var text = Guide.Text;
            var targets = new HashSet<string>(Guide.Anchors(), StringComparer.Ordinal);
            foreach (Match heading in Regex.Matches(text, @"^#{2,3} (.+)$", RegexOptions.Multiline))
                targets.Add(Slug(heading.Groups[1].Value));

            foreach (Match link in Regex.Matches(text, @"\]\(#([^)]+)\)"))
                Assert.That(targets, Does.Contain(link.Groups[1].Value), "a link to #" + link.Groups[1].Value);
        }

        // GitHub's heading slug: lower case, spaces to hyphens, punctuation other than hyphens dropped.
        private static string Slug(string heading)
        {
            var lower = heading.Trim().ToLowerInvariant();
            var kept = new string(lower.Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray());
            return kept.Replace(' ', '-');
        }
    }
}
