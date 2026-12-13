using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MemoryPack;
using MemoryPack.Formatters;
using NOPE.MemoryPack;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace Coexistence.Tests.MemoryPack
{
    public sealed class MemoryPackAdapterTests
    {
        [OneTimeSetUp]
        public void RegisterFormatters()
        {
            // Explicit IL2CPP-safe registration. Called twice to prove idempotency.
            for (var i = 0; i < 2; i++)
            {
                NopeMemoryPack.RegisterResult<int, SampleErrorCode>();
                NopeMemoryPack.RegisterResult<long, byte>();
                NopeMemoryPack.RegisterResult<string, string>();
                NopeMemoryPack.RegisterResult<int, string>();
                NopeMemoryPack.RegisterResult<string, SampleErrorCode>();
                NopeMemoryPack.RegisterResult<SamplePayload, string>();
                NopeMemoryPack.RegisterResult<ReferenceStruct, SampleErrorCode>();
                NopeMemoryPack.RegisterResult<Maybe<string>, string>();
                NopeMemoryPack.RegisterResult<List<string>, string>();

                NopeMemoryPack.RegisterMaybe<int>();
                NopeMemoryPack.RegisterMaybe<byte>();
                NopeMemoryPack.RegisterMaybe<string>();
                NopeMemoryPack.RegisterMaybe<SamplePayload>();
                NopeMemoryPack.RegisterMaybe<ReferenceStruct>();
                NopeMemoryPack.RegisterMaybe<Result<string, string>>();
            }

            // Standalone Dictionary<K, V> formatters (when not a member of a [MemoryPackable] type,
            // MemoryPack requires explicit collection registration for IL2CPP).
            MemoryPackFormatterProvider.Register(new DictionaryFormatter<string, Result<string, string>>());
            MemoryPackFormatterProvider.Register(new DictionaryFormatter<string, Result<int, SampleErrorCode>>());
            MemoryPackFormatterProvider.Register(new DictionaryFormatter<string, Maybe<string>>());
            MemoryPackFormatterProvider.Register(new ListFormatter<string>());
        }

        [Test]
        public void UnregisteredTypes_ThrowBeforeRegistration_AndSucceedAfterRegistration()
        {
            var result = Result<UnregisteredSentinel, string>.Success(new UnregisteredSentinel { Value = 7 });
            var maybe = Maybe<UnregisteredSentinel>.From(new UnregisteredSentinel { Value = 9 });

            Assert.Throws<MemoryPackSerializationException>(() => MemoryPackSerializer.Serialize(result));
            Assert.Throws<MemoryPackSerializationException>(() => MemoryPackSerializer.Serialize(maybe));

            NopeMemoryPack.RegisterResult<UnregisteredSentinel, string>();
            NopeMemoryPack.RegisterMaybe<UnregisteredSentinel>();

            var rtResult = MemoryPackSerializer.Deserialize<Result<UnregisteredSentinel, string>>(
                MemoryPackSerializer.Serialize(result));
            var rtMaybe = MemoryPackSerializer.Deserialize<Maybe<UnregisteredSentinel>>(
                MemoryPackSerializer.Serialize(maybe));

            Assert.That(rtResult.IsSuccess, Is.True);
            Assert.That(rtResult.Value.Value, Is.EqualTo(7));
            Assert.That(rtMaybe.HasValue, Is.True);
            Assert.That(rtMaybe.Value.Value, Is.EqualTo(9));
        }

        [Test]
        public void Result_StringString_RoundTripsSuccessFailureNullAndDefault_WithPayloadPlusOneByte()
        {
            var ok = Result<string, string>.Success("hello-nope");
            var okBytes = MemoryPackSerializer.Serialize(ok);
            Assert.That(okBytes.Length, Is.EqualTo(MemoryPackSerializer.Serialize("hello-nope").Length + 1));
            Assert.That(okBytes[0], Is.EqualTo(1));
            Assert.That(MemoryPackSerializer.Deserialize<Result<string, string>>(okBytes), Is.EqualTo(ok));

            var okEmpty = Result<string, string>.Success(string.Empty);
            var okEmptyBytes = MemoryPackSerializer.Serialize(okEmpty);
            Assert.That(okEmptyBytes.Length, Is.EqualTo(MemoryPackSerializer.Serialize(string.Empty).Length + 1));
            Assert.That(MemoryPackSerializer.Deserialize<Result<string, string>>(okEmptyBytes), Is.EqualTo(okEmpty));

            var okNull = Result<string, string>.Success(null);
            var okNullBytes = MemoryPackSerializer.Serialize(okNull);
            Assert.That(okNullBytes.Length, Is.EqualTo(MemoryPackSerializer.Serialize<string>(null).Length + 1));
            var rtOkNull = MemoryPackSerializer.Deserialize<Result<string, string>>(okNullBytes);
            Assert.That(rtOkNull.IsSuccess, Is.True);
            Assert.That(rtOkNull.Value, Is.Null);

            var err = Result<string, string>.Failure("disk full");
            var errBytes = MemoryPackSerializer.Serialize(err);
            Assert.That(errBytes.Length, Is.EqualTo(MemoryPackSerializer.Serialize("disk full").Length + 1));
            Assert.That(errBytes[0], Is.EqualTo(0));
            var rtErr = MemoryPackSerializer.Deserialize<Result<string, string>>(errBytes);
            Assert.That(rtErr.IsFailure, Is.True);
            Assert.That(rtErr.Error, Is.EqualTo("disk full"));

            Result<string, string> def = default;
            var defBytes = MemoryPackSerializer.Serialize(def);
            Assert.That(defBytes.Length, Is.EqualTo(MemoryPackSerializer.Serialize<string>(null).Length + 1));
            Assert.That(defBytes[0], Is.EqualTo(0));
            var rtDef = MemoryPackSerializer.Deserialize<Result<string, string>>(defBytes);
            Assert.That(rtDef.IsFailure, Is.True);
            Assert.That(rtDef.Error, Is.Null);
            Assert.That(rtDef, Is.EqualTo(def));
        }

        [Test]
        public void Result_MixedUnmanagedAndReference_RoundTripsWithPayloadPlusOneByte()
        {
            var okInt = Result<int, string>.Success(42);
            var okIntBytes = MemoryPackSerializer.Serialize(okInt);
            Assert.That(okIntBytes.Length, Is.EqualTo(sizeof(int) + 1));
            Assert.That(MemoryPackSerializer.Deserialize<Result<int, string>>(okIntBytes), Is.EqualTo(okInt));

            var errStr = Result<int, string>.Failure("bad input");
            var errStrBytes = MemoryPackSerializer.Serialize(errStr);
            Assert.That(errStrBytes.Length, Is.EqualTo(MemoryPackSerializer.Serialize("bad input").Length + 1));
            Assert.That(MemoryPackSerializer.Deserialize<Result<int, string>>(errStrBytes), Is.EqualTo(errStr));

            // Unmanaged custom enum as TError inside a reference-containing Result:
            // must not require UnmanagedFormatter<SampleErrorCode> registration (no MakeGenericType on IL2CPP).
            var okStr = Result<string, SampleErrorCode>.Success("ready");
            var okStrBytes = MemoryPackSerializer.Serialize(okStr);
            Assert.That(okStrBytes.Length, Is.EqualTo(MemoryPackSerializer.Serialize("ready").Length + 1));
            Assert.That(MemoryPackSerializer.Deserialize<Result<string, SampleErrorCode>>(okStrBytes), Is.EqualTo(okStr));

            var errEnum = Result<string, SampleErrorCode>.Failure(SampleErrorCode.Timeout);
            var errEnumBytes = MemoryPackSerializer.Serialize(errEnum);
            Assert.That(errEnumBytes.Length, Is.EqualTo(sizeof(int) + 1));
            var rtErrEnum = MemoryPackSerializer.Deserialize<Result<string, SampleErrorCode>>(errEnumBytes);
            Assert.That(rtErrEnum.IsFailure, Is.True);
            Assert.That(rtErrEnum.Error, Is.EqualTo(SampleErrorCode.Timeout));

            Result<string, SampleErrorCode> def = default;
            var rtDef = MemoryPackSerializer.Deserialize<Result<string, SampleErrorCode>>(MemoryPackSerializer.Serialize(def));
            Assert.That(rtDef.IsFailure, Is.True);
            Assert.That(rtDef.Error, Is.EqualTo(SampleErrorCode.None));
        }

        [Test]
        public void Result_MemoryPackablePayloadAndReferenceStruct_RoundTrip()
        {
            var payloadOk = Result<SamplePayload, string>.Success(new SamplePayload { Id = 12, Name = "hero" });
            var rtPayload = MemoryPackSerializer.Deserialize<Result<SamplePayload, string>>(
                MemoryPackSerializer.Serialize(payloadOk));
            Assert.That(rtPayload, Is.EqualTo(payloadOk));

            var structOk = Result<ReferenceStruct, SampleErrorCode>.Success(new ReferenceStruct { Id = 5, Tag = "v1" });
            var rtStructOk = MemoryPackSerializer.Deserialize<Result<ReferenceStruct, SampleErrorCode>>(
                MemoryPackSerializer.Serialize(structOk));
            Assert.That(rtStructOk, Is.EqualTo(structOk));

            var structErr = Result<ReferenceStruct, SampleErrorCode>.Failure(SampleErrorCode.NotFound);
            var rtStructErr = MemoryPackSerializer.Deserialize<Result<ReferenceStruct, SampleErrorCode>>(
                MemoryPackSerializer.Serialize(structErr));
            Assert.That(rtStructErr, Is.EqualTo(structErr));
        }

        [Test]
        public void Result_Unmanaged_RoundTripsSuccessFailureAndDefault_AtNativeSize()
        {
            var expectedSize = Unsafe.SizeOf<Result<int, SampleErrorCode>>();

            var ok = Result<int, SampleErrorCode>.Success(12345);
            var okBytes = MemoryPackSerializer.Serialize(ok);
            Assert.That(okBytes.Length, Is.EqualTo(expectedSize));
            Assert.That(MemoryPackSerializer.Deserialize<Result<int, SampleErrorCode>>(okBytes), Is.EqualTo(ok));

            var err = Result<int, SampleErrorCode>.Failure(SampleErrorCode.NotFound);
            var errBytes = MemoryPackSerializer.Serialize(err);
            Assert.That(errBytes.Length, Is.EqualTo(expectedSize));
            var rtErr = MemoryPackSerializer.Deserialize<Result<int, SampleErrorCode>>(errBytes);
            Assert.That(rtErr.IsFailure, Is.True);
            Assert.That(rtErr.Error, Is.EqualTo(SampleErrorCode.NotFound));

            Result<int, SampleErrorCode> def = default;
            var defBytes = MemoryPackSerializer.Serialize(def);
            Assert.That(defBytes.Length, Is.EqualTo(expectedSize));
            var rtDef = MemoryPackSerializer.Deserialize<Result<int, SampleErrorCode>>(defBytes);
            Assert.That(rtDef.IsFailure, Is.True);
            Assert.That(rtDef.Error, Is.EqualTo(SampleErrorCode.None));

            var longOk = Result<long, byte>.Success(0x0102030405060708L);
            var longErr = Result<long, byte>.Failure(0x5A);
            Assert.That(MemoryPackSerializer.Deserialize<Result<long, byte>>(MemoryPackSerializer.Serialize(longOk)), Is.EqualTo(longOk));
            Assert.That(MemoryPackSerializer.Deserialize<Result<long, byte>>(MemoryPackSerializer.Serialize(longErr)), Is.EqualTo(longErr));
        }

        [Test]
        public void Maybe_ReferenceContaining_RoundTripsSomeAndNone_WithExactWireSize()
        {
            var none = Maybe<string>.None;
            var noneBytes = MemoryPackSerializer.Serialize(none);
            Assert.That(noneBytes, Is.EqualTo(new byte[] { 0 }));
            var rtNone = MemoryPackSerializer.Deserialize<Maybe<string>>(noneBytes);
            Assert.That(rtNone.HasNoValue, Is.True);

            var fromNull = Maybe<string>.From(null);
            Assert.That(MemoryPackSerializer.Serialize(fromNull), Is.EqualTo(new byte[] { 0 }));

            var some = Maybe<string>.From("present");
            var someBytes = MemoryPackSerializer.Serialize(some);
            Assert.That(someBytes.Length, Is.EqualTo(MemoryPackSerializer.Serialize("present").Length + 1));
            Assert.That(someBytes[0], Is.EqualTo(1));
            Assert.That(MemoryPackSerializer.Deserialize<Maybe<string>>(someBytes), Is.EqualTo(some));

            var payloadSome = Maybe<SamplePayload>.From(new SamplePayload { Id = 99, Name = "boss" });
            var payloadSomeBytes = MemoryPackSerializer.Serialize(payloadSome);
            Assert.That(payloadSomeBytes.Length, Is.EqualTo(MemoryPackSerializer.Serialize(payloadSome.Value).Length + 1));
            Assert.That(MemoryPackSerializer.Deserialize<Maybe<SamplePayload>>(payloadSomeBytes), Is.EqualTo(payloadSome));
            Assert.That(MemoryPackSerializer.Serialize(Maybe<SamplePayload>.None), Is.EqualTo(new byte[] { 0 }));

            var structSome = Maybe<ReferenceStruct>.From(new ReferenceStruct { Id = 3, Tag = null });
            var rtStructSome = MemoryPackSerializer.Deserialize<Maybe<ReferenceStruct>>(
                MemoryPackSerializer.Serialize(structSome));
            Assert.That(rtStructSome.HasValue, Is.True);
            Assert.That(rtStructSome.Value.Id, Is.EqualTo(3));
            Assert.That(rtStructSome.Value.Tag, Is.Null);
            Assert.That(MemoryPackSerializer.Serialize(Maybe<ReferenceStruct>.None), Is.EqualTo(new byte[] { 0 }));
        }

        [Test]
        public void Maybe_Unmanaged_RoundTripsSomeZeroAndNone_AtNativeSize()
        {
            var expectedSize = Unsafe.SizeOf<Maybe<int>>();

            var some = Maybe<int>.From(42);
            var zero = Maybe<int>.From(0);
            var none = Maybe<int>.None;

            var someBytes = MemoryPackSerializer.Serialize(some);
            var zeroBytes = MemoryPackSerializer.Serialize(zero);
            var noneBytes = MemoryPackSerializer.Serialize(none);

            Assert.That(someBytes.Length, Is.EqualTo(expectedSize));
            Assert.That(zeroBytes.Length, Is.EqualTo(expectedSize));
            Assert.That(noneBytes.Length, Is.EqualTo(expectedSize));

            Assert.That(MemoryPackSerializer.Deserialize<Maybe<int>>(someBytes), Is.EqualTo(some));
            var rtZero = MemoryPackSerializer.Deserialize<Maybe<int>>(zeroBytes);
            Assert.That(rtZero.HasValue, Is.True);
            Assert.That(rtZero.Value, Is.EqualTo(0));
            Assert.That(MemoryPackSerializer.Deserialize<Maybe<int>>(noneBytes).HasNoValue, Is.True);

            var byteSome = Maybe<byte>.From(0x5A);
            Assert.That(MemoryPackSerializer.Deserialize<Maybe<byte>>(MemoryPackSerializer.Serialize(byteSome)), Is.EqualTo(byteSome));
            Assert.That(MemoryPackSerializer.Deserialize<Maybe<byte>>(MemoryPackSerializer.Serialize(Maybe<byte>.None)).HasNoValue, Is.True);
        }

        [Test]
        public void Collections_ArraysListsDictionariesAndNesting_RoundTrip()
        {
            var refArray = new[]
            {
                Result<string, string>.Success("a"),
                Result<string, string>.Failure("e1"),
                default(Result<string, string>),
            };
            Assert.That(
                MemoryPackSerializer.Deserialize<Result<string, string>[]>(MemoryPackSerializer.Serialize(refArray)),
                Is.EqualTo(refArray));

            var refList = new List<Result<string, string>>(refArray);
            Assert.That(
                MemoryPackSerializer.Deserialize<List<Result<string, string>>>(MemoryPackSerializer.Serialize(refList)),
                Is.EqualTo(refList));

            var refDict = new Dictionary<string, Result<string, string>>
            {
                ["ok"] = Result<string, string>.Success("val"),
                ["err"] = Result<string, string>.Failure("boom"),
                ["def"] = default,
            };
            Assert.That(
                MemoryPackSerializer.Deserialize<Dictionary<string, Result<string, string>>>(MemoryPackSerializer.Serialize(refDict)),
                Is.EqualTo(refDict));

            // Unmanaged collections: List and Dictionary go through GetFormatter<Result<int, SampleErrorCode>>()
            // on netstandard2.1 (Unity) and must agree byte-for-byte with array/top-level serialization.
            var unmanagedArray = new[]
            {
                Result<int, SampleErrorCode>.Success(10),
                Result<int, SampleErrorCode>.Failure(SampleErrorCode.Timeout),
                default(Result<int, SampleErrorCode>),
            };
            var unmanagedList = new List<Result<int, SampleErrorCode>>(unmanagedArray);
            var unmanagedArrayBytes = MemoryPackSerializer.Serialize(unmanagedArray);
            var unmanagedListBytes = MemoryPackSerializer.Serialize(unmanagedList);
            Assert.That(unmanagedListBytes, Is.EqualTo(unmanagedArrayBytes));
            Assert.That(
                MemoryPackSerializer.Deserialize<List<Result<int, SampleErrorCode>>>(unmanagedListBytes),
                Is.EqualTo(unmanagedList));

            var unmanagedDict = new Dictionary<string, Result<int, SampleErrorCode>>
            {
                ["a"] = Result<int, SampleErrorCode>.Success(7),
                ["b"] = Result<int, SampleErrorCode>.Failure(SampleErrorCode.NotFound),
            };
            Assert.That(
                MemoryPackSerializer.Deserialize<Dictionary<string, Result<int, SampleErrorCode>>>(MemoryPackSerializer.Serialize(unmanagedDict)),
                Is.EqualTo(unmanagedDict));

            var maybeList = new List<Maybe<string>> { Maybe<string>.From("x"), Maybe<string>.None, Maybe<string>.From("y") };
            Assert.That(
                MemoryPackSerializer.Deserialize<List<Maybe<string>>>(MemoryPackSerializer.Serialize(maybeList)),
                Is.EqualTo(maybeList));

            var maybeIntArray = new[] { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(0) };
            var maybeIntList = new List<Maybe<int>>(maybeIntArray);
            Assert.That(MemoryPackSerializer.Serialize(maybeIntList), Is.EqualTo(MemoryPackSerializer.Serialize(maybeIntArray)));
            Assert.That(
                MemoryPackSerializer.Deserialize<List<Maybe<int>>>(MemoryPackSerializer.Serialize(maybeIntList)),
                Is.EqualTo(maybeIntList));

            var maybeDict = new Dictionary<string, Maybe<string>>
            {
                ["one"] = Maybe<string>.From("1"),
                ["none"] = Maybe<string>.None,
            };
            Assert.That(
                MemoryPackSerializer.Deserialize<Dictionary<string, Maybe<string>>>(MemoryPackSerializer.Serialize(maybeDict)),
                Is.EqualTo(maybeDict));

            // Nested NOPE types.
            var nestedOkSome = Result<Maybe<string>, string>.Success(Maybe<string>.From("deep"));
            var nestedOkNone = Result<Maybe<string>, string>.Success(Maybe<string>.None);
            var nestedErr = Result<Maybe<string>, string>.Failure("outer");
            Assert.That(MemoryPackSerializer.Deserialize<Result<Maybe<string>, string>>(MemoryPackSerializer.Serialize(nestedOkSome)), Is.EqualTo(nestedOkSome));
            Assert.That(MemoryPackSerializer.Deserialize<Result<Maybe<string>, string>>(MemoryPackSerializer.Serialize(nestedOkNone)), Is.EqualTo(nestedOkNone));
            Assert.That(MemoryPackSerializer.Deserialize<Result<Maybe<string>, string>>(MemoryPackSerializer.Serialize(nestedErr)), Is.EqualTo(nestedErr));

            var maybeOfResult = Maybe<Result<string, string>>.From(Result<string, string>.Failure("inner"));
            Assert.That(MemoryPackSerializer.Deserialize<Maybe<Result<string, string>>>(MemoryPackSerializer.Serialize(maybeOfResult)), Is.EqualTo(maybeOfResult));
            Assert.That(MemoryPackSerializer.Deserialize<Maybe<Result<string, string>>>(MemoryPackSerializer.Serialize(Maybe<Result<string, string>>.None)).HasNoValue, Is.True);

            var resultOfList = Result<List<string>, string>.Success(new List<string> { "p", "q" });
            var rtResultOfList = MemoryPackSerializer.Deserialize<Result<List<string>, string>>(MemoryPackSerializer.Serialize(resultOfList));
            Assert.That(rtResultOfList.IsSuccess, Is.True);
            Assert.That(rtResultOfList.Value, Is.EqualTo(new List<string> { "p", "q" }));
        }

        [Test]
        public void MemoryPackableEnvelope_ObjectLayout_RoundTripsAllMemberKinds()
        {
            var envelope = new ResultEnvelope
            {
                UnmanagedResult = Result<int, SampleErrorCode>.Failure(SampleErrorCode.Timeout),
                UnmanagedMaybe = Maybe<int>.From(77),
                RefResult = Result<string, string>.Success("ok-value"),
                MixedResult = Result<int, string>.Failure("mixed-error"),
                RefValueUnmanagedErrorResult = Result<string, SampleErrorCode>.Failure(SampleErrorCode.NotFound),
                RefMaybe = Maybe<string>.From("memo"),
                PayloadMaybe = Maybe<SamplePayload>.From(new SamplePayload { Id = 4, Name = "npc" }),
                ResultList = new List<Result<string, string>>
                {
                    Result<string, string>.Success("s1"),
                    Result<string, string>.Failure("f1"),
                    default,
                },
                UnmanagedResultArray = new[]
                {
                    Result<int, SampleErrorCode>.Success(1),
                    Result<int, SampleErrorCode>.Failure(SampleErrorCode.NotFound),
                },
                MaybeMap = new Dictionary<string, Maybe<string>>
                {
                    ["k1"] = Maybe<string>.From("v1"),
                    ["k2"] = Maybe<string>.None,
                },
                UnmanagedResultMap = new Dictionary<string, Result<int, SampleErrorCode>>
                {
                    ["u1"] = Result<int, SampleErrorCode>.Success(9),
                    ["u2"] = Result<int, SampleErrorCode>.Failure(SampleErrorCode.Timeout),
                },
            };

            var bytes = MemoryPackSerializer.Serialize(envelope);
            var roundTripped = MemoryPackSerializer.Deserialize<ResultEnvelope>(bytes);

            Assert.That(roundTripped.UnmanagedResult, Is.EqualTo(envelope.UnmanagedResult));
            Assert.That(roundTripped.UnmanagedMaybe, Is.EqualTo(envelope.UnmanagedMaybe));
            Assert.That(roundTripped.RefResult, Is.EqualTo(envelope.RefResult));
            Assert.That(roundTripped.MixedResult, Is.EqualTo(envelope.MixedResult));
            Assert.That(roundTripped.RefValueUnmanagedErrorResult, Is.EqualTo(envelope.RefValueUnmanagedErrorResult));
            Assert.That(roundTripped.RefMaybe, Is.EqualTo(envelope.RefMaybe));
            Assert.That(roundTripped.PayloadMaybe, Is.EqualTo(envelope.PayloadMaybe));
            Assert.That(roundTripped.ResultList, Is.EqualTo(envelope.ResultList));
            Assert.That(roundTripped.UnmanagedResultArray, Is.EqualTo(envelope.UnmanagedResultArray));
            Assert.That(roundTripped.MaybeMap, Is.EqualTo(envelope.MaybeMap));
            Assert.That(roundTripped.UnmanagedResultMap, Is.EqualTo(envelope.UnmanagedResultMap));
        }

        [Test]
        public void MemoryPackableEnvelope_VersionTolerant_SupportsForwardAndBackwardEvolution()
        {
            var v1 = new VersionTolerantEnvelopeV1
            {
                Version = 1,
                Outcome = Result<string, string>.Failure("legacy-error"),
                Note = Maybe<string>.From("hello"),
            };

            var v1Bytes = MemoryPackSerializer.Serialize(v1);
            var v1AsV2 = MemoryPackSerializer.Deserialize<VersionTolerantEnvelopeV2>(v1Bytes);
            Assert.That(v1AsV2.Version, Is.EqualTo(1));
            Assert.That(v1AsV2.Outcome, Is.EqualTo(v1.Outcome));
            Assert.That(v1AsV2.Note, Is.EqualTo(v1.Note));
            Assert.That(v1AsV2.Extra.HasNoValue, Is.True);

            var v2 = new VersionTolerantEnvelopeV2
            {
                Version = 2,
                Outcome = Result<string, string>.Success("new-ok"),
                Note = Maybe<string>.None,
                Extra = Maybe<SamplePayload>.From(new SamplePayload { Id = 8, Name = "extra" }),
            };

            var v2Bytes = MemoryPackSerializer.Serialize(v2);
            var v2AsV1 = MemoryPackSerializer.Deserialize<VersionTolerantEnvelopeV1>(v2Bytes);
            Assert.That(v2AsV1.Version, Is.EqualTo(2));
            Assert.That(v2AsV1.Outcome, Is.EqualTo(v2.Outcome));
            Assert.That(v2AsV1.Note.HasNoValue, Is.True);
        }

        [Test]
        public void CorruptedAndTruncatedPayloads_ThrowMemoryPackSerializationException()
        {
            // Invalid tag bytes and empty buffers for reference-containing Result and Maybe.
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Result<string, string>>(Array.Empty<byte>()));
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Result<string, string>>(new byte[] { 2, 0, 0, 0, 0 }));
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Result<string, string>>(new byte[] { 255, 0, 0, 0, 0 }));

            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Maybe<string>>(Array.Empty<byte>()));
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Maybe<string>>(new byte[] { 2 }));
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Maybe<string>>(new byte[] { 255 }));

            // Corrupt Maybe: tag 1 (Some) followed by null string (-1) is never written by the serializer and must throw.
            var corruptNullSome = new byte[] { 1, 0xFF, 0xFF, 0xFF, 0xFF };
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Maybe<string>>(corruptNullSome));

            // Truncated payloads for Result, Maybe, and collections.
            var truncatedResultString = new byte[] { 1, 0xF5, 0xFF, 0xFF, 0xFF, 0x0A, 0x00, 0x00, 0x00, (byte)'h', (byte)'e' };
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Result<string, string>>(truncatedResultString));

            var truncatedResultFailureString = new byte[] { 0, 0xFB, 0xFF, 0xFF, 0xFF, 0x04, 0x00, 0x00, 0x00, (byte)'b' };
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Result<string, string>>(truncatedResultFailureString));

            var truncatedResultInt = new byte[] { 1, 0x2A, 0x00 };
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Result<int, string>>(truncatedResultInt));

            var truncatedResultTagOnly = new byte[] { 1 };
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Result<string, string>>(truncatedResultTagOnly));

            var truncatedMaybeTagOnly = new byte[] { 1 };
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Maybe<string>>(truncatedMaybeTagOnly));

            var truncatedUnmanagedResult = new byte[Unsafe.SizeOf<Result<int, SampleErrorCode>>() - 1];
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Result<int, SampleErrorCode>>(truncatedUnmanagedResult));

            var truncatedUnmanagedMaybe = new byte[Unsafe.SizeOf<Maybe<int>>() - 1];
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<Maybe<int>>(truncatedUnmanagedMaybe));

            var truncatedList = new byte[] { 2, 0, 0, 0, 1, 0x2A, 0, 0, 0 };
            Assert.Throws<MemoryPackSerializationException>(() =>
                MemoryPackSerializer.Deserialize<List<Result<int, string>>>(truncatedList));
        }

        [Test]
        public void BufferWriterOverload_RoundTripsResultAndMaybe()
        {
            var writer1 = new TestBufferWriter();
            var expectedResult = Result<string, string>.Success("buffered");
            MemoryPackSerializer.Serialize(writer1, expectedResult);
            Assert.That(
                MemoryPackSerializer.Deserialize<Result<string, string>>(writer1.WrittenSpan),
                Is.EqualTo(expectedResult));

            var writer2 = new TestBufferWriter();
            var expectedMaybe = Maybe<string>.From("buffered-maybe");
            MemoryPackSerializer.Serialize(writer2, expectedMaybe);
            Assert.That(
                MemoryPackSerializer.Deserialize<Maybe<string>>(writer2.WrittenSpan),
                Is.EqualTo(expectedMaybe));
        }
    }
}
