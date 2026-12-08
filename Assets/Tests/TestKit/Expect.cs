using NUnit.Framework;

namespace NOPE.TestKit
{
    /// <summary>Equality assertions with messages that show the contents of Result, Maybe and Outcome values.</summary>
    public static class Expect
    {
        public static void Equal<T>(T actual, T expected, string what = null)
        {
            if (Same.Values(actual, expected)) return;
            throw new AssertionException(Prefix(what) + "expected " + Describe.Value(expected) + " but was " + Describe.Value(actual));
        }

        public static void NotEqual<T>(T actual, T other, string what = null)
        {
            if (!Same.Values(actual, other)) return;
            throw new AssertionException(Prefix(what) + "did not expect " + Describe.Value(other));
        }

        private static string Prefix(string what) => what == null ? "" : what + ": ";
    }
}
