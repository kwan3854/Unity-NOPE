using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NOPE.Regression.Harness
{
    /// <summary>
    /// The smallest JSON writer the result files need. The harness takes no package, so that it compiles unchanged in
    /// a Unity player (phase 2), where System.Text.Json is not available.
    /// </summary>
    public sealed class JsonWriter
    {
        private readonly StringBuilder _sb = new StringBuilder();
        private readonly Stack<bool> _first = new Stack<bool>();

        public JsonWriter BeginObject(string name = null)
        {
            Separator(name);
            _sb.Append('{');
            _first.Push(true);
            return this;
        }

        public JsonWriter EndObject()
        {
            _first.Pop();
            _sb.Append('}');
            return this;
        }

        public JsonWriter BeginArray(string name = null)
        {
            Separator(name);
            _sb.Append('[');
            _first.Push(true);
            return this;
        }

        public JsonWriter EndArray()
        {
            _first.Pop();
            _sb.Append(']');
            return this;
        }

        public JsonWriter Value(string name, string value)
        {
            Separator(name);
            if (value == null) _sb.Append("null");
            else Quoted(value);
            return this;
        }

        public JsonWriter Value(string name, long value)
        {
            Separator(name);
            _sb.Append(value.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public JsonWriter Value(string name, double value)
        {
            Separator(name);
            if (double.IsNaN(value) || double.IsInfinity(value)) _sb.Append("null");
            else _sb.Append(Math.Round(value, 4).ToString("R", CultureInfo.InvariantCulture));
            return this;
        }

        public JsonWriter Value(string name, bool value)
        {
            Separator(name);
            _sb.Append(value ? "true" : "false");
            return this;
        }

        public override string ToString()
        {
            return _sb.ToString();
        }

        private void Separator(string name)
        {
            if (_first.Count > 0)
            {
                if (!_first.Peek()) _sb.Append(",\n");
                _first.Pop();
                _first.Push(false);
            }

            if (name != null)
            {
                Quoted(name);
                _sb.Append(": ");
            }
        }

        private void Quoted(string text)
        {
            _sb.Append('"');
            foreach (var c in text)
            {
                switch (c)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) _sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else _sb.Append(c);
                        break;
                }
            }

            _sb.Append('"');
        }
    }
}
