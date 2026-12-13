// The adapters' check of the stripped players (#224; Opus N8 of #222). NOPE's Unity adapters are compiled into every
// size player (NOPE.Runtime.asmdef's versionDefines; the size projects hold the modules jsonserialize and
// unitywebrequest), but no row of the catalogue calls them. Here the players of the configuration full run each once,
// with NOPE as a game installs it and a link.xml that never names it:
// - NopeJson on a [Serializable] class;
// - NopeWebRequest on UniTask and on Awaitable, over a file:// URL and a refused loopback port (no network), each
//   chained into NopeJson with Bind and Map.
// This is not a row of catalogue.json: the adapters have no CFE counterpart, and a request completes over real frames,
// not within one call of the harness's driver. The player's -headToHeadMode adapters (Player/HeadToHeadPlayer.cs) runs
// it, frames running while a request waits. Each check writes "id<TAB>value"; tools/headtohead.py ADAPTER_CHECKS holds
// what each must return (an error's kind, never its message, which is Unity's).
// Then Allocation (#164) measures what a request allocates in this player, by hand and through each adapter, which the
// allocation suite cannot do in Unity (a request completes over frames); see the comment above Allocation.
// Players only: H2H_ADAPTERS, set through H2HAdapters in Variants/HeadToHead.targets, for the configuration full.
#if H2H_ADAPTERS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Scripting;

namespace NOPE.HeadToHead
{
    public static class Adapters
    {
        /// <summary>The file the requests read: 44 bytes of UTF-8, no byte order mark.</summary>
        public const string Json = "{\"level\":7,\"weapon\":\"sword\",\"slots\":[3,1,4]}";

        /// <summary>What JsonUtility fills: public fields of a [Serializable] class.</summary>
        [Serializable]
        public sealed class Loadout
        {
            public int level;
            public string weapon;
            public int[] slots;
        }

        public static IEnumerator Run(List<string> lines)
        {
            lines.Add("json.from\t" + Text(NopeJson.FromJson<Loadout>(Json).Map(l => Describe(l))));
            var kept = new Loadout { level = 2, weapon = "axe", slots = new int[0] };
            lines.Add("json.overwrite\t" + Text(NopeJson.FromJsonOverwrite("{\"weapon\":\"bow\"}", kept).Map(l => Describe(l))));
            lines.Add("json.empty\t" + Text(NopeJson.FromJson<Loadout>(" ").Map(l => Describe(l))));
            lines.Add("json.invalid\t" + Text(NopeJson.FromJson<Loadout>("{\"level\":").Map(l => Describe(l))));

            var path = Path.Combine(Application.temporaryCachePath, "nope-224-adapters-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, Json);
            try
            {
                var url = new Uri(path).AbsoluteUri;
                var refused = ClosedPortUrl();

                var text = NopeWebRequest.GetTextUniTask(url).Bind(json => NopeJson.FromJson<Loadout>(json)).Map(l => Describe(l)).GetAwaiter();
                while (!text.IsCompleted) yield return null;
                lines.Add("web.text.unitask\t" + Text(text.GetResult()));

                var bytes = NopeWebRequest.GetBytesUniTask(url).Map(b => Count(b)).GetAwaiter();
                while (!bytes.IsCompleted) yield return null;
                lines.Add("web.bytes.unitask\t" + Text(bytes.GetResult()));

                var down = NopeWebRequest.GetTextUniTask(refused).GetAwaiter();
                while (!down.IsCompleted) yield return null;
                lines.Add("web.refused.unitask\t" + Text(down.GetResult()));

                var awaitedText = NopeWebRequest.GetTextAwaitable(url).Bind(json => NopeJson.FromJson<Loadout>(json)).Map(l => Describe(l)).GetAwaiter();
                while (!awaitedText.IsCompleted) yield return null;
                lines.Add("web.text.awaitable\t" + Text(awaitedText.GetResult()));

                var awaitedBytes = NopeWebRequest.GetBytesAwaitable(url).Map(b => Count(b)).GetAwaiter();
                while (!awaitedBytes.IsCompleted) yield return null;
                lines.Add("web.bytes.awaitable\t" + Text(awaitedBytes.GetResult()));

                var awaitedDown = NopeWebRequest.GetTextAwaitable(refused).GetAwaiter();
                while (!awaitedDown.IsCompleted) yield return null;
                lines.Add("web.refused.awaitable\t" + Text(awaitedDown.GetResult()));
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static string Describe(Loadout l)
        {
            var slots = l.slots == null || l.slots.Length == 0 ? "-" : string.Join(",", Array.ConvertAll(l.slots, s => s.ToString(CultureInfo.InvariantCulture)));
            return "level " + l.level.ToString(CultureInfo.InvariantCulture) + ", weapon " + l.weapon + ", slots " + slots;
        }

        private static string Count(byte[] b) => b.Length.ToString(CultureInfo.InvariantCulture) + " bytes";

        /// <summary>"ok " and the value, or the error's kind (its message is Unity's, and differs between versions).</summary>
        private static string Text(Result<string, NopeError> r) => r.IsSuccess ? "ok " + r.Value : r.Error.Kind.ToString();

        // ---- #164: what a request allocates in this player
        //
        // The allocation suite measures calls that complete within one frame, and a request completes over frames, so the
        // suite measures the requests on .NET only (docs/testing/allocation-baseline.md, "Unity adapters"). Here a release
        // player measures them over frames, the way the head-to-head players measure heap B/op (Regression/Player/Runtime/
        // FrameSliced.cs, GcOff): after a full collection GarbageCollector.GCMode is Manual, so every allocation stays on the
        // heap. GC.GetTotalMemory(false) grows by whole blocks, and the first allocations refill the free slots that the
        // collection left, so a drain phase runs first and only the second phase is measured. A phase ends when the heap
        // has grown by PhaseBytes, or after MaxRequests requests (MaxReads reads, MaxFrames frames). PhaseBytes is above
        // what MaxRequests of the largest request allocate (about 1.9 KB each, 7.7 MB), so every request row ends at
        // MaxRequests, where a 4 KB block is a byte per request (#281 review, B2: at 2 MB the rows ended near 1,150
        // requests, 3.5 B a block). The heap starts small in this player, and the first row that allocates paid for
        // growing it: the collector's own tables grow with the heap and with the objects that wait for finalization, and
        // stay grown (#281 review, B1: hand.text read 49 to 71 B per request above the same requests run later). So the
        // rows run after a warm-up that is not recorded: the row hand.error, the most bytes of any row, and hand.text, the
        // most requests (finalizable objects) of any row. Requests run Batch at a time, the player loop running until each
        // has completed. The rows "hand.*" make the same request by hand: an adapter that costs what its row by hand costs
        // allocates nothing of its own. The heap counts every thread, and nothing else runs here (file:// and a refused
        // loopback port, no server thread); the row "frames" measures the frames alone. Each row writes "id<TAB>growth
        // count frames collections", or "id<TAB>failed: <exception>"; tools/headtohead.py ADAPTER_ALLOCATION reads them.
        // Advisory (B-6): a row that fails does not fail the run.
        private const int Batch = 32;
        private const int WarmupRounds = 4;
        private const long PhaseBytes = 16L << 20;
        private const int MaxRequests = 4096;
        private const int ReadsPerRound = 1024;
        private const int MaxReads = 1 << 20;
        private const int MaxFrames = 4096;

        private enum Row
        {
            Frames,
            HandText,
            HandBytes,
            HandSent,
            HandRefused,
            UniTaskText,
            UniTaskBytes,
            UniTaskSend,
            UniTaskRefused,
            AwaitableText,
            AwaitableBytes,
            AwaitableSend,
            AwaitableRefused,
            HandError,
            ToResultSucceeded,
            ToResultFailed,
        }

        /// <summary>The ids of the rows, in the order of <see cref="Row"/>: tools/headtohead.py ADAPTER_ALLOCATION.</summary>
        private static readonly string[] RowIds =
        {
            "frames",
            "hand.text", "hand.bytes", "hand.sent", "hand.refused",
            "unitask.text", "unitask.bytes", "unitask.send", "unitask.refused",
            "awaitable.text", "awaitable.bytes", "awaitable.send", "awaitable.refused",
            "hand.error", "toresult.succeeded", "toresult.failed",
        };

        // What a round keeps between its start and its end, allocated once, before any measurement.
        private static readonly UnityWebRequest[] s_requests = new UnityWebRequest[Batch];
        private static readonly UnityWebRequestAsyncOperation[] s_operations = new UnityWebRequestAsyncOperation[Batch];
        private static readonly UniTask<Result<string, NopeError>>.Awaiter[] s_uniTaskText = new UniTask<Result<string, NopeError>>.Awaiter[Batch];
        private static readonly UniTask<Result<byte[], NopeError>>.Awaiter[] s_uniTaskBytes = new UniTask<Result<byte[], NopeError>>.Awaiter[Batch];
        private static readonly UniTask<Result<UnityWebRequest, NopeError>>.Awaiter[] s_uniTaskSent = new UniTask<Result<UnityWebRequest, NopeError>>.Awaiter[Batch];
        private static readonly Awaitable<Result<string, NopeError>>.Awaiter[] s_awaitableText = new Awaitable<Result<string, NopeError>>.Awaiter[Batch];
        private static readonly Awaitable<Result<byte[], NopeError>>.Awaiter[] s_awaitableBytes = new Awaitable<Result<byte[], NopeError>>.Awaiter[Batch];
        private static readonly Awaitable<Result<UnityWebRequest, NopeError>>.Awaiter[] s_awaitableSent = new Awaitable<Result<UnityWebRequest, NopeError>>.Awaiter[Batch];

        // Sinks: what a round reads stays reachable until the next read, so no read is optimized away.
        private static string s_text;
        private static byte[] s_bytes;
        private static long s_code;
        private static Result<string, NopeError> s_textResult;
        private static Result<byte[], NopeError> s_bytesResult;
        private static Result<UnityWebRequest, NopeError> s_sentResult;
        private static long s_frames;

        public static IEnumerator Allocation(List<string> lines)
        {
            var path = Path.Combine(Application.temporaryCachePath, "nope-164-allocation-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, Json);
            try
            {
                var url = new Uri(path).AbsoluteUri;
                var refused = ClosedPortUrl();

                // The warm-up. A warm-up that fails leaves it to the rows to say why: they make the same requests and reads.
                foreach (var warmup in new[] { Row.HandError, Row.HandText })
                {
                    var work = Run(Measure(warmup, url, refused, new long[4]), new string[1]);
                    while (work.MoveNext()) yield return work.Current;
                }

                for (var row = Row.Frames; row <= Row.ToResultFailed; row++)
                {
                    var result = new long[4];
                    var error = new string[1];
                    var work = Run(Measure(row, url, refused, result), error);
                    while (work.MoveNext()) yield return work.Current;
                    var failed = error[0];

                    lines.Add(RowIds[(int)row] + "\t" + (failed != null
                        ? "failed: " + failed.Replace('\t', ' ').Replace('\n', ' ')
                        : string.Join(" ", Array.ConvertAll(result, n => n.ToString(CultureInfo.InvariantCulture)))));
                }
            }
            finally
            {
                File.Delete(path);
            }
        }

        /// <summary>Runs <paramref name="work"/> to its end, or until it throws: then error[0] says what it threw.</summary>
        private static IEnumerator Run(IEnumerator work, string[] error)
        {
            while (true)
            {
                bool more;
                try
                {
                    more = work.MoveNext();
                }
                catch (Exception e)
                {
                    error[0] = e.GetType().Name + ": " + e.Message;
                    yield break;
                }

                if (!more) yield break;
                yield return work.Current;
            }
        }

        /// <summary>One row: result is [growth of the measured phase, its requests (reads, frames), its frames, collections].</summary>
        private static IEnumerator Measure(Row row, string url, string refused, long[] result)
        {
            UnityWebRequest finished = null;
            if (row >= Row.HandError)
            {
                finished = UnityWebRequest.Get(row == Row.ToResultSucceeded ? url : refused);
                var operation = finished.SendWebRequest();
                while (!operation.isDone) yield return null;
                var expected = row == Row.ToResultSucceeded ? UnityWebRequest.Result.Success : UnityWebRequest.Result.ConnectionError;
                if (finished.result != expected) throw new InvalidOperationException("the request ended in " + finished.result + ", not " + expected);
            }

            try
            {
                for (var w = 0; w < WarmupRounds; w++)
                {
                    Start(row, url, refused, finished);
                    do
                    {
                        s_frames++;
                        yield return null;
                    }
                    while (!Done(row));

                    Finish(row);
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                var mode = GarbageCollector.GCMode;
                GarbageCollector.GCMode = GarbageCollector.Mode.Manual;
                try
                {
                    // A player where the mode does not apply would measure what the collector left (FrameSliced reads it as
                    // gc_off_mode); the collections column would show it too, but only once a collection ran.
                    if (GarbageCollector.GCMode != GarbageCollector.Mode.Manual) throw new InvalidOperationException("GarbageCollector.GCMode stayed " + GarbageCollector.GCMode);
                    var collections = GC.CollectionCount(0);
                    var max = row == Row.Frames ? MaxFrames : row >= Row.HandError ? MaxReads : MaxRequests;
                    for (var phase = 0; phase < 2; phase++)
                    {
                        var heap = GC.GetTotalMemory(false);
                        var frames = s_frames;
                        long count = 0;
                        while (count < max && GC.GetTotalMemory(false) - heap < PhaseBytes)
                        {
                            Start(row, url, refused, finished);
                            do
                            {
                                s_frames++;
                                yield return null;
                            }
                            while (!Done(row));

                            Finish(row);
                            count += PerRound(row);
                        }

                        result[0] = GC.GetTotalMemory(false) - heap;
                        result[1] = count;
                        result[2] = s_frames - frames;
                    }

                    result[3] = GC.CollectionCount(0) - collections;
                }
                finally
                {
                    GarbageCollector.GCMode = mode;
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
            finally
            {
                if (finished != null) finished.Dispose();

                // A round that threw leaves its requests by hand undisposed.
                for (var i = 0; i < Batch; i++)
                {
                    if (s_requests[i] != null) s_requests[i].Dispose();
                    s_requests[i] = null;
                    s_operations[i] = null;
                }
            }
        }

        private static int PerRound(Row row) => row == Row.Frames ? 1 : row >= Row.HandError ? ReadsPerRound : Batch;

        /// <summary>Starts a round: Batch requests, or ReadsPerRound reads of a finished request, or nothing (the row "frames");
        /// at least one frame passes before the round ends.</summary>
        private static void Start(Row row, string url, string refused, UnityWebRequest finished)
        {
            switch (row)
            {
                case Row.Frames:
                    return;
                case Row.HandError:
                    for (var i = 0; i < ReadsPerRound; i++)
                    {
                        s_text = finished.error;
                        s_code = finished.responseCode;
                    }

                    return;
                case Row.ToResultSucceeded:
                case Row.ToResultFailed:
                    for (var i = 0; i < ReadsPerRound; i++) s_sentResult = finished.ToResult();
                    return;
            }

            for (var i = 0; i < Batch; i++)
            {
                switch (row)
                {
                    case Row.HandText:
                    case Row.HandBytes:
                    case Row.HandSent:
                    case Row.HandRefused:
                        s_requests[i] = UnityWebRequest.Get(row == Row.HandRefused ? refused : url);
                        s_operations[i] = s_requests[i].SendWebRequest();
                        break;
                    case Row.UniTaskText:
                        s_uniTaskText[i] = NopeWebRequest.GetTextUniTask(url).GetAwaiter();
                        break;
                    case Row.UniTaskRefused:
                        s_uniTaskText[i] = NopeWebRequest.GetTextUniTask(refused).GetAwaiter();
                        break;
                    case Row.UniTaskBytes:
                        s_uniTaskBytes[i] = NopeWebRequest.GetBytesUniTask(url).GetAwaiter();
                        break;
                    case Row.UniTaskSend:
                        s_requests[i] = UnityWebRequest.Get(url);
                        s_uniTaskSent[i] = NopeWebRequest.SendUniTask(s_requests[i]).GetAwaiter();
                        break;
                    case Row.AwaitableText:
                        s_awaitableText[i] = NopeWebRequest.GetTextAwaitable(url).GetAwaiter();
                        break;
                    case Row.AwaitableRefused:
                        s_awaitableText[i] = NopeWebRequest.GetTextAwaitable(refused).GetAwaiter();
                        break;
                    case Row.AwaitableBytes:
                        s_awaitableBytes[i] = NopeWebRequest.GetBytesAwaitable(url).GetAwaiter();
                        break;
                    case Row.AwaitableSend:
                        s_requests[i] = UnityWebRequest.Get(url);
                        s_awaitableSent[i] = NopeWebRequest.SendAwaitable(s_requests[i]).GetAwaiter();
                        break;
                }
            }
        }

        /// <summary>True when every request of the round has completed (a round of reads or of frames has nothing to wait for).</summary>
        private static bool Done(Row row)
        {
            if (row == Row.Frames || row >= Row.HandError) return true;
            for (var i = 0; i < Batch; i++)
            {
                bool done;
                switch (row)
                {
                    case Row.UniTaskText:
                    case Row.UniTaskRefused:
                        done = s_uniTaskText[i].IsCompleted;
                        break;
                    case Row.UniTaskBytes:
                        done = s_uniTaskBytes[i].IsCompleted;
                        break;
                    case Row.UniTaskSend:
                        done = s_uniTaskSent[i].IsCompleted;
                        break;
                    case Row.AwaitableText:
                    case Row.AwaitableRefused:
                        done = s_awaitableText[i].IsCompleted;
                        break;
                    case Row.AwaitableBytes:
                        done = s_awaitableBytes[i].IsCompleted;
                        break;
                    case Row.AwaitableSend:
                        done = s_awaitableSent[i].IsCompleted;
                        break;
                    default:
                        done = s_operations[i].isDone;
                        break;
                }

                if (!done) return false;
            }

            return true;
        }

        /// <summary>
        /// Ends a round: reads each result as the adapter or its row by hand does, and disposes each request. A result that
        /// is not what the row means throws, so a row never measures another path than its name says.
        /// </summary>
        private static void Finish(Row row)
        {
            if (row == Row.Frames || row >= Row.HandError) return;

            for (var i = 0; i < Batch; i++)
            {
                switch (row)
                {
                    case Row.HandText:
                        Expect(s_requests[i].result == UnityWebRequest.Result.Success, row);
                        s_text = s_requests[i].downloadHandler.text;
                        break;
                    case Row.HandBytes:
                        Expect(s_requests[i].result == UnityWebRequest.Result.Success, row);
                        s_bytes = s_requests[i].downloadHandler.data;
                        break;
                    case Row.HandSent:
                        Expect(s_requests[i].result == UnityWebRequest.Result.Success, row);
                        break;
                    case Row.HandRefused:
                        Expect(s_requests[i].result == UnityWebRequest.Result.ConnectionError, row);
                        s_text = s_requests[i].error;
                        s_code = s_requests[i].responseCode;
                        break;
                    case Row.UniTaskText:
                    case Row.UniTaskRefused:
                        s_textResult = s_uniTaskText[i].GetResult();
                        Expect(s_textResult.IsSuccess == (row == Row.UniTaskText), row);
                        break;
                    case Row.UniTaskBytes:
                        s_bytesResult = s_uniTaskBytes[i].GetResult();
                        Expect(s_bytesResult.IsSuccess, row);
                        break;
                    case Row.UniTaskSend:
                        s_sentResult = s_uniTaskSent[i].GetResult();
                        Expect(s_sentResult.IsSuccess, row);
                        break;
                    case Row.AwaitableText:
                    case Row.AwaitableRefused:
                        s_textResult = s_awaitableText[i].GetResult();
                        Expect(s_textResult.IsSuccess == (row == Row.AwaitableText), row);
                        break;
                    case Row.AwaitableBytes:
                        s_bytesResult = s_awaitableBytes[i].GetResult();
                        Expect(s_bytesResult.IsSuccess, row);
                        break;
                    case Row.AwaitableSend:
                        s_sentResult = s_awaitableSent[i].GetResult();
                        Expect(s_sentResult.IsSuccess, row);
                        break;
                }

                // The adapters' own requests are disposed by the adapters; the rows by hand and the requests of Send* here.
                if (s_requests[i] != null)
                {
                    s_requests[i].Dispose();
                    s_requests[i] = null;
                }

                s_operations[i] = null;
            }
        }

        private static void Expect(bool ok, Row row)
        {
            if (!ok) throw new InvalidOperationException(RowIds[(int)row] + ": a request did not end as the row means");
        }

        /// <summary>A loopback URL whose port nothing listens on (as the package's smoke tests' LoopbackServer.ClosedPortUrl).</summary>
        private static string ClosedPortUrl()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/nope";
        }
    }
}
#endif
