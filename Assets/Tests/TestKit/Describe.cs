using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace NOPE.TestKit
{
    /// <summary>
    /// Readable text for failure messages. Result and Maybe have no ToString override in 1.4.1, and the
    /// suite uses no reflection (IL2CPP), so closed Result / Maybe types are formatted through a
    /// registry. The common ones are registered here; a test that uses another closed type calls
    /// <see cref="RegisterResult{T,E}"/> or <see cref="RegisterMaybe{T}"/> once.
    /// </summary>
    public static class Describe
    {
        private static readonly Dictionary<Type, Func<object, string>> Formatters = new Dictionary<Type, Func<object, string>>();

        static Describe()
        {
            RegisterResult<int, string>();
            RegisterResult<string, string>();
            RegisterResult<bool, string>();
            RegisterResult<int, int>();
            RegisterResult<string, int>();
            RegisterResult<Unit, string>();
            RegisterMaybe<int>();
            RegisterMaybe<string>();
            RegisterMaybe<bool>();
        }

        public static void RegisterResult<T, E>()
        {
            Formatters[typeof(Result<T, E>)] = value => Result((Result<T, E>)value);
        }

        public static void RegisterMaybe<T>()
        {
            Formatters[typeof(Maybe<T>)] = value => Maybe((Maybe<T>)value);
        }

        public static string Value(object value)
        {
            switch (value)
            {
                case null: return "null";
                case string text: return "\"" + text + "\"";
                case Unit _: return "Unit";
                case IFormattable formattable: return formattable.ToString(null, CultureInfo.InvariantCulture);
                case ITuple tuple: return Tuple(tuple);
                case IEnumerable items: return Sequence(items);
            }

            return Formatters.TryGetValue(value.GetType(), out var format) ? format(value) : value.ToString();
        }

        public static string Result<T, E>(Result<T, E> result)
        {
            return result.IsSuccess ? "Success(" + Value(result.Value) + ")" : "Failure(" + Value(result.Error) + ")";
        }

        public static string Maybe<T>(Maybe<T> maybe)
        {
            return maybe.HasValue ? "Some(" + Value(maybe.Value) + ")" : "None";
        }

        public static string Exception(Exception exception)
        {
            return exception == null ? "null" : exception.GetType().Name + ": " + exception.Message;
        }

        /// <summary>The name a token was given by <see cref="CancelTokens.Create"/>, so a lost or swapped token is readable.</summary>
        public static string Token(CancellationToken token)
        {
            if (token.Equals(CancellationToken.None)) return "no token";
            return CancelTokens.NameOf(token) ?? "unknown token";
        }

        private static string Tuple(ITuple tuple)
        {
            var text = new StringBuilder("(");
            for (var i = 0; i < tuple.Length; i++)
            {
                if (i > 0) text.Append(", ");
                text.Append(Value(tuple[i]));
            }

            return text.Append(')').ToString();
        }

        private static string Sequence(IEnumerable items)
        {
            var text = new StringBuilder("[");
            var first = true;
            foreach (var item in items)
            {
                if (!first) text.Append(", ");
                first = false;
                text.Append(Value(item));
            }

            return text.Append(']').ToString();
        }
    }

    /// <summary>
    /// Canceled tokens with a name. A driver gives each role (source, callback, input n) its own token,
    /// so a lost or swapped token is visible although the exception instance is not compared (X7).
    /// </summary>
    public static class CancelTokens
    {
        private static readonly List<KeyValuePair<CancellationToken, string>> Named = new List<KeyValuePair<CancellationToken, string>>();

        public static CancellationToken Create(string name)
        {
            var source = new CancellationTokenSource();
            source.Cancel();
            Named.Add(new KeyValuePair<CancellationToken, string>(source.Token, name));
            return source.Token;
        }

        public static string NameOf(CancellationToken token)
        {
            for (var i = 0; i < Named.Count; i++)
            {
                if (Named[i].Key.Equals(token)) return Named[i].Value;
            }

            return null;
        }
    }
}
