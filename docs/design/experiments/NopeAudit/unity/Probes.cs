// Semantics probes: observable facts about the shipping package that the design documents quote
// (Unity "fake null", default(Result), ToString, equality comparers and their allocations).
// Runs in the Editor (BuildScript.RunProbesInEditor) and in built players (PlayerRunner).
// Compiled out when the project does not contain the shipping package (AUDIT_NO_CURRENT) and in the code-size
// builds (AUDIT_NO_PROBES), where the probes' own use of the API would be counted as scenario code.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;
#if !AUDIT_NO_CURRENT && !AUDIT_NO_PROBES
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
#endif

namespace NopeAudit
{
    public static class Probes
    {
        const int Iterations = 1000000;

        public static void Report(Action<string> write)
        {
#if !AUDIT_NO_CURRENT && !AUDIT_NO_PROBES
            // --- Unity "fake null": a destroyed object is a live managed reference that compares equal to null.
            var go = new GameObject("probe");
            UnityEngine.Object.DestroyImmediate(go);
            Maybe<GameObject> viaImplicit = go;
            write("fake-null destroyed object\t(go == null)=" + (go == null)
                  + "\tReferenceEquals(go, null)=" + ReferenceEquals(go, null)
                  + "\tgo.Equals(null)=" + go.Equals(null)
                  + "\tMaybe.From(go).HasValue=" + Maybe<GameObject>.From(go).HasValue
                  + "\timplicit conversion HasValue=" + viaImplicit.HasValue);

            var host = new GameObject("probe-host");
            Camera missing = host.GetComponent<Camera>();
            host.TryGetComponent(out Camera viaTryGet);
            write("fake-null missing component\t(c == null)=" + (missing == null)
                  + "\tReferenceEquals(c, null)=" + ReferenceEquals(missing, null)
                  + "\tMaybe.From(GetComponent).HasValue=" + Maybe<Camera>.From(missing).HasValue
                  + "\tMaybe.From(TryGetComponent out).HasValue=" + Maybe<Camera>.From(viaTryGet).HasValue);
            UnityEngine.Object.DestroyImmediate(host);

            // --- default(Result) and null payloads
            var d = default(Result<int, string>);
            write("default(Result<int,string>)\tIsSuccess=" + d.IsSuccess + "\tIsFailure=" + d.IsFailure + "\tError is null=" + (d.Error == null));
            write("null payloads\tSuccess(null).IsSuccess=" + Result<string, string>.Success(null).IsSuccess
                  + "\tFailure(null).IsFailure=" + Result<int, string>.Failure(null).IsFailure
                  + "\tMaybe<int?>.From(null).HasValue=" + Maybe<int?>.From(null).HasValue);

            // --- ToString
            write("ToString\tResult<int,string>.Success(1)=" + Result<int, string>.Success(1)
                  + "\tMaybe<int>.From(1)=" + Maybe<int>.From(1) + "\tdefault(Unit)=" + default(Unit));

            // --- equality comparers picked by the runtime
            write("EqualityComparer<T>.Default\tint=" + EqualityComparer<int>.Default.GetType().Name
                  + "\tErrorCode(enum)=" + EqualityComparer<ErrorCode>.Default.GetType().Name
                  + "\tstring=" + EqualityComparer<string>.Default.GetType().Name
                  + "\tHitInfo(struct, no IEquatable)=" + EqualityComparer<HitInfo>.Default.GetType().Name
                  + "\tUnit(NOPE)=" + EqualityComparer<Unit>.Default.GetType().Name);

            write(Measure("Result<int,ErrorCode> == (success, int compare)", EqualsSuccessInt));
            write(Measure("Maybe<int>.From (null check on a value type)", MaybeFromInt));
            write(Measure("Result<int,ErrorCode> == (failure, enum compare)", EqualsFailureEnum));
            write(Measure("Maybe<ErrorCode> == (enum compare)", EqualsMaybeEnum));
            write(Measure("Result<HitInfo,ErrorCode> == (struct without IEquatable)", EqualsStruct));
            write(Measure("Result<Unit,ErrorCode> == (success, Unit compare)", EqualsUnit));
            write(Measure("Result<int,ErrorCode>.GetHashCode (failure, enum)", HashFailureEnum));
            write(Measure("Result<int,ErrorCode>.GetHashCode (success, int)", HashSuccessInt));
#else
            write("probes skipped (AUDIT_NO_CURRENT or AUDIT_NO_PROBES)");
#endif
        }

#if !AUDIT_NO_CURRENT && !AUDIT_NO_PROBES
        // Boehm (Unity players and Editor) has no per-thread allocation counter, so allocation is detected through
        // the collection count and the heap growth over one million operations.
        static string Measure(string name, Func<int> body)
        {
            body();
            GC.Collect();
            int gc0 = GC.CollectionCount(0);
            long heap0 = GC.GetTotalMemory(false);
            var sw = Stopwatch.StartNew();
            int sink = body();
            sw.Stop();
            long heap1 = GC.GetTotalMemory(false);
            int gc1 = GC.CollectionCount(0);
            return name + "\tns/op=" + (sw.Elapsed.TotalMilliseconds * 1e6 / Iterations).ToString("F1", CultureInfo.InvariantCulture)
                   + "\tcollections=" + (gc1 - gc0) + "\theap growth bytes=" + (heap1 - heap0) + "\tsink=" + sink;
        }

        static int EqualsSuccessInt()
        {
            int n = 0;
            for (int i = 0; i < Iterations; i++)
            {
                var x = Result<int, ErrorCode>.Success(i & 3);
                var y = Result<int, ErrorCode>.Success((i >> 1) & 3);
                if (x == y) n++;
            }
            return n;
        }

        static int MaybeFromInt()
        {
            int n = 0;
            for (int i = 0; i < Iterations; i++)
                if (Maybe<int>.From(i & 3).HasValue) n++;
            return n;
        }

        static int EqualsFailureEnum()
        {
            int n = 0;
            for (int i = 0; i < Iterations; i++)
            {
                var x = Result<int, ErrorCode>.Failure((ErrorCode)(i & 3));
                var y = Result<int, ErrorCode>.Failure((ErrorCode)((i >> 1) & 3));
                if (x == y) n++;
            }
            return n;
        }

        static int EqualsMaybeEnum()
        {
            int n = 0;
            for (int i = 0; i < Iterations; i++)
            {
                var x = Maybe<ErrorCode>.From((ErrorCode)(i & 3));
                var y = Maybe<ErrorCode>.From((ErrorCode)((i >> 1) & 3));
                if (x == y) n++;
            }
            return n;
        }

        static int EqualsStruct()
        {
            int n = 0;
            var hit = new HitInfo { EntityId = 1 };
            for (int i = 0; i < Iterations; i++)
            {
                hit.Layer = i & 3;
                var x = Result<HitInfo, ErrorCode>.Success(hit);
                hit.Layer = (i >> 1) & 3;
                var y = Result<HitInfo, ErrorCode>.Success(hit);
                if (x == y) n++;
            }
            return n;
        }

        static int EqualsUnit()
        {
            int n = 0;
            for (int i = 0; i < Iterations; i++)
            {
                var x = Result<Unit, ErrorCode>.Success(Unit.Value);
                var y = (i & 1) == 0 ? Result<Unit, ErrorCode>.Success(Unit.Value) : Result<Unit, ErrorCode>.Failure(ErrorCode.NotFound);
                if (x == y) n++;
            }
            return n;
        }

        static int HashFailureEnum()
        {
            int n = 0;
            for (int i = 0; i < Iterations; i++) n += Result<int, ErrorCode>.Failure((ErrorCode)(i & 3)).GetHashCode();
            return n;
        }

        static int HashSuccessInt()
        {
            int n = 0;
            for (int i = 0; i < Iterations; i++) n += Result<int, ErrorCode>.Success(i & 3).GetHashCode();
            return n;
        }
#endif
    }
}
