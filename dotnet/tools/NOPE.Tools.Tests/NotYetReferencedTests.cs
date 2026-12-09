using System.Collections.Generic;
using System.IO;
using System.Linq;
using NOPE.Tools.ApiCoverage;
using NUnit.Framework;

namespace NOPE.Tools.Tests
{
    /// <summary>Gate 5: the list of members that no test references yet only shrinks.</summary>
    public sealed class NotYetReferencedTests
    {
        private string _path;

        [SetUp]
        public void CreateFile()
        {
            _path = Path.GetTempFileName();
        }

        [TearDown]
        public void DeleteFile()
        {
            File.Delete(_path);
        }

        [Test]
        public void EveryUnreferencedMemberListed_Passes()
        {
            var list = Write("// a comment", string.Empty, "T R::A(System.Int32)  #64 File.cs", "T R::B()  #65");
            Assert.That(list.Check(Members(("T R::A(System.Int32)", false), ("T R::B()", false), ("T R::C()", true))), Is.Empty);
            Assert.That(list.Entries["T R::A(System.Int32)"], Is.EqualTo((3, 64)));
        }

        [Test]
        public void AnUnreferencedMemberThatIsNotListed_Fails()
        {
            var problems = Write("T R::A()  #64").Check(Members(("T R::A()", false), ("T R::B()", false)));
            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.StartWith("no test references T R::B(), and "));
        }

        [Test]
        public void ALineForAReferencedOrAMissingMember_Fails()
        {
            var problems = Write("T R::A()  #64", "T R::Gone()  #64").Check(Members(("T R::A()", true)));
            Assert.That(problems, Has.Count.EqualTo(2));
            Assert.That(problems[0], Does.Contain(":1: T R::A() is referenced by a test now; remove the line"));
            Assert.That(problems[1], Does.Contain(":2: T R::Gone() is not a public member of this flavor any more"));
        }

        [Test]
        public void MalformedAndDuplicateLines_Fail()
        {
            var list = Write("T R::A()", "T R::B()  #64", "T R::B()  #65");
            Assert.That(list.Problems, Has.Count.EqualTo(2));
            Assert.That(list.Problems[0], Does.EndWith(":1: expected '<member> #<issue> [note]'"));
            Assert.That(list.Problems[1], Does.EndWith(":3: T R::B() is listed twice"));
            Assert.That(list.Check(Members(("T R::B()", false))), Is.EqualTo(list.Problems));
        }

        [TestCase("unitask")]
        [TestCase("awaitable")]
        public void TheRepositoryListsAreWellFormed(string flavor)
        {
            var list = NotYetReferenced.Read(Path.Combine(Repository.Root, "docs", "testing", "not-yet-referenced." + flavor + ".txt"));
            Assert.That(list.Problems, Is.Empty);
            Assert.That(list.Entries.Values.Select(entry => entry.Issue), Has.All.GreaterThan(0));
        }

        private NotYetReferenced Write(params string[] lines)
        {
            File.WriteAllLines(_path, lines);
            return NotYetReferenced.Read(_path);
        }

        private static List<ApiMember> Members(params (string Name, bool Referenced)[] members)
        {
            return members.Select(member => new ApiMember(member.Name, "R") { Referenced = member.Referenced }).ToList();
        }
    }
}
