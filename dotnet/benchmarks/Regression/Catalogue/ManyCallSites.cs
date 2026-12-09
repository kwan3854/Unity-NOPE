// Many call sites (B-4, rule 2): 16 pipelines per payload type, each with lambdas of its own, so that the delegate
// call inside every NOPE combinator sees 16 targets of about equal weight and dynamic PGO has no single target to
// devirtualize. A game calls Map from hundreds of places; a benchmark with one call site measures the best case.
// The pipelines differ in their constants only, so that they do the same amount of work.
// Every stage fails on some inputs, as in S1.90 and M2.class: in M1.int, Validate fails on every 7th to 13th entity,
// Bind on bits 4 and up of the value (bits that vary within a pipeline: pipeline k only sees i = 16n + k, so the low
// bits are the same on every call) and Ensure on one residue modulo 13. Over 1,000 entities: 106 Validate, 87 Bind
// and 66 Ensure failures, 741 successes; Bind fails in 11 of the 16 pipelines, Ensure in all of them.
// Tap writes s_sink, which goes into the checksum (B-3): a Tap that skipped its action, or ran it twice, changes it.
using NOPE.Runtime.Core.Result;

namespace NOPE.Regression.Catalogue
{
    public sealed partial class Scenarios
    {
        private static int ManyCallSitesInt()
        {
            s_sink = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                switch (i & 15)
                {
                    case 0: sum += I00(i); break;
                    case 1: sum += I01(i); break;
                    case 2: sum += I02(i); break;
                    case 3: sum += I03(i); break;
                    case 4: sum += I04(i); break;
                    case 5: sum += I05(i); break;
                    case 6: sum += I06(i); break;
                    case 7: sum += I07(i); break;
                    case 8: sum += I08(i); break;
                    case 9: sum += I09(i); break;
                    case 10: sum += I10(i); break;
                    case 11: sum += I11(i); break;
                    case 12: sum += I12(i); break;
                    case 13: sum += I13(i); break;
                    case 14: sum += I14(i); break;
                    case 15: sum += I15(i); break;
                    default: break;
                }
            }

            return WithSink(sum);
        }

        private static int ManyCallSitesClass()
        {
            s_sink = 0;
            var sum = 0;
            for (var i = 0; i < N; i++)
            {
                switch (i & 15)
                {
                    case 0: sum += C00(i); break;
                    case 1: sum += C01(i); break;
                    case 2: sum += C02(i); break;
                    case 3: sum += C03(i); break;
                    case 4: sum += C04(i); break;
                    case 5: sum += C05(i); break;
                    case 6: sum += C06(i); break;
                    case 7: sum += C07(i); break;
                    case 8: sum += C08(i); break;
                    case 9: sum += C09(i); break;
                    case 10: sum += C10(i); break;
                    case 11: sum += C11(i); break;
                    case 12: sum += C12(i); break;
                    case 13: sum += C13(i); break;
                    case 14: sum += C14(i); break;
                    case 15: sum += C15(i); break;
                    default: break;
                }
            }

            return WithSink(sum);
        }

        // ---- Result<int, enum>: Map, Bind, Ensure, Tap, Match

        private static int I00(int i)
        {
            return Validate(i, 7)
                .Map(static x => x * 3 + 1)
                .Bind(static x => ((x >> 4) & 7) != 0 ? Result<int, ErrorCode>.Success(x >> 1) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 0, ErrorCode.Blocked)
                .Tap(static x => s_sink += x)
                .Match(static x => x, static e => -(int)e);
        }

        private static int I01(int i)
        {
            return Validate(i, 9)
                .Map(static x => x * 4 + 2)
                .Bind(static x => ((x >> 4) & 15) != 0 ? Result<int, ErrorCode>.Success(x >> 2) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 1, ErrorCode.Blocked)
                .Tap(static x => s_sink ^= x)
                .Match(static x => x, static e => -(int)e - 1);
        }

        private static int I02(int i)
        {
            return Validate(i, 11)
                .Map(static x => x * 5 + 3)
                .Bind(static x => ((x >> 4) & 3) != 0 ? Result<int, ErrorCode>.Success(x >> 3) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 2, ErrorCode.Blocked)
                .Tap(static x => s_sink -= x)
                .Match(static x => x, static e => (int)e * -2);
        }

        private static int I03(int i)
        {
            return Validate(i, 13)
                .Map(static x => x * 6 + 4)
                .Bind(static x => ((x >> 4) & 31) != 0 ? Result<int, ErrorCode>.Success(x >> 1) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 3, ErrorCode.Blocked)
                .Tap(static x => s_sink += x >> 1)
                .Match(static x => x, static e => -4 - (int)e);
        }

        private static int I04(int i)
        {
            return Validate(i, 7)
                .Map(static x => x * 7 + 5)
                .Bind(static x => ((x >> 4) & 7) != 0 ? Result<int, ErrorCode>.Success(x >> 2) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 4, ErrorCode.Blocked)
                .Tap(static x => s_sink += x)
                .Match(static x => x, static e => -(int)e);
        }

        private static int I05(int i)
        {
            return Validate(i, 9)
                .Map(static x => x * 3 + 6)
                .Bind(static x => ((x >> 4) & 15) != 0 ? Result<int, ErrorCode>.Success(x >> 3) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 5, ErrorCode.Blocked)
                .Tap(static x => s_sink ^= x)
                .Match(static x => x, static e => -(int)e - 5);
        }

        private static int I06(int i)
        {
            return Validate(i, 11)
                .Map(static x => x * 4 + 7)
                .Bind(static x => ((x >> 4) & 3) != 0 ? Result<int, ErrorCode>.Success(x >> 1) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 6, ErrorCode.Blocked)
                .Tap(static x => s_sink -= x)
                .Match(static x => x, static e => (int)e * -2);
        }

        private static int I07(int i)
        {
            return Validate(i, 13)
                .Map(static x => x * 5 + 8)
                .Bind(static x => ((x >> 4) & 31) != 0 ? Result<int, ErrorCode>.Success(x >> 2) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 7, ErrorCode.Blocked)
                .Tap(static x => s_sink += x >> 1)
                .Match(static x => x, static e => -8 - (int)e);
        }

        private static int I08(int i)
        {
            return Validate(i, 7)
                .Map(static x => x * 6 + 9)
                .Bind(static x => ((x >> 4) & 7) != 0 ? Result<int, ErrorCode>.Success(x >> 3) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 8, ErrorCode.Blocked)
                .Tap(static x => s_sink += x)
                .Match(static x => x, static e => -(int)e);
        }

        private static int I09(int i)
        {
            return Validate(i, 9)
                .Map(static x => x * 7 + 10)
                .Bind(static x => ((x >> 4) & 15) != 0 ? Result<int, ErrorCode>.Success(x >> 1) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 9, ErrorCode.Blocked)
                .Tap(static x => s_sink ^= x)
                .Match(static x => x, static e => -(int)e - 9);
        }

        private static int I10(int i)
        {
            return Validate(i, 11)
                .Map(static x => x * 3 + 11)
                .Bind(static x => ((x >> 4) & 3) != 0 ? Result<int, ErrorCode>.Success(x >> 2) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 10, ErrorCode.Blocked)
                .Tap(static x => s_sink -= x)
                .Match(static x => x, static e => (int)e * -2);
        }

        private static int I11(int i)
        {
            return Validate(i, 13)
                .Map(static x => x * 4 + 12)
                .Bind(static x => ((x >> 4) & 31) != 0 ? Result<int, ErrorCode>.Success(x >> 3) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 11, ErrorCode.Blocked)
                .Tap(static x => s_sink += x >> 1)
                .Match(static x => x, static e => -12 - (int)e);
        }

        private static int I12(int i)
        {
            return Validate(i, 7)
                .Map(static x => x * 5 + 13)
                .Bind(static x => ((x >> 4) & 7) != 0 ? Result<int, ErrorCode>.Success(x >> 1) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 12, ErrorCode.Blocked)
                .Tap(static x => s_sink += x)
                .Match(static x => x, static e => -(int)e);
        }

        private static int I13(int i)
        {
            return Validate(i, 9)
                .Map(static x => x * 6 + 14)
                .Bind(static x => ((x >> 4) & 15) != 0 ? Result<int, ErrorCode>.Success(x >> 2) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 0, ErrorCode.Blocked)
                .Tap(static x => s_sink ^= x)
                .Match(static x => x, static e => -(int)e - 13);
        }

        private static int I14(int i)
        {
            return Validate(i, 11)
                .Map(static x => x * 7 + 15)
                .Bind(static x => ((x >> 4) & 3) != 0 ? Result<int, ErrorCode>.Success(x >> 3) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 1, ErrorCode.Blocked)
                .Tap(static x => s_sink -= x)
                .Match(static x => x, static e => (int)e * -2);
        }

        private static int I15(int i)
        {
            return Validate(i, 13)
                .Map(static x => x * 3 + 16)
                .Bind(static x => ((x >> 4) & 31) != 0 ? Result<int, ErrorCode>.Success(x >> 1) : ErrorCode.OutOfRange)
                .Ensure(static x => x % 13 != 2, ErrorCode.Blocked)
                .Tap(static x => s_sink += x >> 1)
                .Match(static x => x, static e => -16 - (int)e);
        }

        // ---- Result<class, string>: Ensure, Bind (a second lookup), Tap, Map, Match

        private static int C00(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "dead")
                .Bind(static e => Find((e.Id + 17) % N))
                .Tap(static e => s_sink += e.Id)
                .Map(static e => e.Hp + 1)
                .Ensure(static hp => hp > 52, "low hp")
                .Match(static hp => hp, static err => err.Length);
        }

        private static int C01(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "gone")
                .Bind(static e => Find((e.Id + 19) % N))
                .Tap(static e => s_sink ^= e.Team)
                .Map(static e => e.Hp + 2)
                .Ensure(static hp => hp > 54, "too weak")
                .Match(static hp => hp, static err => -err.Length);
        }

        private static int C02(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "inactive")
                .Bind(static e => Find((e.Id + 21) % N))
                .Tap(static e => s_sink += e.Hp & 7)
                .Map(static e => e.Hp + 3)
                .Ensure(static hp => hp > 56, "fading")
                .Match(static hp => hp, static err => err.Length * 2);
        }

        private static int C03(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "destroyed")
                .Bind(static e => Find((e.Id + 23) % N))
                .Tap(static e => s_sink -= e.Id >> 2)
                .Map(static e => e.Hp + 4)
                .Ensure(static hp => hp > 58, "out of range")
                .Match(static hp => hp, static err => err.Length + 3);
        }

        private static int C04(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "dead")
                .Bind(static e => Find((e.Id + 25) % N))
                .Tap(static e => s_sink += e.Id)
                .Map(static e => e.Hp + 1)
                .Ensure(static hp => hp > 60, "low hp")
                .Match(static hp => hp, static err => err.Length);
        }

        private static int C05(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "gone")
                .Bind(static e => Find((e.Id + 27) % N))
                .Tap(static e => s_sink ^= e.Team)
                .Map(static e => e.Hp + 2)
                .Ensure(static hp => hp > 62, "too weak")
                .Match(static hp => hp, static err => -err.Length);
        }

        private static int C06(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "inactive")
                .Bind(static e => Find((e.Id + 29) % N))
                .Tap(static e => s_sink += e.Hp & 7)
                .Map(static e => e.Hp + 3)
                .Ensure(static hp => hp > 64, "fading")
                .Match(static hp => hp, static err => err.Length * 2);
        }

        private static int C07(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "destroyed")
                .Bind(static e => Find((e.Id + 31) % N))
                .Tap(static e => s_sink -= e.Id >> 2)
                .Map(static e => e.Hp + 4)
                .Ensure(static hp => hp > 66, "out of range")
                .Match(static hp => hp, static err => err.Length + 7);
        }

        private static int C08(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "dead")
                .Bind(static e => Find((e.Id + 33) % N))
                .Tap(static e => s_sink += e.Id)
                .Map(static e => e.Hp + 1)
                .Ensure(static hp => hp > 68, "low hp")
                .Match(static hp => hp, static err => err.Length);
        }

        private static int C09(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "gone")
                .Bind(static e => Find((e.Id + 35) % N))
                .Tap(static e => s_sink ^= e.Team)
                .Map(static e => e.Hp + 2)
                .Ensure(static hp => hp > 70, "too weak")
                .Match(static hp => hp, static err => -err.Length);
        }

        private static int C10(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "inactive")
                .Bind(static e => Find((e.Id + 37) % N))
                .Tap(static e => s_sink += e.Hp & 7)
                .Map(static e => e.Hp + 3)
                .Ensure(static hp => hp > 72, "fading")
                .Match(static hp => hp, static err => err.Length * 2);
        }

        private static int C11(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "destroyed")
                .Bind(static e => Find((e.Id + 39) % N))
                .Tap(static e => s_sink -= e.Id >> 2)
                .Map(static e => e.Hp + 4)
                .Ensure(static hp => hp > 74, "out of range")
                .Match(static hp => hp, static err => err.Length + 11);
        }

        private static int C12(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "dead")
                .Bind(static e => Find((e.Id + 41) % N))
                .Tap(static e => s_sink += e.Id)
                .Map(static e => e.Hp + 1)
                .Ensure(static hp => hp > 76, "low hp")
                .Match(static hp => hp, static err => err.Length);
        }

        private static int C13(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "gone")
                .Bind(static e => Find((e.Id + 43) % N))
                .Tap(static e => s_sink ^= e.Team)
                .Map(static e => e.Hp + 2)
                .Ensure(static hp => hp > 78, "too weak")
                .Match(static hp => hp, static err => -err.Length);
        }

        private static int C14(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "inactive")
                .Bind(static e => Find((e.Id + 45) % N))
                .Tap(static e => s_sink += e.Hp & 7)
                .Map(static e => e.Hp + 3)
                .Ensure(static hp => hp > 80, "fading")
                .Match(static hp => hp, static err => err.Length * 2);
        }

        private static int C15(int i)
        {
            return Find(i)
                .Ensure(static e => e.Alive, "destroyed")
                .Bind(static e => Find((e.Id + 47) % N))
                .Tap(static e => s_sink -= e.Id >> 2)
                .Map(static e => e.Hp + 4)
                .Ensure(static hp => hp > 82, "out of range")
                .Match(static hp => hp, static err => err.Length + 15);
        }
    }
}
