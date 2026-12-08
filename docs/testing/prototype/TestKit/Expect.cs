using System.Collections.Generic;
using NUnit.Framework;

namespace NOPE.TestKit
{
    /// <summary>Equality assertion through IEquatable, with messages that show Result / Maybe contents.</summary>
    public static class Expect
    {
        public static void Equal<T>(T actual, T expected, string what = null)
        {
            if (EqualityComparer<T>.Default.Equals(actual, expected)) return;
            throw new AssertionException(
                (what == null ? "" : what + ": ") + "expected " + Describe.Value(expected) + " but was " + Describe.Value(actual));
        }

        public static void NotEqual<T>(T actual, T other, string what = null)
        {
            if (!EqualityComparer<T>.Default.Equals(actual, other)) return;
            throw new AssertionException((what == null ? "" : what + ": ") + "did not expect " + Describe.Value(other));
        }
    }
}
