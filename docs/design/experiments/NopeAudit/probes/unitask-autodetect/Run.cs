// The one pattern that keeps compiling and behaves differently: an expression-bodied lambda that returns a
// UniTask, on a call whose result is discarded.
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

public static class Run
{
    static UniTask SaveThatThrows(int x) => throw new InvalidOperationException("save failed");
    static UniTask Save(int x) => UniTask.CompletedTask;

    public static void Main()
    {
        var result = Result<int, string>.Success(1);

        Console.WriteLine("result.Tap(x => Save(x)) returns " + Name(result.Tap(x => Save(x)).GetType()));

        Statement("result.Tap(x => SaveThatThrows(x));", () => { result.Tap(x => SaveThatThrows(x)); });
        Statement("result.Tap(x => throw ...);", () => { result.Tap(x => throw new InvalidOperationException()); });
    }

    static void Statement(string text, Action statement)
    {
        try
        {
            statement();
            Console.WriteLine(text + " as a statement: no exception reaches the caller");
        }
        catch (InvalidOperationException)
        {
            Console.WriteLine(text + " as a statement: the exception reaches the caller");
        }
    }

    static string Name(Type t)
    {
        if (!t.IsGenericType) return t.Name;
        var args = Array.ConvertAll(t.GetGenericArguments(), Name);
        return t.Name.Substring(0, t.Name.IndexOf('`')) + "<" + string.Join(", ", args) + ">";
    }
}
