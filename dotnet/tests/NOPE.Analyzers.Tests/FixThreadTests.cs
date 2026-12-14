using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The fixes of NOPE and the thread that asks for them (#305). An IDE may ask from its main thread, for a file it
    /// is still reading, and wait on that thread for the answer. A fix that came back to the thread that asked would
    /// then wait for itself. So each fix goes on wherever the file became ready, and what it offers is the same.
    /// </summary>
    [TestFixture]
    public class FixThreadTests
    {
        private static void OffersWithoutComingBack(string id, string members, string[] keys, ImmutableArray<MetadataReference> references = default)
        {
            var fix = FixCase.Of(World.With(members), references);

            var posts = fix.PostsWhileOffering(fix.Diagnostics(id).Single(), out var offers);

            CollectionAssert.AreEqual(keys, offers.Select(offer => offer.EquivalenceKey).ToList());
            Assert.AreEqual(0, posts, "work sent back to the thread that asked");
        }

        [Test]
        public void GuardAndTryGetFix_ForAFileThatIsStillRead_DoNotComeBackToTheThreadThatAsked()
        {
            OffersWithoutComingBack("NOPE003", @"
    void Show()
    {
        var result = Save();
        Log(result.Value); // expect NOPE003
    }", new[] { "NOPE003.Guard", "NOPE003.TryGet" });
        }

        [Test]
        public void StateFix_ForAFileThatIsStillRead_DoesNotComeBackToTheThreadThatAsked()
        {
            OffersWithoutComingBack("NOPE004", @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(x => x + bonus); // expect NOPE004
    }", new[] { "NOPE004.State" });
        }

        [Test]
        public void FromAliveFix_ForAFileThatIsStillRead_DoesNotComeBackToTheThreadThatAsked()
        {
            OffersWithoutComingBack("NOPE005", @"
    Maybe<Texture2D> Icon(Texture2D icon) => Maybe<Texture2D>.From(icon); // expect NOPE005", new[] { "NOPE005.FromAlive" }, UnityObjects.All);
        }
    }
}
