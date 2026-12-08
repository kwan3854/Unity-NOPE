// Facts about CSharpFunctionalExtensions 3.7.0 that the "Companion" direction has to live with, observed by running
// the library (no claim here comes from reading documentation). The players repeat the first three with the
// netstandard2.0 asset that OpenUPM ships (unity/src/Bench/Correctness.cs).
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Cfe = CSharpFunctionalExtensions;
using Error = NOPE.Error;

internal static class Program
{
    private static int ThrowCanceled() => throw new OperationCanceledException();
    private static object? _sink;

    private static long Bytes(Action action)
    {
        action();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++) action();
        return (GC.GetAllocatedBytesForCurrentThread() - before) / 10_000;
    }

    private static int Main()
    {
        Assembly cfe = typeof(Cfe.Result).Assembly;
        Console.WriteLine("runtime: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
        Console.WriteLine("CFE assembly: " + cfe.GetName().Name + " " + cfe.GetName().Version + ", target framework asset: "
            + (cfe.GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>()?.FrameworkName ?? "?"));
        Console.WriteLine();

        Console.WriteLine("## 1. default values");
        Cfe.Result<int, Error> d1 = default;
        Console.WriteLine("default(CFE Result<int, Error>): IsSuccess = " + d1.IsSuccess + ", IsFailure = " + d1.IsFailure + ", Value = " + (d1.IsSuccess ? d1.Value.ToString() : "n/a"));
        Cfe.Result<string, string> d2 = default;
        Console.WriteLine("default(CFE Result<string, string>): IsSuccess = " + d2.IsSuccess + ", Value is null = " + (d2.IsSuccess && d2.Value is null));
        Cfe.Result d3 = default;
        Console.WriteLine("default(CFE Result): IsSuccess = " + d3.IsSuccess);
        Cfe.UnitResult<Error> d4 = default;
        Console.WriteLine("default(CFE UnitResult<Error>): IsSuccess = " + d4.IsSuccess);
        NOPE.Result<int, Error> own = default;
        Console.WriteLine("default(NOPE prototype Result<int, Error>): IsSuccess = " + own.IsSuccess + ", error = " + (own.TryGetError(out var oe) ? oe.ToString() : "n/a"));
        Console.WriteLine();

        Console.WriteLine("## 2. Result.Try and cancellation");
        try
        {
            Cfe.Result<int> r = Cfe.Result.Try(ThrowCanceled);
            Console.WriteLine("Result.Try(() => throw new OperationCanceledException()): returned IsFailure = " + r.IsFailure + ", Error = \"" + r.Error + "\"");
        }
        catch (OperationCanceledException) { Console.WriteLine("Result.Try: OperationCanceledException propagated"); }
        try
        {
            Cfe.Result<int> r = Cfe.Result.Try(async () => { await Task.Yield(); return ThrowCanceled(); }).GetAwaiter().GetResult();
            Console.WriteLine("Result.Try(async, throws OperationCanceledException after an await): returned IsFailure = " + r.IsFailure + ", Error = \"" + r.Error + "\"");
        }
        catch (OperationCanceledException) { Console.WriteLine("Result.Try(async): OperationCanceledException propagated"); }
        Console.WriteLine();

        Console.WriteLine("## 3. process-wide mutable configuration");
        foreach (Type nested in cfe.GetExportedTypes().Where(t => t.IsNested && t.Name == "Configuration"))
        {
            Console.WriteLine(nested.DeclaringType!.Name + ".Configuration (" + (nested.IsAbstract && nested.IsSealed ? "static class" : "class") + "):");
            foreach (PropertyInfo p in nested.GetProperties(BindingFlags.Public | BindingFlags.Static))
                Console.WriteLine("  static " + p.PropertyType.Name + " " + p.Name + " { " + (p.CanRead ? "get; " : "") + (p.CanWrite ? "set; " : "") + "} = " + (p.GetValue(null) is Delegate ? "(delegate)" : p.GetValue(null) ?? "null"));
            foreach (FieldInfo fi in nested.GetFields(BindingFlags.Public | BindingFlags.Static))
                Console.WriteLine("  static " + fi.FieldType.Name + " " + fi.Name + (fi.IsInitOnly || fi.IsLiteral ? " (read-only)" : " (writable)"));
        }
        Func<Exception, string> saved = Cfe.Result.Configuration.DefaultTryErrorHandler;
        Cfe.Result.Configuration.DefaultTryErrorHandler = e => e is OperationCanceledException ? throw e : e.Message;
        try
        {
            Cfe.Result.Try(ThrowCanceled);
            Console.WriteLine("with a handler that rethrows cancellation installed in the static configuration: Result.Try still returned a failure");
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("with a handler that rethrows cancellation installed in the static configuration: OperationCanceledException propagated"
                + " (a project can fix Try, by mutating process-wide state that every assembly using CFE shares)");
        }
        Cfe.Result.Configuration.DefaultTryErrorHandler = saved;
        Console.WriteLine();

        Console.WriteLine("## 4. allocation when creating results (.NET, bytes per call)");
        Console.WriteLine("Result.Success<int, Error>(5)                 : " + Bytes(() => _sink = null ?? (object?)null ?? Keep(Cfe.Result.Success<int, Error>(5))) + " B");
        Console.WriteLine("Result<int, Error> r = 5 (implicit from T)    : " + Bytes(() => { Cfe.Result<int, Error> r = 5; Keep(r); }) + " B");
        Console.WriteLine("Result<int, string> r = 5 (implicit from T)   : " + Bytes(() => { Cfe.Result<int, string> r = 5; Keep(r); }) + " B");
        Console.WriteLine("Result<int, Error> r = Error.New(..) (failure): " + Bytes(() => { Cfe.Result<int, Error> r = Error.New("x"); Keep(r); }) + " B");
        Console.WriteLine("Result.Failure<int, PlainStruct>(new ..)      : " + Bytes(() => Keep(Cfe.Result.Failure<int, PlainStruct>(new PlainStruct { Code = 3 }))) + " B  (struct error without IEquatable)");
        Console.WriteLine("NOPE prototype Result<int, Error> r = 5       : " + Bytes(() => { NOPE.Result<int, Error> r = 5; Keep(r); }) + " B");
        Console.WriteLine("NOPE prototype failure with Error.New         : " + Bytes(() => { NOPE.Result<int, Error> r = Error.New("x"); Keep(r); }) + " B");
        Console.WriteLine("NOPE prototype failure with PlainStruct       : " + Bytes(() => { NOPE.Result<int, PlainStruct> r = new PlainStruct { Code = 3 }; Keep(r); }) + " B");
        Console.WriteLine();

        Console.WriteLine("## 5. size of the value");
        Console.WriteLine("sizeof CFE Result<int, Error>            = " + Unsafe.SizeOf<Cfe.Result<int, Error>>() + " B");
        Console.WriteLine("sizeof NOPE prototype Result<int, Error> = " + Unsafe.SizeOf<NOPE.Result<int, Error>>() + " B");
        Console.WriteLine("sizeof CFE Maybe<int> = " + Unsafe.SizeOf<Cfe.Maybe<int>>() + " B, NOPE prototype Maybe<int> = " + Unsafe.SizeOf<NOPE.Maybe<int>>() + " B");
        Console.WriteLine();

        Console.WriteLine("## 6. public surface (reflection)");
        Surface("CSharpFunctionalExtensions 3.7.0", cfe);
        Surface("NOPE prototype core (Nope.Core)", typeof(NOPE.Error).Assembly);
        return 0;
    }

    private struct PlainStruct { public int Code; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static object? Keep<T>(in T value) => null;

    private static void Surface(string name, Assembly assembly)
    {
        Type[] types = assembly.GetExportedTypes();
        const BindingFlags all = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        int methods = 0, statics = 0, extensions = 0;
        foreach (Type t in types)
            foreach (MethodInfo m in t.GetMethods(all))
            {
                if (m.IsSpecialName) continue;
                methods++;
                if (m.IsStatic) statics++;
                if (m.IsDefined(typeof(ExtensionAttribute), false)) extensions++;
            }
        string[] results = types.Where(t => !t.IsNested && (t.Name.StartsWith("Result") || t.Name.StartsWith("UnitResult") || t.Name.StartsWith("Maybe")) && t.IsValueType).Select(t => t.Name).OrderBy(n => n).ToArray();
        Console.WriteLine(name + ": " + types.Length + " public types, " + methods + " public methods (" + statics + " static, of which " + extensions + " extension methods); result and optional structs: " + string.Join(", ", results));
    }
}
