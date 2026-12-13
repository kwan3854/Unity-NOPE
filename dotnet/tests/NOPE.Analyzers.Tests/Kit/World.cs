namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// The code every rule test starts from: a class <c>Game</c> with one method per shape of return value.
    /// A test adds the members it is about with <see cref="Check.Members"/>. Bodies are <c>throw null</c>:
    /// the code is compiled and analyzed, never run.
    /// </summary>
    internal static class World
    {
        public const string Usings = "using System; using System.Collections.Generic; using System.Threading; using System.Threading.Tasks; using Cysharp.Threading.Tasks; using NOPE.Runtime.Core; using NOPE.Runtime.Core.Maybe; using NOPE.Runtime.Core.Result; using UnityEngine;\n";

        public const string Declarations = @"
public interface IStore
{
    Result<int, string> Save();
    Task<Result<int, string>> SaveTask();
    UniTask<Result<int, string>> SaveUniTask();
}

public sealed class WrappedException : Exception
{
    public WrappedException(Exception inner) : base(""wrapped"", inner) { }
}

public sealed class LevelCanceledException : OperationCanceledException
{
}

public partial class Game
{
    public IStore store;
    public Game other;
    public Func<Result<int, string>> saveDelegate;
    public Func<Task<Result<int, string>>> saveTaskDelegate;
    public CancellationToken token;
    public CancellationTokenSource tokenSource;

    public Result<int, string> Save() => throw null;
    public static Result<int, string> SaveStatic() => throw null;
    public Result<Unit, Exception> SaveUnit() => throw null;
    public Task<Result<int, string>> SaveTask() => throw null;
    public ValueTask<Result<int, string>> SaveValueTask() => throw null;
    public UniTask<Result<int, string>> SaveUniTask() => throw null;
    public Awaitable<Result<int, string>> SaveAwaitable() => throw null;
    public Task<Task<Result<int, string>>> SaveTaskOfTask() => throw null;
    public Task<Task<Task<Result<int, string>>>> SaveTaskOfTaskOfTask() => throw null;
    public T Make<T>() => throw null;

    public Maybe<int> Find() => throw null;
    public int Count() => throw null;
    public Task<int> CountTask() => throw null;
    public UniTask<int> CountUniTask() => throw null;
    public Awaitable<int> CountAwaitable() => throw null;
    public Task WorkTask() => throw null;
    public ValueTask WorkValueTask() => throw null;
    public UniTask WorkUniTask() => throw null;
    public Awaitable WorkAwaitable() => throw null;
    public IAsyncEnumerable<int> Stream() => throw null;
    public IAsyncDisposable Open() => throw null;
    public void Work() { }
    public void Use(Result<int, string> result) { }
    public void Log(object value) { }
}
";

        /// <summary>The world plus the members of one test, as members of <c>Game</c>.</summary>
        public static string With(string members)
        {
            return Usings + Declarations + "\npublic partial class Game\n{\n" + members + "\n}\n";
        }
    }

    /// <summary>The short form of the rule tests.</summary>
    internal static class Check
    {
        /// <summary>Adds <paramref name="members"/> to <c>Game</c>, analyzes, and compares the reported lines with the <c>// expect</c> markers.</summary>
        public static Outcome Members(string members)
        {
            return AnalyzerCase.Of(World.With(members)).Verify();
        }

        /// <summary>As <see cref="Members"/>, against NOPE.Runtime with its Awaitable overloads (<see cref="References.AllWithAwaitable"/>).</summary>
        public static Outcome MembersWithAwaitable(string members)
        {
            return AnalyzerCase.Of(World.With(members)).Referencing(References.AllWithAwaitable).Verify();
        }

        /// <summary>As <see cref="Members"/>, in a compilation that also references UnityEngine.Object (<see cref="UnityObjects"/>).</summary>
        public static Outcome MembersWithUnityObjects(string members)
        {
            return AnalyzerCase.Of(World.With(members)).Referencing(UnityObjects.All).Verify();
        }

        /// <summary>As <see cref="MembersWithUnityObjects"/>, against NOPE.Runtime with its Awaitable overloads.</summary>
        public static Outcome MembersWithUnityObjectsAndAwaitable(string members)
        {
            return AnalyzerCase.Of(World.With(members)).Referencing(UnityObjects.AllWithAwaitable).Verify();
        }

        /// <summary>Analyzes a complete source file and compares the reported lines with the markers.</summary>
        public static Outcome Source(string source)
        {
            return AnalyzerCase.Of(source).Verify();
        }
    }
}
