// The ScriptableObject side of the SerializableMaybe<T> round trip (#85; SerializableMaybeRoundTrip.cs), with the
// fields of SerializableMaybeProbe. Its own file: Unity finds a ScriptableObject's script by the file name.
using System.Collections.Generic;
using NOPE.Runtime.UnityKit;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PositioningBench
{
    public sealed class SerializableMaybeProbeAsset : ScriptableObject
    {
        public SerializableMaybe<int> Number;
        public SerializableMaybe<string> Text;
        public SerializableMaybe<ProbeKind> Kind;
        public SerializableMaybe<Object> Target;
        public SerializableMaybe<ProbePoint> Point;
        public SerializableMaybe<GameObject> Unassigned;
        public List<SerializableMaybe<int>> Numbers = new List<SerializableMaybe<int>>();
        public List<SerializableMaybe<string>> Texts = new List<SerializableMaybe<string>>();
        public List<SerializableMaybe<ProbeKind>> Kinds = new List<SerializableMaybe<ProbeKind>>();
        public List<SerializableMaybe<Object>> Targets = new List<SerializableMaybe<Object>>();
        public List<SerializableMaybe<ProbePoint>> Points = new List<SerializableMaybe<ProbePoint>>();

        public void Write(ProbeFields f)
        {
            Number = f.Number;
            Text = f.Text;
            Kind = f.Kind;
            Target = f.Target;
            Point = f.Point;
            Numbers = f.Numbers;
            Texts = f.Texts;
            Kinds = f.Kinds;
            Targets = f.Targets;
            Points = f.Points;
        }

        public ProbeFields Read() => new ProbeFields
        {
            Number = Number, Text = Text, Kind = Kind, Target = Target, Point = Point,
            Numbers = Numbers, Texts = Texts, Kinds = Kinds, Targets = Targets, Points = Points,
        };
    }
}
