using System;
#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using NOPE.Runtime.UnityKit;
#endif

namespace NOPE.Tests.Suite.Maybes
{
    public enum SerializableMaybeKind
    {
        Zero,
        First,
        Second,
    }

    /// <summary>A [Serializable] struct value for the SerializableMaybe round trips (#85).</summary>
    [Serializable]
    public struct SerializableMaybePoint : IEquatable<SerializableMaybePoint>
    {
        public int X;
        public string Name;

        public SerializableMaybePoint(int x, string name)
        {
            X = x;
            Name = name;
        }

        public bool Equals(SerializableMaybePoint other) => X == other.X && Name == other.Name;

        public override bool Equals(object obj) => obj is SerializableMaybePoint other && Equals(other);

        public override int GetHashCode() => X;

        public override string ToString() => "(" + X + ", " + Name + ")";
    }

    /// <summary>A [Serializable] class value for the SerializableMaybe round trips (#85).</summary>
    [Serializable]
    public sealed class SerializableMaybePayload : IEquatable<SerializableMaybePayload>
    {
        public int Code;
        public string Tag;

        public SerializableMaybePayload()
        {
        }

        public SerializableMaybePayload(int code, string tag)
        {
            Code = code;
            Tag = tag;
        }

        public bool Equals(SerializableMaybePayload other) => other != null && Code == other.Code && Tag == other.Tag;

        public override bool Equals(object obj) => obj is SerializableMaybePayload other && Equals(other);

        public override int GetHashCode() => Code;

        public override string ToString() => "(" + Code + ", " + Tag + ")";
    }

#if UNITY_5_3_OR_NEWER
    /// <summary>A [Serializable] container used to test JsonUtility round trips of reference T (#85).</summary>
    [Serializable]
    public sealed class SerializableMaybeReferenceBox
    {
        public SerializableMaybe<string> Text;
        public SerializableMaybe<SerializableMaybePayload> Payload;
    }

    /// <summary>The fields of a holder, read once: what the round-trip tests compare (#85).</summary>
    public sealed class SerializableMaybeSnapshot
    {
        public SerializableMaybe<int> Number;
        public SerializableMaybe<string> Text;
        public SerializableMaybe<SerializableMaybeKind> Kind;
        public SerializableMaybe<UnityEngine.Object> Target;
        public SerializableMaybe<SerializableMaybePoint> Point;
        public SerializableMaybe<SerializableMaybePayload> Payload;
        public List<SerializableMaybe<int>> Numbers;
        public List<SerializableMaybe<string>> Texts;
        public List<SerializableMaybe<SerializableMaybeKind>> Kinds;
        public List<SerializableMaybe<UnityEngine.Object>> Targets;
        public List<SerializableMaybe<SerializableMaybePoint>> Points;
        public List<SerializableMaybe<SerializableMaybePayload>> Payloads;
    }

    /// <summary>A holder of SerializableMaybe fields: <see cref="SerializableMaybeHolder"/> or <see cref="SerializableMaybeAsset"/>.</summary>
    public interface ISerializableMaybeHolder
    {
        /// <summary>Sets every field: <paramref name="target"/> and <paramref name="other"/> are the object references.</summary>
        void Fill(UnityEngine.Object target, UnityEngine.Object other);

        SerializableMaybeSnapshot Snapshot();
    }

    /// <summary>
    /// A MonoBehaviour with a SerializableMaybe field of each kind of value (int, string, an enum, a UnityEngine.Object,
    /// a [Serializable] struct and a [Serializable] class), alone and in a List (#85). Its own file: Unity finds a
    /// MonoBehaviour's script by the file name.
    /// </summary>
    public sealed class SerializableMaybeHolder : UnityEngine.MonoBehaviour, ISerializableMaybeHolder
    {
        public SerializableMaybe<int> Number;
        public SerializableMaybe<string> Text;
        public SerializableMaybe<SerializableMaybeKind> Kind;
        public SerializableMaybe<UnityEngine.Object> Target;
        public SerializableMaybe<SerializableMaybePoint> Point;
        public SerializableMaybe<SerializableMaybePayload> Payload;
        public List<SerializableMaybe<int>> Numbers = new List<SerializableMaybe<int>>();
        public List<SerializableMaybe<string>> Texts = new List<SerializableMaybe<string>>();
        public List<SerializableMaybe<SerializableMaybeKind>> Kinds = new List<SerializableMaybe<SerializableMaybeKind>>();
        public List<SerializableMaybe<UnityEngine.Object>> Targets = new List<SerializableMaybe<UnityEngine.Object>>();
        public List<SerializableMaybe<SerializableMaybePoint>> Points = new List<SerializableMaybe<SerializableMaybePoint>>();
        public List<SerializableMaybe<SerializableMaybePayload>> Payloads = new List<SerializableMaybe<SerializableMaybePayload>>();

        public void Fill(UnityEngine.Object target, UnityEngine.Object other)
        {
            var s = SerializableMaybeSamples.Filled(target, other);
            Number = s.Number;
            Text = s.Text;
            Kind = s.Kind;
            Target = s.Target;
            Point = s.Point;
            Payload = s.Payload;
            Numbers = s.Numbers;
            Texts = s.Texts;
            Kinds = s.Kinds;
            Targets = s.Targets;
            Points = s.Points;
            Payloads = s.Payloads;
        }

        public SerializableMaybeSnapshot Snapshot() => new SerializableMaybeSnapshot
        {
            Number = Number, Text = Text, Kind = Kind, Target = Target, Point = Point, Payload = Payload,
            Numbers = Numbers, Texts = Texts, Kinds = Kinds, Targets = Targets, Points = Points, Payloads = Payloads,
        };
    }

    /// <summary>The values that <see cref="ISerializableMaybeHolder.Fill"/> sets, and the check of a snapshot.</summary>
    public static class SerializableMaybeSamples
    {
        public static SerializableMaybeSnapshot Filled(UnityEngine.Object target, UnityEngine.Object other) => new SerializableMaybeSnapshot
        {
            Number = new SerializableMaybe<int>(42),
            Text = new SerializableMaybe<string>("forty-two"),
            Kind = new SerializableMaybe<SerializableMaybeKind>(SerializableMaybeKind.Second),
            Target = new SerializableMaybe<UnityEngine.Object>(target),
            Point = new SerializableMaybe<SerializableMaybePoint>(new SerializableMaybePoint(3, "p")),
            Payload = new SerializableMaybe<SerializableMaybePayload>(new SerializableMaybePayload(9, "payload")),
            Numbers = new List<SerializableMaybe<int>> { new SerializableMaybe<int>(1), SerializableMaybe<int>.None, new SerializableMaybe<int>(0) },
            Texts = new List<SerializableMaybe<string>> { new SerializableMaybe<string>("a"), SerializableMaybe<string>.None, new SerializableMaybe<string>("") },
            Kinds = new List<SerializableMaybe<SerializableMaybeKind>>
            {
                SerializableMaybe<SerializableMaybeKind>.None,
                new SerializableMaybe<SerializableMaybeKind>(SerializableMaybeKind.First),
                new SerializableMaybe<SerializableMaybeKind>(SerializableMaybeKind.Zero),
            },
            Targets = new List<SerializableMaybe<UnityEngine.Object>>
            {
                new SerializableMaybe<UnityEngine.Object>(other),
                SerializableMaybe<UnityEngine.Object>.None,
                new SerializableMaybe<UnityEngine.Object>(target),
            },
            Points = new List<SerializableMaybe<SerializableMaybePoint>>
            {
                SerializableMaybe<SerializableMaybePoint>.None,
                new SerializableMaybe<SerializableMaybePoint>(new SerializableMaybePoint(-1, "q")),
            },
            Payloads = new List<SerializableMaybe<SerializableMaybePayload>>
            {
                SerializableMaybe<SerializableMaybePayload>.None,
                new SerializableMaybe<SerializableMaybePayload>(new SerializableMaybePayload(7, "item")),
                new SerializableMaybe<SerializableMaybePayload>(null),
            },
        };

        /// <summary>
        /// Asserts that <paramref name="actual"/> converts to the values of <see cref="Filled"/>, with
        /// <paramref name="target"/> and <paramref name="other"/> the objects its references must point to.
        /// </summary>
        public static void AssertFilled(SerializableMaybeSnapshot actual, UnityEngine.Object target, UnityEngine.Object other)
        {
            NUnit.Framework.Assert.That(target != null && other != null, "precondition: live target objects");
            var expected = Filled(target, other);
            AssertSame("Number", actual.Number, expected.Number);
            AssertSame("Text", actual.Text, expected.Text);
            AssertSame("Kind", actual.Kind, expected.Kind);
            AssertSame("Target", actual.Target, expected.Target);
            AssertSame("Point", actual.Point, expected.Point);
            AssertSame("Payload", actual.Payload, expected.Payload);
            AssertSame("Numbers", actual.Numbers, expected.Numbers);
            AssertSame("Texts", actual.Texts, expected.Texts);
            AssertSame("Kinds", actual.Kinds, expected.Kinds);
            AssertSame("Targets", actual.Targets, expected.Targets);
            AssertSame("Points", actual.Points, expected.Points);
            AssertSame("Payloads", actual.Payloads, expected.Payloads);
        }

        public static void AssertSame<T>(string name, SerializableMaybe<T> actual, SerializableMaybe<T> expected)
        {
            NUnit.Framework.Assert.That(actual.ToMaybe(), NUnit.Framework.Is.EqualTo(expected.ToMaybe()), name);
        }

        public static void AssertSame<T>(string name, List<SerializableMaybe<T>> actual, List<SerializableMaybe<T>> expected)
        {
            NUnit.Framework.Assert.That(actual, NUnit.Framework.Is.Not.Null, name);
            NUnit.Framework.Assert.That(actual.Count, NUnit.Framework.Is.EqualTo(expected.Count), name + ".Count");
            for (var i = 0; i < expected.Count; i++)
                AssertSame(name + "[" + i + "]", actual[i], expected[i]);
        }
    }
#endif
}
