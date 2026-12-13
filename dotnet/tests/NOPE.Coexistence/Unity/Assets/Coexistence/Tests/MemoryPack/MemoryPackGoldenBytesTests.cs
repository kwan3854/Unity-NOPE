using System;
#if !UNITY_5_3_OR_NEWER
using System.IO;
#endif
using MemoryPack;
using NOPE.MemoryPack;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace Coexistence.Tests.MemoryPack
{
    /// <summary>
    /// Verifies wire-format compatibility against golden byte files generated on .NET and committed in
    /// <c>Resources/MemoryPackGolden/</c>. Runs on .NET 8, .NET 9, Unity Mono, and Unity IL2CPP players
    /// (loaded via <c>Resources.Load&lt;TextAsset&gt;</c> inside Unity players).
    /// </summary>
    public sealed class MemoryPackGoldenBytesTests
    {
        [OneTimeSetUp]
        public void RegisterFormatters()
        {
            NopeMemoryPack.RegisterResult<int, SampleErrorCode>();
            NopeMemoryPack.RegisterResult<long, byte>();
            NopeMemoryPack.RegisterResult<string, string>();
            NopeMemoryPack.RegisterMaybe<int>();
            NopeMemoryPack.RegisterMaybe<byte>();
            NopeMemoryPack.RegisterMaybe<string>();
        }

        [Test]
        public void GoldenBytes_ReferenceContainingResult_MatchesDotNetBytes()
        {
            AssertGolden("result_string_string_success", Result<string, string>.Success("hello-nope"));
            AssertGolden("result_string_string_failure", Result<string, string>.Failure("boom"));
            AssertGolden("result_string_string_default", default(Result<string, string>));
        }

        [Test]
        public void GoldenBytes_ReferenceContainingMaybe_MatchesDotNetBytes()
        {
            AssertGolden("maybe_string_some", Maybe<string>.From("hello-nope"));
            AssertGolden("maybe_string_none", Maybe<string>.None);
        }

        [Test]
        public void GoldenBytes_UnmanagedResult_MatchesDotNetBytes()
        {
            AssertGolden("result_int_enum_success", Result<int, SampleErrorCode>.Success(42));
            AssertGolden("result_int_enum_failure", Result<int, SampleErrorCode>.Failure(SampleErrorCode.Timeout));
            AssertGolden("result_int_enum_default", default(Result<int, SampleErrorCode>));
            AssertGolden("result_long_byte_success", Result<long, byte>.Success(0x0102030405060708L));
            AssertGolden("result_long_byte_failure", Result<long, byte>.Failure(0x5A));
            AssertGolden("result_long_byte_default", default(Result<long, byte>));
        }

        [Test]
        public void GoldenBytes_UnmanagedMaybe_MatchesDotNetBytes()
        {
            AssertGolden("maybe_int_some", Maybe<int>.From(42));
            AssertGolden("maybe_int_none", Maybe<int>.None);
            AssertGolden("maybe_byte_some", Maybe<byte>.From(0x5A));
            AssertGolden("maybe_byte_none", Maybe<byte>.None);
        }

        private static void AssertGolden<T>(string name, T expected)
        {
            var golden = LoadGolden(name);
            var deserialized = MemoryPackSerializer.Deserialize<T>(golden);
            Assert.That(deserialized, Is.EqualTo(expected), "Deserializing .NET golden bytes for " + name);

            var reserialized = MemoryPackSerializer.Serialize(expected);
            Assert.That(
                reserialized,
                Is.EqualTo(golden),
                "Serialized bytes for " + name + " differed from .NET golden bytes (" +
                BitConverter.ToString(reserialized) + " vs " + BitConverter.ToString(golden) + ")");
        }

        private static byte[] LoadGolden(string name)
        {
#if UNITY_5_3_OR_NEWER
            var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("MemoryPackGolden/" + name);
            Assert.That(asset, Is.Not.Null, "Missing Resources/MemoryPackGolden/" + name + ".bytes");
            return asset.bytes;
#else
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "MemoryPackGolden", name + ".bytes");
            Assert.That(File.Exists(path), Is.True, "Missing golden byte file: " + path);
            return File.ReadAllBytes(path);
#endif
        }
    }
}
