// The catalogue of the head-to-head suite (#86; docs/design/positioning.md, section 8.1), in the harness's terms: one
// ScenarioCase per row, OpsPerInvoke purchases per call, a checksum per call. A variant's catalogue is every family in
// this order, each with its hand-written twins first and then the variant's library rows (ILibraryRows). The
// hand-written twins are the same code in both variants, so each library is compared with the floor of its own process,
// and the twins of the two processes show whether the processes are comparable at all.
//
// ../../catalogue.json lists what every variant must register, in order, with each row's library, task type and lambda
// style; tools/headtohead.py and Tests/ compare the two. Rules, as for the regression catalogue (B-1, positioning 8.1):
// - every family is a flow somebody would write, with at least four steps and both outcomes; written once per library,
//   in that library's idiomatic style; every row's checksum must equal its family's hand-written twin's;
// - both lambda styles, always: capturing (what most code looks like) and static (captures nothing);
// - a family is added when a user reports a pattern, never because it favours NOPE;
// - C# 9 and netstandard2.1, so that the Unity players compile the same files.
using System;
using System.Collections.Generic;
using NOPE.Regression.Harness;

namespace NOPE.HeadToHead
{
    /// <summary>The families, in catalogue order.</summary>
    public static class Families
    {
        public const string EnumMixed = "P.enum.mixed";
        public const string EnumOk = "P.enum.ok";
        public const string EnumFail = "P.enum.fail";
        public const string StringMixed = "P.string.mixed";
        public const string StructMixed = "P.struct.mixed";
        public const string StructEqMixed = "P.structeq.mixed";
        public const string Maybe = "M.mixed";
        public const string AsyncCompleted = "A.completed";
        public const string AsyncSuspended = "A.suspended";

        public static readonly string[] All =
        {
            EnumMixed, EnumOk, EnumFail, StringMixed, StructMixed, StructEqMixed, Maybe, AsyncCompleted, AsyncSuspended,
        };

        /// <summary>The ids each family runs over: the mix, except for the two families that isolate one outcome.</summary>
        public static int[] Ids(string family)
        {
            switch (family)
            {
                case EnumOk: return Shop.AffordableIds;
                case EnumFail: return Shop.MissingIds;
                default: return Shop.MixedIds;
            }
        }
    }

    /// <summary>The library rows of one variant: NOPE's or CFE's.</summary>
    public interface ILibraryRows
    {
        /// <summary>Adds the variant's rows of <paramref name="family"/> to <paramref name="rows"/>.</summary>
        void Add(string family, CatalogueBuilder rows);
    }

    /// <summary>Builds a variant's catalogue: every family, the hand-written twins first, then the library's rows.</summary>
    public sealed class CatalogueBuilder
    {
        private readonly List<ScenarioCase> _cases = new List<ScenarioCase>();
        private readonly HashSet<string> _ids = new HashSet<string>(StringComparer.Ordinal);
        private string _family;

        public static IReadOnlyList<ScenarioCase> Create(ILibraryRows library)
        {
            var builder = new CatalogueBuilder();
            foreach (var family in Families.All)
            {
                builder._family = family;
                builder.AddHand(family);
                library.Add(family, builder);
            }

            return builder._cases;
        }

        /// <summary>Adds the row <c>family.suffix</c>; a synchronous family's rows are Sync, an async family's Async.</summary>
        public void Add(string suffix, string name, Func<int> run)
        {
            var id = _family + "." + suffix;
            if (!_ids.Add(id)) throw new InvalidOperationException("the catalogue registers " + id + " twice");
            var kind = _family.StartsWith("A.", StringComparison.Ordinal) ? ScenarioKind.Async : ScenarioKind.Sync;
            // The head-to-head reports allocation, it does not gate it: no zero-allocation mark.
            _cases.Add(new ScenarioCase(id, name, kind, Shop.Ops, ZeroAllocation.None, run));
        }

        private void AddHand(string family)
        {
            var ids = Families.Ids(family);
            switch (family)
            {
                case Families.EnumMixed:
                case Families.EnumOk:
                case Families.EnumFail:
                    Add("hand", "hand-written", () => HandSync.Enum(ids));
                    break;
                case Families.StringMixed:
                    Add("hand", "hand-written", () => HandSync.String(ids));
                    break;
                case Families.StructMixed:
                    Add("hand", "hand-written", () => HandSync.Struct(ids));
                    break;
                case Families.StructEqMixed:
                    Add("hand", "hand-written", () => HandSync.StructEq(ids));
                    break;
                case Families.Maybe:
                    Add("hand", "hand-written", () => HandSync.Lookup(ids));
                    break;
                case Families.AsyncCompleted:
                case Families.AsyncSuspended:
                    var pending = family == Families.AsyncSuspended;
                    Add("unitask.hand", "hand-written async UniTask", () => Drive.UniTask(HandAsync.UniTaskFlow, ids, pending));
                    Add("task.hand", "hand-written async Task", () => Drive.Task(HandAsync.TaskFlow, ids, pending));
                    Add("valuetask.hand", "hand-written async ValueTask", () => Drive.ValueTask(HandAsync.ValueTaskFlow, ids, pending));
#if H2H_AWAITABLE
                    Add("awaitable.hand", "hand-written async Awaitable", () => Drive.Awaitable(HandAsync.AwaitableFlow, ids, pending));
#endif
                    break;
                default:
                    throw new InvalidOperationException("no hand-written twin for " + family);
            }
        }
    }
}
