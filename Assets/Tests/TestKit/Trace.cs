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

        /// <summary>Records an invocation without an argument: printed as <c>name()</c>.</summary>
        public void Add(string name)
        {
            _events.Add(new KeyValuePair<string, object>(name, NoArgument.Instance));
        }

        public void Add(string name, object argument)
        {
            _events.Add(new KeyValuePair<string, object>(name, argument));
        }

        public int CountOf(string name)
        {
            var n = 0;
            for (var i = 0; i < _events.Count; i++)
            {
                if (_events[i].Key == name) n++;
            }

            return n;
        }

        public bool Equals(Trace other)
        {
            if (other == null || other._events.Count != _events.Count) return false;
            for (var i = 0; i < _events.Count; i++)
            {
                if (_events[i].Key != other._events[i].Key) return false;
                if (!Same.Values(_events[i].Value, other._events[i].Value)) return false;
            }

            return true;
        }

        public override bool Equals(object obj) => Equals(obj as Trace);

        public override int GetHashCode() => _events.Count;

        public override string ToString()
        {
            var text = new StringBuilder("[");
            for (var i = 0; i < _events.Count; i++)
            {
                if (i > 0) text.Append(", ");
                text.Append(_events[i].Key).Append('(');
                if (!ReferenceEquals(_events[i].Value, NoArgument.Instance)) text.Append(Describe.Value(_events[i].Value));
                text.Append(')');
            }

            return text.Append(']').ToString();
        }

        private sealed class NoArgument
        {
            public static readonly NoArgument Instance = new NoArgument();
        }
    }
}
