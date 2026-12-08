// Present in every variant, including "base": a project that already uses UniTask and Task
// with plain payloads. Size deltas between variants then show what the Result library adds.
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace PositioningBench
{
    public static class BaseAsync
    {
        public static bool Suspend;

        public static async UniTask<int> OnUniTask(int x)
        {
            if (Suspend) await UniTask.Yield();
            return x + 1;
        }

        public static async Task<int> OnTask(int x)
        {
            if (Suspend) await Task.Yield();
            return x + 1;
        }

        public static int Touch()
        {
            return OnUniTask(1).GetAwaiter().GetResult() + OnTask(1).GetAwaiter().GetResult();
        }
    }
}
