// The SerializableMaybe<T> round trip of #85 inside a player. Copied by setup.sh into the variants that hold NOPE.
//
// The Editor (BuildScript.SerializableMaybe.cs) writes a prefab and two ScriptableObject assets whose
// SerializableMaybe fields hold an int, a string, an enum, a UnityEngine.Object reference and a [Serializable]
// struct, alone and in a List<T>, plus one GameObject field with the toggle on and no object; and a scene object
// (this component) that references them, so that the build serialises all three. The player reads them back, as
// loaded and through Instantiate, and compares every field with the values written (Check).
using System;
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PositioningBench
{
    public enum ProbeKind
    {
        Zero,
        First,
        Second,
    }

    [Serializable]
    public struct ProbePoint : IEquatable<ProbePoint>
    {
        public int X;
        public string Name;

        public ProbePoint(int x, string name)
        {
            X = x;
            Name = name;
        }

        public bool Equals(ProbePoint other) => X == other.X && Name == other.Name;

        public override bool Equals(object obj) => obj is ProbePoint other && Equals(other);

        public override int GetHashCode() => X;

        public override string ToString() => "(" + X + ", " + Name + ")";
    }

    /// <summary>The fields of a probe (<see cref="SerializableMaybeProbe"/>, <see cref="SerializableMaybeProbeAsset"/>).</summary>
    public sealed class ProbeFields
    {
        public SerializableMaybe<int> Number;
        public SerializableMaybe<string> Text;
        public SerializableMaybe<ProbeKind> Kind;
        public SerializableMaybe<Object> Target;
        public SerializableMaybe<ProbePoint> Point;
        public List<SerializableMaybe<int>> Numbers;
        public List<SerializableMaybe<string>> Texts;
        public List<SerializableMaybe<ProbeKind>> Kinds;
        public List<SerializableMaybe<Object>> Targets;
        public List<SerializableMaybe<ProbePoint>> Points;

        /// <summary>What the Editor writes; <paramref name="target"/> and <paramref name="other"/> are the references.</summary>
        public static ProbeFields Written(Object target, Object other) => new ProbeFields
        {
            Number = new SerializableMaybe<int>(42),
            Text = new SerializableMaybe<string>("forty-two"),
            Kind = new SerializableMaybe<ProbeKind>(ProbeKind.Second),
            Target = new SerializableMaybe<Object>(target),
            Point = new SerializableMaybe<ProbePoint>(new ProbePoint(3, "p")),
            Numbers = new List<SerializableMaybe<int>> { new SerializableMaybe<int>(1), SerializableMaybe<int>.None, new SerializableMaybe<int>(0) },
            Texts = new List<SerializableMaybe<string>> { new SerializableMaybe<string>("a"), SerializableMaybe<string>.None, new SerializableMaybe<string>("") },
            Kinds = new List<SerializableMaybe<ProbeKind>>
            {
                SerializableMaybe<ProbeKind>.None,
                new SerializableMaybe<ProbeKind>(ProbeKind.First),
                new SerializableMaybe<ProbeKind>(ProbeKind.Zero),
            },
            Targets = new List<SerializableMaybe<Object>>
            {
                new SerializableMaybe<Object>(other),
                SerializableMaybe<Object>.None,
                new SerializableMaybe<Object>(target),
            },
            Points = new List<SerializableMaybe<ProbePoint>>
            {
                SerializableMaybe<ProbePoint>.None,
                new SerializableMaybe<ProbePoint>(new ProbePoint(-1, "q")),
            },
        };

        /// <summary>Adds a line to <paramref name="problems"/> for every field that differs from <paramref name="expected"/>.</summary>
        public void Compare(ProbeFields expected, string where, List<string> problems)
        {
            Same(where + ".Number", Number, expected.Number, problems);
            Same(where + ".Text", Text, expected.Text, problems);
            Same(where + ".Kind", Kind, expected.Kind, problems);
            Same(where + ".Target", Target, expected.Target, problems);
            Same(where + ".Point", Point, expected.Point, problems);
            Same(where + ".Numbers", Numbers, expected.Numbers, problems);
            Same(where + ".Texts", Texts, expected.Texts, problems);
            Same(where + ".Kinds", Kinds, expected.Kinds, problems);
            Same(where + ".Targets", Targets, expected.Targets, problems);
            Same(where + ".Points", Points, expected.Points, problems);
        }

        /// <summary>How many fields and list items a comparison covers.</summary>
        public int Count() => 5 + Numbers.Count + Texts.Count + Kinds.Count + Targets.Count + Points.Count;

        private static void Same<T>(string what, List<SerializableMaybe<T>> actual, List<SerializableMaybe<T>> expected, List<string> problems)
        {
            if (actual == null || actual.Count != expected.Count)
            {
                problems.Add(what + ": " + (actual == null ? "null" : actual.Count + " items") + ", expected " + expected.Count);
                return;
            }
            for (int i = 0; i < expected.Count; i++) Same(what + "[" + i + "]", actual[i], expected[i], problems);
        }

        private static void Same<T>(string what, SerializableMaybe<T> actual, SerializableMaybe<T> expected, List<string> problems)
        {
            Maybe<T> a = actual.ToMaybe(), e = expected.ToMaybe();
            bool same = a.HasValue == e.HasValue
                        && (!a.HasValue
                            || (a.Value is Object ao ? ReferenceEquals(ao, e.Value) : EqualityComparer<T>.Default.Equals(a.Value, e.Value)));
            if (!same) problems.Add(what + ": " + Show(a) + ", expected " + Show(e));
        }

        private static string Show<T>(Maybe<T> m) =>
            !m.HasValue ? "None" : m.Value is Object o ? "Some(" + o.name + ")" : "Some(" + m.Value + ")";
    }

    /// <summary>The scene object that references the prefab and the two assets, so that the build includes them.</summary>
    public sealed class SerializableMaybeRoundTrip : MonoBehaviour
    {
        /// <summary>The round trip of the loaded scene (scene objects wake before PlayerRunner boots).</summary>
        public static SerializableMaybeRoundTrip Instance { get; private set; }

        public SerializableMaybeProbe Prefab;
        public SerializableMaybeProbeAsset Asset;
        public SerializableMaybeProbeAsset Other;

        private void Awake() => Instance = this;

        /// <summary>The report line: what was compared, and every difference.</summary>
        public string Check()
        {
            var problems = new List<string>();
            if (Prefab == null || Asset == null || Other == null)
                return "FAILED: the scene does not reference the prefab and the assets";

            // The prefab's references: a child of the prefab (remapped into a copy by Instantiate) and the asset.
            GameObject child = Prefab.transform.childCount > 0 ? Prefab.transform.GetChild(0).gameObject : null;
            var expectedPrefab = ProbeFields.Written(child, Asset);
            Prefab.Read().Compare(expectedPrefab, "prefab", problems);
            CheckUnassigned("prefab", Prefab.Unassigned, problems);

            SerializableMaybeProbe copy = Instantiate(Prefab);
            GameObject copyChild = copy.transform.childCount > 0 ? copy.transform.GetChild(0).gameObject : null;
            if (copyChild == null || ReferenceEquals(copyChild, child)) problems.Add("instance: its child is missing or is the prefab's");
            copy.Read().Compare(ProbeFields.Written(copyChild, Asset), "instance", problems);
            CheckUnassigned("instance", copy.Unassigned, problems);
            Destroy(copy.gameObject);

            // The asset's references: the prefab and the other asset.
            var expectedAsset = ProbeFields.Written(Prefab.gameObject, Other);
            Asset.Read().Compare(expectedAsset, "ScriptableObject", problems);
            CheckUnassigned("ScriptableObject", Asset.Unassigned, problems);

            int items = expectedPrefab.Count();
            return problems.Count == 0
                ? "ok: the prefab as loaded, an instance of it and the ScriptableObject each hold every written value ("
                  + items + " fields and list items, as ToMaybe()); a GameObject field with the toggle on and no object is None in all three"
                : "FAILED (" + problems.Count + "): " + string.Join("; ", problems);
        }

        // The Editor turned the toggle on and assigned no object. The field must still differ from None (the toggle
        // survived the build) and convert to None.
        private static void CheckUnassigned(string where, SerializableMaybe<GameObject> field, List<string> problems)
        {
            if (field.Equals(default(SerializableMaybe<GameObject>))) problems.Add(where + ".Unassigned: the toggle was lost");
            if (field.ToMaybe().HasValue) problems.Add(where + ".Unassigned: ToMaybe() has a value");
        }
    }
}
