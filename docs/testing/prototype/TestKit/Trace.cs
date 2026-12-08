using System;
using System.Collections.Generic;
using System.Text;

namespace NOPE.TestKit
{
    /// <summary>
    /// Ordered record of callback invocations (name + argument). Two traces are equal when the same
    /// callbacks ran the same number of times, in the same order, with equal arguments.
    /// </summary>
    public sealed class Trace : IEquatable<Trace>
    {
        private readonly List<KeyValuePair<string, object>> _events = new List<KeyValuePair<string, object>>();

        public int Count => _events.Count;

        public void Add(string name, object argument = null)
        {
            _events.Add(new KeyValuePair<string, object>(name, argument));
        }

        public int CountOf(string name)
        {
            var n = 0;
            for (var i = 0; i < _events.Count; i++)
                if (_events[i].Key == name) n++;
            return n;
        }

        public bool Equals(Trace other)
        {
            if (other == null || other._events.Count != _events.Count) return false;
            for (var i = 0; i < _events.Count; i++)
            {
                if (_events[i].Key != other._events[i].Key) return false;
                if (!Equals(_events[i].Value, other._events[i].Value)) return false;
            }
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as Trace);

        public override int GetHashCode() => _events.Count;

        public override string ToString()
        {
            if (_events.Count == 0) return "[]";
            var sb = new StringBuilder("[");
            for (var i = 0; i < _events.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(_events[i].Key).Append('(').Append(Describe.Value(_events[i].Value)).Append(')');
            }
            return sb.Append(']').ToString();
        }
    }
}
