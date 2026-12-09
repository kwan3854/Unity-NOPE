#if NOPE_JSONSERIALIZE_SUPPORT
using System;
using System.Collections.Generic;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;
#if !UNITY_5_3_OR_NEWER
using NOPE.ModuleDoubles;
#endif

namespace NOPE.Tests.Suite.Adapters
{
    /// <summary>
    /// NopeJson (#147): docs/testing/behavior-contract.md, section 12. The same texts run against the real
    /// JsonUtility in Unity and against the double of dotnet/src/UnityEngine.ModuleDoubles on .NET; where the
    /// adapter passes on JsonUtility's message, the expected message is read from JsonUtility itself.
    /// </summary>
    public sealed class NopeJsonTests
    {
        private const string EmptyMessage = "The JSON text is null, empty or white space.";
        private const string ByteOrderMark = "\uFEFF";

        [Serializable]
        public sealed class SaveData
        {
            public int level;
            public string name;
        }

        [Serializable]
        public struct Point
        {
            public int x;
            public int y;
        }

        [Serializable]
        public abstract class AbstractData
        {
            public int level;
        }

        public interface ISaveData
        {
        }

#if UNITY_5_3_OR_NEWER
        public sealed class SaveAsset : ScriptableObject
        {
            public int level;
        }

        public sealed class SaveBehaviour : MonoBehaviour
        {
            public int level;
        }
#endif

#if !UNITY_5_3_OR_NEWER
        [SetUp]
        public void ResetDouble() => JsonDouble.Reset();

        [TearDown]
        public void ResetDoubleAfter() => JsonDouble.Reset();
#endif

        [Test]
        public void FromJson_AnObject_IsASuccessWithItsFields()
        {
            var result = NopeJson.FromJson<SaveData>("{\"level\":3,\"name\":\"hero\"}");

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value.level, Is.EqualTo(3));
            Assert.That(result.Value.name, Is.EqualTo("hero"));
        }

        [Test]
        public void FromJson_AStruct_IsASuccessWithItsFields()
        {
            Expect.Equal(NopeJson.FromJson<Point>("{\"x\":1,\"y\":2}"), Result<Point, NopeError>.Success(new Point { x = 1, y = 2 }));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\n")]
        [TestCase(" \t\r\n ")]
        [TestCase(ByteOrderMark)]
        [TestCase(ByteOrderMark + "\r\n")]
        public void FromJson_NullEmptyOrWhiteSpace_IsEmptyJson(string json)
        {
            // White space is "nothing there", as an empty text is: a save file holding only a newline.
            Expect.Equal(NopeJson.FromJson<SaveData>(json), Result<SaveData, NopeError>.Failure(new NopeError(NopeErrorKind.EmptyJson, EmptyMessage)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \n")]
        public void FromJson_NullEmptyOrWhiteSpace_IsEmptyJson_AlsoForAStruct(string json)
        {
            // JsonUtility.FromJson<T> throws NullReferenceException here, without saying why.
            Expect.Equal(NopeJson.FromJson<Point>(json), Result<Point, NopeError>.Failure(new NopeError(NopeErrorKind.EmptyJson, EmptyMessage)));
        }

        [Test]
        public void FromJson_ASyntaxError_IsInvalidJson_WithJsonUtilitysMessage()
        {
            AssertInvalidJson("{\"level\":");
        }

        [Test]
        public void FromJson_ARootThatIsNotAnObject_IsInvalidJson_WithJsonUtilitysMessage()
        {
            AssertInvalidJson("[1,2]");
        }

        private static void AssertInvalidJson(string json)
        {
            var message = Assert.Throws<ArgumentException>(() => JsonUtility.FromJson<SaveData>(json)).Message;
            Assert.That(message, Is.Not.Empty, "precondition: JsonUtility explains the error");

            Expect.Equal(NopeJson.FromJson<SaveData>(json), Result<SaveData, NopeError>.Failure(new NopeError(NopeErrorKind.InvalidJson, message)));
        }

        [Test]
        public void FromJson_ATypeJsonUtilityCannotCreate_IsInvalidJson_WithJsonUtilitysMessage()
        {
            AssertTypeIsInvalidJson<AbstractData>();
        }

        [Test]
        public void FromJson_AnInterface_IsInvalidJson_WithJsonUtilitysMessage()
        {
            AssertTypeIsInvalidJson<ISaveData>();
        }

#if UNITY_5_3_OR_NEWER
        [Test]
        [Category("UnityOnly")]
        public void FromJson_AScriptableObjectOrMonoBehaviour_IsInvalidJson_WithJsonUtilitysMessage()
        {
            // JsonUtility creates no UnityEngine.Object: a wrong type, reported for every text, not only a corrupt one.
            AssertTypeIsInvalidJson<SaveAsset>();
            AssertTypeIsInvalidJson<SaveBehaviour>();
        }
#endif

        private static void AssertTypeIsInvalidJson<T>()
        {
            const string json = "{\"level\":3}";
#pragma warning disable CA2263 // Prefer generic overload: the generic one casts, which is not what is measured here
            var message = Assert.Throws<ArgumentException>(() => JsonUtility.FromJson(json, typeof(T))).Message;
#pragma warning restore CA2263

            Expect.Equal(NopeJson.FromJson<T>(json), Result<T, NopeError>.Failure(new NopeError(NopeErrorKind.InvalidJson, message)));
        }

        [Test]
        public void FromJson_ATypeJsonUtilityDoesNotFill_IsASuccessWithAnEmptyOrDefaultValue()
        {
            // JsonUtility fills only [Serializable] classes and structs; for these it reports nothing.
            Expect.Equal(NopeJson.FromJson<int>("{\"a\":1}"), Result<int, NopeError>.Success(0));
            var list = NopeJson.FromJson<List<int>>("{}");
            Assert.That(list.IsSuccess, Is.True);
            Assert.That(list.Value, Is.Empty);
            var dictionary = NopeJson.FromJson<Dictionary<string, int>>("{\"a\":1}");
            Assert.That(dictionary.IsSuccess, Is.True);
            Assert.That(dictionary.Value, Is.Empty);
        }

        [Test]
        public void FromJson_ALeadingByteOrderMark_IsIgnored()
        {
            const string json = "{\"level\":3,\"name\":\"hero\"}";
            Assert.Throws<ArgumentException>(() => JsonUtility.FromJson<SaveData>(ByteOrderMark + json), "precondition: JsonUtility rejects a BOM");

            var result = NopeJson.FromJson<SaveData>(ByteOrderMark + json);

            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? "" : result.Error.ToString());
            Assert.That(result.Value.level, Is.EqualTo(3));
            Assert.That(result.Value.name, Is.EqualTo("hero"));
        }

        [Test]
        public void FromJson_OnlyOneByteOrderMarkIsIgnored()
        {
            AssertInvalidJson(ByteOrderMark + ByteOrderMark + "{\"level\":3}");
        }

        [Test]
        public void FromJsonOverwrite_OverwritesTheFieldsInTheText_AndReturnsTheSameObject()
        {
            var target = new SaveData { level = 3, name = "hero" };

            var result = NopeJson.FromJsonOverwrite("{\"level\":5}", target);

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.SameAs(target));
            Assert.That(target.level, Is.EqualTo(5));
            Assert.That(target.name, Is.EqualTo("hero"), "a field the text does not name keeps its value");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \r\n")]
        [TestCase(ByteOrderMark)]
        public void FromJsonOverwrite_NullEmptyOrWhiteSpace_IsEmptyJson_AndLeavesTheObject(string json)
        {
            var target = new SaveData { level = 3, name = "hero" };

            Expect.Equal(NopeJson.FromJsonOverwrite(json, target), Result<SaveData, NopeError>.Failure(new NopeError(NopeErrorKind.EmptyJson, EmptyMessage)));
            Assert.That(target.level, Is.EqualTo(3));
            Assert.That(target.name, Is.EqualTo("hero"));
        }

        [Test]
        public void FromJsonOverwrite_InvalidJson_IsInvalidJson_WithJsonUtilitysMessage_AndLeavesTheObject()
        {
            const string json = "{\"level\":5,";
            var message = Assert.Throws<ArgumentException>(() => JsonUtility.FromJsonOverwrite(json, new SaveData())).Message;
            var target = new SaveData { level = 3, name = "hero" };

            Expect.Equal(NopeJson.FromJsonOverwrite(json, target), Result<SaveData, NopeError>.Failure(new NopeError(NopeErrorKind.InvalidJson, message)));
            Assert.That(target.level, Is.EqualTo(3));
            Assert.That(target.name, Is.EqualTo("hero"));
        }

        [Test]
        public void FromJsonOverwrite_ALeadingByteOrderMark_IsIgnored()
        {
            var target = new SaveData { level = 3, name = "hero" };

            var result = NopeJson.FromJsonOverwrite(ByteOrderMark + "{\"level\":5}", target);

            Assert.That(result.IsSuccess, Is.True, result.IsSuccess ? "" : result.Error.ToString());
            Assert.That(target.level, Is.EqualTo(5));
        }

        [TestCase("{\"level\":5}")]
        [TestCase("")]
        [TestCase(null)]
        public void FromJsonOverwrite_NullObject_Throws_WhateverTheText(string json)
        {
            // A bug, not a failure value. JsonUtility itself ignores a null object when the text is empty.
            var error = Assert.Throws<ArgumentNullException>(() => NopeJson.FromJsonOverwrite<SaveData>(json, null));
            Assert.That(error.ParamName, Is.EqualTo("objectToOverwrite"));
        }

        [Test]
        public void FromJson_ChainsWithBind()
        {
            var level = Result<string, NopeError>.Success("{\"level\":7}")
                .Bind(json => NopeJson.FromJson<SaveData>(json))
                .Map(save => save.level);

            Expect.Equal(level, Result<int, NopeError>.Success(7));
        }

#if !UNITY_5_3_OR_NEWER
        [Test]
        [Category("DotnetOnly")]
        public void FromJson_JsonUtilityReturnsNull_IsInvalidJson()
        {
            // Unity's JsonUtility returns null for a text that produces no object; the adapter never returns Success(null).
            JsonDouble.Override = (json, type) => null;

            Expect.Equal(
                NopeJson.FromJson<SaveData>("{}"),
                Result<SaveData, NopeError>.Failure(new NopeError(NopeErrorKind.InvalidJson, "JsonUtility produced no object from the JSON text.")));
            Expect.Equal(
                NopeJson.FromJson<Point>("{}"),
                Result<Point, NopeError>.Failure(new NopeError(NopeErrorKind.InvalidJson, "JsonUtility produced no object from the JSON text.")));
        }

        [Test]
        [Category("DotnetOnly")]
        public void FromJson_OtherExceptions_AreNotCaught()
        {
            var boom = new InvalidOperationException("boom");
            JsonDouble.Override = (json, type) => throw boom;

            Assert.That(Assert.Throws<InvalidOperationException>(() => NopeJson.FromJson<SaveData>("{}")), Is.SameAs(boom));
        }

        [Test]
        [Category("DotnetOnly")]
        public void FromJsonOverwrite_OtherExceptions_AreNotCaught()
        {
            var boom = new InvalidOperationException("boom");
            JsonDouble.OverwriteOverride = (json, target) => throw boom;

            Assert.That(Assert.Throws<InvalidOperationException>(() => NopeJson.FromJsonOverwrite("{}", new SaveData())), Is.SameAs(boom));
        }

        [Test]
        [Category("DotnetOnly")]
        public void FromJson_PassesTheTextAndTheType()
        {
            string seenJson = null;
            Type seenType = null;
            var data = new SaveData();
            JsonDouble.Override = (json, type) =>
            {
                seenJson = json;
                seenType = type;
                return data;
            };

            var result = NopeJson.FromJson<SaveData>("{\"level\":1}");

            Assert.That(result.Value, Is.SameAs(data));
            Assert.That(seenJson, Is.EqualTo("{\"level\":1}"));
            Assert.That(seenType, Is.EqualTo(typeof(SaveData)));
        }
#endif
    }
}
#endif
