// Behavioral test double of UnityEngine.JsonUtility, as far as the Unity adapters and their tests use it:
//   * FromJson / FromJsonOverwrite with null or "" do nothing: FromJson returns null, FromJsonOverwrite returns,
//     and only then is a null target an ArgumentNullException (Unity's order),
//   * an abstract type is an ArgumentException ("Cannot deserialize JSON to new instances of type ..."),
//   * text that is not JSON is an ArgumentException ("JSON parse error: ..."), and a root that is not an
//     object is an ArgumentException ("JSON must represent an object type."); the target is not touched,
//   * the public instance fields of type int, long, float, double, bool and string are read; other members
//     and unknown keys are ignored, as Unity ignores what it cannot match.
// It is not Unity's serializer: no [SerializeField], nested objects, arrays or lists in fields, or
// ScriptableObject / MonoBehaviour. The JSON tests in Assets/Tests/Suite/Adapters run the same texts against the
// real JsonUtility in Unity, which checks that this double agrees with Unity on them.
// ToJson is not modelled: it throws NotSupportedException. It is declared so that the Unity-only round trip of
// SerializableMaybe<T> (Assets/Tests/Suite/Maybe/SerializableMaybeTests.cs, #85) compiles in tests/NOPE.BothDefines,
// which never runs it.
// NOPE.ModuleDoubles.JsonDouble.Override replaces FromJson for a test (a JsonUtility that returns null), and
// JsonDouble.OverwriteOverride replaces FromJsonOverwrite (a JsonUtility that throws something else).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using NOPE.ModuleDoubles;

namespace UnityEngine
{
    public static class JsonUtility
    {
        public static T FromJson<T>(string json)
        {
            return (T)FromJson(json, typeof(T));
        }

        public static object FromJson(string json, Type type)
        {
            var replacement = JsonDouble.Override;
            if (replacement != null) return replacement(json, type);
            if (string.IsNullOrEmpty(json)) return null;
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (type.IsAbstract) throw new ArgumentException("Cannot deserialize JSON to new instances of type '" + type.Name + ".'");
            var members = ParseObject(json);
            var instance = Activator.CreateInstance(type);
            Apply(members, instance);
            return instance;
        }

        public static string ToJson(object obj)
        {
            throw new NotSupportedException("The JsonUtility double does not model ToJson; Unity's serializer is not modelled.");
        }

        public static void FromJsonOverwrite(string json, object objectToOverwrite)
        {
            var replacement = JsonDouble.OverwriteOverride;
            if (replacement != null)
            {
                replacement(json, objectToOverwrite);
                return;
            }

            if (string.IsNullOrEmpty(json)) return;
            if (objectToOverwrite == null) throw new ArgumentNullException(nameof(objectToOverwrite));
            Apply(ParseObject(json), objectToOverwrite);
        }

        private static Dictionary<string, object> ParseObject(string json)
        {
            var parser = new Parser(json);
            var root = parser.ParseDocument();
            if (root is Dictionary<string, object> members) return members;
            throw new ArgumentException("JSON must represent an object type.");
        }

        private static void Apply(Dictionary<string, object> members, object target)
        {
            foreach (var field in target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (!members.TryGetValue(field.Name, out var value)) continue;
                var converted = Convert(value, field.FieldType);
                if (converted != null) field.SetValue(target, converted);
            }
        }

        private static object Convert(object value, Type type)
        {
            if (type == typeof(string)) return value as string;
            if (type == typeof(bool)) return value is bool flag ? (object)flag : null;
            if (!(value is double number)) return null;
            if (type == typeof(int)) return (int)number;
            if (type == typeof(long)) return (long)number;
            if (type == typeof(float)) return (float)number;
            if (type == typeof(double)) return number;
            return null;
        }

        private sealed class Parser
        {
            private readonly string _text;
            private int _position;

            public Parser(string text)
            {
                _text = text;
            }

            public object ParseDocument()
            {
                SkipWhitespace();
                if (_position == _text.Length) throw Error("The document is empty.");
                var value = ParseValue();
                SkipWhitespace();
                if (_position != _text.Length) throw Error("The document root must not be followed by other values.");
                return value;
            }

            private object ParseValue()
            {
                SkipWhitespace();
                if (_position == _text.Length) throw Error("Invalid value.");
                var c = _text[_position];
                switch (c)
                {
                    case '{': return ParseObjectValue();
                    case '[': return ParseArray();
                    case '"': return ParseString();
                    case 't': return Literal("true", true);
                    case 'f': return Literal("false", false);
                    case 'n': return Literal("null", null);
                    default:
                        if (c == '-' || char.IsDigit(c)) return ParseNumber();
                        throw Error("Invalid value.");
                }
            }

            private Dictionary<string, object> ParseObjectValue()
            {
                var members = new Dictionary<string, object>(StringComparer.Ordinal);
                _position++; // {
                SkipWhitespace();
                if (Peek() == '}')
                {
                    _position++;
                    return members;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (Peek() != '"') throw Error("Missing a name for object member.");
                    var name = ParseString();
                    SkipWhitespace();
                    if (Peek() != ':') throw Error("Missing a colon after a name of object member.");
                    _position++;
                    members[name] = ParseValue();
                    SkipWhitespace();
                    var next = Peek();
                    _position++;
                    if (next == '}') return members;
                    if (next != ',') throw Error("Missing a comma or '}' after an object member.");
                }
            }

            private List<object> ParseArray()
            {
                var items = new List<object>();
                _position++; // [
                SkipWhitespace();
                if (Peek() == ']')
                {
                    _position++;
                    return items;
                }

                while (true)
                {
                    items.Add(ParseValue());
                    SkipWhitespace();
                    var next = Peek();
                    _position++;
                    if (next == ']') return items;
                    if (next != ',') throw Error("Missing a comma or ']' after an array element.");
                }
            }

            private string ParseString()
            {
                _position++; // "
                var builder = new StringBuilder();
                while (true)
                {
                    if (_position >= _text.Length) throw Error("Missing a closing quotation mark in string.");
                    var c = _text[_position++];
                    if (c == '"') return builder.ToString();
                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }

                    if (_position >= _text.Length) throw Error("Invalid escape character in string.");
                    var escaped = _text[_position++];
                    switch (escaped)
                    {
                        case '"': builder.Append('"'); break;
                        case '\\': builder.Append('\\'); break;
                        case '/': builder.Append('/'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'u':
                            if (_position + 4 > _text.Length) throw Error("Incorrect hex digit after \\u escape in string.");
                            builder.Append((char)int.Parse(_text.Substring(_position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _position += 4;
                            break;
                        default: throw Error("Invalid escape character in string.");
                    }
                }
            }

            private double ParseNumber()
            {
                var start = _position;
                while (_position < _text.Length && "+-0123456789.eE".IndexOf(_text[_position]) >= 0) _position++;
                if (!double.TryParse(_text.Substring(start, _position - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                {
                    throw Error("Invalid value.");
                }

                return number;
            }

            private object Literal(string word, object value)
            {
                if (string.CompareOrdinal(_text, _position, word, 0, word.Length) != 0) throw Error("Invalid value.");
                _position += word.Length;
                return value;
            }

            private char Peek() => _position < _text.Length ? _text[_position] : '\0';

            private void SkipWhitespace()
            {
                while (_position < _text.Length && char.IsWhiteSpace(_text[_position])) _position++;
            }

            private ArgumentException Error(string what)
            {
                return new ArgumentException("JSON parse error: " + what);
            }
        }
    }
}

namespace NOPE.ModuleDoubles
{
    /// <summary>The test side of the JsonUtility double. Not part of Unity. Per thread; Reset() before each test.</summary>
    public static class JsonDouble
    {
        [ThreadStatic]
        private static Func<string, Type, object> s_override;

        [ThreadStatic]
        private static Action<string, object> s_overwriteOverride;

        /// <summary>When set, JsonUtility.FromJson returns what this returns (for example null, which Unity's JsonUtility may return).</summary>
        public static Func<string, Type, object> Override
        {
            get => s_override;
            set => s_override = value;
        }

        /// <summary>When set, JsonUtility.FromJsonOverwrite calls this instead (for example one that throws an exception Unity may throw).</summary>
        public static Action<string, object> OverwriteOverride
        {
            get => s_overwriteOverride;
            set => s_overwriteOverride = value;
        }

        public static void Reset()
        {
            s_override = null;
            s_overwriteOverride = null;
        }
    }
}
