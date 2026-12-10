using System;
using System.Globalization;

namespace NOPE.Runtime.Core
{
    /// <summary>
    /// The text of a payload, as <c>ToString()</c> of <c>Result</c> and <c>Maybe</c> and the message of a failed
    /// <c>Value</c> print it (#90): <c>null</c> for a null reference, an <see cref="IFormattable"/> in the invariant
    /// culture, anything else by its own <c>ToString()</c>. No quotes.
    /// </summary>
    /// <remarks>
    /// One non-generic body for every payload type. A caller boxes a value-type payload on its own path, so IL2CPP
    /// compiles no copy of this class per instantiation of <c>Result</c> or <c>Maybe</c>.
    /// </remarks>
    internal static class Display
    {
        internal static string Of(object payload)
        {
            if (payload == null) return "null";
            return payload is IFormattable formattable
                ? formattable.ToString(null, CultureInfo.InvariantCulture)
                : payload.ToString();
        }

        internal static string Success(object value) => "Success(" + Of(value) + ")";

        internal static string Failure(object error) => "Failure(" + Of(error) + ")";

        internal static string Some(object value) => "Some(" + Of(value) + ")";
    }
}
