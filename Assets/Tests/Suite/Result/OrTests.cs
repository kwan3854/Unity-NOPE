using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.Or(fallbackResult): the receiver if it is a success, else the fallback
    /// (behavior-contract.md, section 4). Or has no callback, so S1, S2 and S4 do not apply; the table
    /// is pinned for every combination of states.
    /// </summary>
    public sealed class OrTests
    {
        private static readonly Result<int, string> FallbackOk = Result<int, string>.Success(9);
        private static readonly Result<int, string> FallbackErr = Result<int, string>.Failure("fallback");

        // ---- synchronous anchors -----------------------------------------------------------------

        [Test]
        public void Or_OnSuccess_ReturnsTheReceiver_WhateverTheFallback()
        {
            Expect.Equal(Ok.Or(FallbackOk), Ok, "fallback is a success");
            Expect.Equal(Ok.Or(FallbackErr), Ok, "fallback is a failure");
        }

        [Test]
        public void Or_OnFailure_ReturnsTheFallback_WhateverItIs()
        {
            Expect.Equal(Err.Or(FallbackOk), FallbackOk, "fallback is a success");
            Expect.Equal(Err.Or(FallbackErr), FallbackErr, "fallback is a failure: its error, not the receiver's");
        }
    }
}
