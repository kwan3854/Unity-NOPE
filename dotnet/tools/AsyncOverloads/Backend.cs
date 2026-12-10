using System.Collections.Generic;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// One flavor of the async overloads, and the one place where its <c>#if</c> condition is written (#101). Every
    /// generated block of the runtime opens with <see cref="Condition"/>; changing it here and running <c>generate</c>
    /// changes every generated file. What still names the condition by hand: the files of <see cref="HandWritten"/>,
    /// <c>dotnet/tools/ApiCoverage/BuildRegions.cs</c> (a test keeps it equal to this table) and the asmdef.
    /// </summary>
    internal sealed class Backend
    {
        public static readonly Backend UniTask = new Backend("UniTask", "NOPE_UNITASK", "Cysharp.Threading.Tasks", "UniTask", "Async");

        public static readonly Backend Awaitable = new Backend("Awaitable", "NOPE_AWAITABLE", "UnityEngine", "Awaitable", "Awaitable");

        /// <summary>The backends in the order their blocks appear in a runtime file.</summary>
        public static readonly IReadOnlyList<Backend> All = new[] { UniTask, Awaitable };

        /// <summary>
        /// The condition of #82's synchronous fast path of the UniTask task-receiver overloads: Unity's Mono and IL2CPP,
        /// and the .NET build that the tests, coverage and mutation testing measure (docs/design/02-async-architecture.md,
        /// A-1). Only the UniTask blocks use it.
        /// </summary>
        public const string FastPathCondition = "ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH";

        private Backend(string name, string condition, string usingNamespace, string taskType, string suffix)
        {
            Name = name;
            Condition = condition;
            UsingNamespace = usingNamespace;
            TaskType = taskType;
            Suffix = suffix;
        }

        /// <summary>The name of the backend in messages and in the template directives (<c>@uniTask</c>, <c>@awaitable</c>).</summary>
        public string Name { get; }

        /// <summary>The <c>#if</c> condition of the backend's blocks.</summary>
        public string Condition { get; }

        /// <summary>The namespace of the task type, imported at the top of every generated file.</summary>
        public string UsingNamespace { get; }

        /// <summary>What <c>$Task</c> stands for.</summary>
        public string TaskType { get; }

        /// <summary>
        /// What <c>$Async</c> stands for: the suffix of the parameter names that differ between the backends
        /// (<c>predicateAsync</c> and <c>predicateAwaitable</c>). Parameter names are public API, so the two stay.
        /// </summary>
        public string Suffix { get; }
    }
}
