using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace NOPE.TestKit
{
    /// <summary>Collects every failing case of a matrix test, so one run reports all of them.</summary>
    public sealed class Failures
    {
        /// <summary>More lines than this are counted but not printed.</summary>
        public const int MaxListed = 25;

        /// <summary>
        /// Key in <see cref="Exception.Data"/>: the exception of <see cref="AssertNone"/> carries every
        /// line there as a <c>string[]</c>, also the ones its message leaves out.
        /// </summary>
        public const string DataKey = "NOPE.TestKit.Failures";

        private readonly List<string> _messages = new List<string>();

        /// <summary>Number of cases that were checked.</summary>
        public int Checked { get; private set; }

        public int Count => _messages.Count;

        public void Case() => Checked++;

        public void Add(string caseName, string message)
        {
            _messages.Add(caseName + ": " + message);
        }

        /// <summary>
        /// Throws an AssertionException that lists the failures; does nothing when there are none. A run that
        /// checked no case fails too: a matrix with an empty list of receivers or shapes proves nothing.
        /// </summary>
        public void AssertNone(string what)
        {
            if (_messages.Count == 0)
            {
                if (Checked > 0) return;
                throw new AssertionException(what + ": no case was checked");
            }

            var text = new StringBuilder(what + ": " + _messages.Count + " failure(s) in " + Checked + " cases");
            for (var i = 0; i < _messages.Count && i < MaxListed; i++)
            {
                text.Append(Environment.NewLine).Append(_messages[i]);
            }

            if (_messages.Count > MaxListed)
            {
                text.Append(Environment.NewLine).Append("... and " + (_messages.Count - MaxListed) + " more");
            }

            var exception = new AssertionException(text.ToString());
            exception.Data[DataKey] = _messages.ToArray();
            throw exception;
        }
    }
}
