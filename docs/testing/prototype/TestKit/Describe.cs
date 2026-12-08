using System;
using System.Globalization;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace NOPE.TestKit
{
    /// <summary>
    /// Readable text for failure messages. Result and Maybe have no ToString override in 1.4.1,
    /// so the closed types the suite uses are formatted here.
    /// </summary>
    public static class Describe
    {
        public static string Value(object value)
        {
            switch (value)
            {
                case null: return "null";
                case string s: return "\"" + s + "\"";
                case Result<int, string> r: return Result(r);
                case Result<string, string> r: return Result(r);
                case Result<int, int> r: return Result(r);
                case Maybe<int> m: return Maybe(m);
                case Maybe<string> m: return Maybe(m);
                case IFormattable f: return f.ToString(null, CultureInfo.InvariantCulture);
                default: return value.ToString();
            }
        }

        public static string Result<T, E>(Result<T, E> r)
        {
            return r.IsSuccess ? "Success(" + Value(r.Value) + ")" : "Failure(" + Value(r.Error) + ")";
        }

        public static string Maybe<T>(Maybe<T> m)
        {
            return m.HasValue ? "Some(" + Value(m.Value) + ")" : "None";
        }

        public static string Exception(Exception e)
        {
            return e == null ? "null" : e.GetType().Name + ": " + e.Message;
        }
    }
}
