#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using NOPE.Runtime.UnityKit;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// A ScriptableObject with the fields of <see cref="SerializableMaybeHolder"/> (#85). Its own file: Unity finds a
    /// ScriptableObject's script by the file name.
    /// </summary>
    public sealed class SerializableMaybeAsset : UnityEngine.ScriptableObject, ISerializableMaybeHolder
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
}
#endif
