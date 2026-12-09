// Behavioral test double of UnityEngine.AsyncOperation, as far as the Unity adapters use it:
//   * isDone turns true once, when the operation completes,
//   * `completed` is raised once, on completion, and then forgets its handlers,
//   * a handler added after completion is invoked at once, inside the `add` (Unity does the same).
// Unity raises `completed` on the main thread; here it runs on the thread that completes the operation.
using System;

namespace UnityEngine
{
    public class AsyncOperation
    {
        private Action<AsyncOperation> _completed;

        public bool isDone { get; private set; }

        public float progress => isDone ? 1f : 0f;

        public event Action<AsyncOperation> completed
        {
            add
            {
                if (isDone)
                {
                    value(this);
                    return;
                }

                _completed += value;
            }
            remove
            {
                _completed -= value;
            }
        }

        /// <summary>The number of handlers waiting for `completed` (test inspection).</summary>
        internal int HandlerCount => _completed == null ? 0 : _completed.GetInvocationList().Length;

        internal void Complete()
        {
            if (isDone) throw new InvalidOperationException("The double completes an operation once.");
            isDone = true;
            var handlers = _completed;
            _completed = null;
            handlers?.Invoke(this);
        }
    }
}
