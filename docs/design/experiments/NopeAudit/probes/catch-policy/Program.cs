// The compile-and-run probe of the overloads with a CatchPolicy (#106; README.md). The compiler and runner of
// ../async-state/Program.cs, with the sites in a namespace, and the two documented outcomes of a user's own
// three-argument extension (D1: it rebinds; D2: CS0121) instead of B3.
//
// Usage: dotnet run -c Release -- <release> <release Runtime dir> <branch Runtime dir> <Sites dir> <report.md> <details.txt>
// <release> names the copy of the package sources that the working tree is compared with, v1.8.0 for example.
//
// For each define set (NOPE_UNITASK, NOPE_AWAITABLE, both) and each copy of the package sources, it compiles
// Sites/CallSites.cs once per backend with Roslyn at C# 9, the language version of Unity, and records for each call
// site the errors it gets or the overload it binds. Then it compiles the sites that have no error again, runs each
// one, and records what it returns (a task is awaited) and which callbacks ran. A site that compiles against both
// copies must bind the same overload and run the same way; the report lists every other outcome. Exit 1 when a
// site changes its binding or its run without being marked D1, or stops compiling without being marked D2.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static class Program
{
    private sealed record Config(string Name, string[] Defines, string[] Backends);

    private sealed record Site(string Backend, string Id, string Text, bool D1, bool D2);

    private sealed class Outcome
    {
        public string Errors = "";
        public string Binding = "";
        public string Returns = "";
        public string Run = "";
    }

    private static readonly Config[] Configs =
    {
        new Config("UniTask", new[] { "NOPE_UNITASK", "NOPE_SYNC_FAST_PATH" }, new[] { "UniTask" }),
        new Config("Awaitable", new[] { "NOPE_AWAITABLE" }, new[] { "Awaitable" }),
        new Config("both", new[] { "NOPE_UNITASK", "NOPE_AWAITABLE", "NOPE_SYNC_FAST_PATH" }, new[] { "UniTask", "Awaitable" }),
    };

    private const string Branch = "branch";

    /// <summary>The name of the released copy, from the command line.</summary>
    private static string s_release = "";

    private static readonly Regex SiteName = new Regex("^[A-Z][0-9]{2}$");

    private static int Main(string[] args)
    {
        if (args.Length != 6)
        {
            Console.Error.WriteLine("usage: Probe <release> <release Runtime dir> <branch Runtime dir> <Sites dir> <report.md> <details.txt>");
            return 2;
        }

        s_release = args[0];
        var runtimes = new Dictionary<string, string> { [s_release] = args[1], [Branch] = args[2] };
        var sitesDir = args[3];
        // Load both libraries in the default context, where the compiled probes find them.
        _ = typeof(UniTask).Assembly;
        _ = typeof(UnityEngine.Awaitable).Assembly;

        var outcomes = new Dictionary<(string Config, string Version, string Backend, string Id), Outcome>();
        var sites = new List<Site>();
        foreach (var config in Configs)
        {
            foreach (var version in new[] { s_release, Branch })
            {
                var label = config.Name + " " + version;
                var (compilation, siteTrees) = Compile(runtimes[version], sitesDir, config, new HashSet<(string, string)>());
                var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
                var packageErrors = errors.Where(d => d.Location.SourceTree == null || !siteTrees.ContainsKey(d.Location.SourceTree)).ToList();
                if (packageErrors.Count > 0)
                {
                    Console.Error.WriteLine(label + ": the package or the helpers do not compile:");
                    foreach (var d in packageErrors.Take(10)) Console.Error.WriteLine("  " + d);
                    return 2;
                }

                var failing = new HashSet<(string, string)>();
                foreach (var (tree, backend) in siteTrees)
                {
                    var model = compilation.GetSemanticModel(tree);
                    var diagnostics = errors.Where(d => d.Location.SourceTree == tree).ToList();
                    foreach (var method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Where(m => SiteName.IsMatch(m.Identifier.Text)))
                    {
                        var id = method.Identifier.Text;
                        var call = ProbedCall(method);
                        if (config.Name != "both" && version == s_release)
                        {
                            sites.Add(new Site(backend, id, Normalize(call.ToString()), method.ToFullString().Contains("// D1"), method.ToFullString().Contains("// D2")));
                        }

                        var outcome = new Outcome();
                        outcome.Errors = string.Join(" ", diagnostics.Where(d => method.Span.Contains(d.Location.SourceSpan)).Select(d => d.Id).Distinct().OrderBy(x => x));
                        var info = model.GetSymbolInfo(call);
                        if (info.Symbol is IMethodSymbol bound)
                        {
                            outcome.Binding = Describe(bound);
                            outcome.Returns = bound.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
                        }
                        else if (info.CandidateSymbols.Length > 0)
                        {
                            outcome.Binding = info.CandidateReason + ": " + string.Join(" | ", info.CandidateSymbols.OfType<IMethodSymbol>().Select(Describe).Distinct());
                        }

                        if (outcome.Errors.Length > 0) failing.Add((backend, id));
                        outcomes[(config.Name, version, backend, id)] = outcome;
                    }
                }

                Run(runtimes[version], sitesDir, config, version, failing, outcomes);
            }
        }

        return Report(sites, outcomes, args[4], args[5]);
    }

    /// <summary>The outermost call of a site's body: its expression, its last statement's, or the right of `_ =`.</summary>
    private static InvocationExpressionSyntax ProbedCall(MethodDeclarationSyntax method)
    {
        ExpressionSyntax expression = method.ExpressionBody?.Expression;
        if (expression == null)
        {
            var last = method.Body.Statements.Last();
            expression = last is ReturnStatementSyntax r ? r.Expression : ((ExpressionStatementSyntax)last).Expression;
        }

        if (expression is AssignmentExpressionSyntax assignment) expression = assignment.Right;
        return (InvocationExpressionSyntax)expression;
    }

    private static (CSharpCompilation, Dictionary<SyntaxTree, string>) Compile(string runtimeDir, string sitesDir, Config config, HashSet<(string Backend, string Id)> exclude)
    {
        var parse = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: config.Defines);
        var trees = Directory.EnumerateFiles(runtimeDir, "*.cs", SearchOption.AllDirectories)
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), parse, f))
            .ToList();
        trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(sitesDir, "Shared.cs")), parse, "Shared.cs"));
        var siteTrees = new Dictionary<SyntaxTree, string>();
        var template = File.ReadAllText(Path.Combine(sitesDir, "CallSites.cs"));
        foreach (var backend in config.Backends)
        {
            trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(sitesDir, backend + "Helpers.cs")), parse, backend + "Helpers.cs"));
            var text = template.Replace("$Using", backend == "UniTask" ? "using Cysharp.Threading.Tasks;" : "using UnityEngine;").Replace("$Sites", backend + "Sites").Replace("$Func", backend == "UniTask" ? "asyncFunc" : "awaitedFunc").Replace("$T", backend).Replace("$Async", backend == "UniTask" ? "Async" : "Awaitable");
            var tree = CSharpSyntaxTree.ParseText(text, parse, backend + "Sites.cs");
            var excluded = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().Where(m => exclude.Contains((backend, m.Identifier.Text))).ToList();
            if (excluded.Count > 0) tree = tree.WithRootAndOptions(tree.GetRoot().RemoveNodes(excluded, SyntaxRemoveOptions.KeepNoTrivia), parse);
            trees.Add(tree);
            siteTrees[tree] = backend;
        }

        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
            .Select(p => MetadataReference.CreateFromFile(p))
            .Append(MetadataReference.CreateFromFile(typeof(UniTask).Assembly.Location))
            .Append(MetadataReference.CreateFromFile(typeof(UnityEngine.Awaitable).Assembly.Location))
            .ToList();
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Disable);
        return (CSharpCompilation.Create("Probe_" + config.Name + "_" + Guid.NewGuid().ToString("N"), trees, references, options), siteTrees);
    }

    private static void Run(string runtimeDir, string sitesDir, Config config, string version, HashSet<(string, string)> failing, Dictionary<(string, string, string, string), Outcome> outcomes)
    {
        var (compilation, _) = Compile(runtimeDir, sitesDir, config, failing);
        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream);
        if (!emit.Success)
        {
            throw new InvalidOperationException(config.Name + " " + version + ": the sites without errors do not emit: " + string.Join("; ", emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Take(5)));
        }

        stream.Position = 0;
        var context = new AssemblyLoadContext(config.Name + version, isCollectible: true);
        var assembly = context.LoadFromStream(stream);
        var calls = (List<string>)assembly.GetType("P").GetField("Calls").GetValue(null);
        foreach (var backend in config.Backends)
        {
            var type = assembly.GetType("Game." + backend + "Sites");
            foreach (var method in type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Where(m => SiteName.IsMatch(m.Name)).OrderBy(m => m.Name, StringComparer.Ordinal))
            {
                calls.Clear();
                string run;
                try
                {
                    var value = method.Invoke(null, null);
                    run = method.ReturnType == typeof(void) ? "returns (statement)" : "returns " + Show(value);
                }
                catch (TargetInvocationException e)
                {
                    run = "throws " + e.InnerException.GetType().Name + " at the call";
                }

                outcomes[(config.Name, version, backend, method.Name)].Run = run + "; calls: " + (calls.Count == 0 ? "none" : string.Join(", ", calls));
            }
        }

        context.Unload();
    }

    /// <summary>A value as the run shows it: a task awaited, Result and Maybe by their state.</summary>
    private static string Show(object value)
    {
        if (value == null) return "null";
        var type = value.GetType();
        if (type.Name.StartsWith("Result`", StringComparison.Ordinal))
        {
            return (bool)type.GetProperty("IsSuccess").GetValue(value)
                ? "Success(" + Show(type.GetProperty("Value").GetValue(value)) + ")"
                : "Failure(" + Show(type.GetProperty("Error").GetValue(value)) + ")";
        }

        if (type.Name.StartsWith("Maybe`", StringComparison.Ordinal))
        {
            return (bool)type.GetProperty("HasValue").GetValue(value) ? "Some(" + Show(type.GetProperty("Value").GetValue(value)) + ")" : "None";
        }

        if (type.Name.StartsWith("UniTask", StringComparison.Ordinal) || type.Name.StartsWith("Awaitable", StringComparison.Ordinal))
        {
            var awaiter = type.GetMethod("GetAwaiter", Type.EmptyTypes).Invoke(value, null);
            var completed = (bool)awaiter.GetType().GetProperty("IsCompleted").GetValue(awaiter);
            var getResult = awaiter.GetType().GetMethod("GetResult", Type.EmptyTypes);
            string awaited;
            try
            {
                var result = getResult.Invoke(awaiter, null);
                awaited = getResult.ReturnType == typeof(void) ? "completes" : "= " + Show(result);
            }
            catch (TargetInvocationException e)
            {
                awaited = "faults with " + e.InnerException.GetType().Name;
            }

            return TypeName(type) + (completed ? "" : " (pending at return)") + ", awaited " + awaited;
        }

        return value.ToString();
    }

    private static string TypeName(Type type)
    {
        if (!type.IsGenericType) return type.Name;
        return type.Name.Substring(0, type.Name.IndexOf('`')) + "<" + string.Join(", ", type.GetGenericArguments().Select(TypeName)) + ">";
    }

    /// <summary>An overload by its declaration: name, parameter types and names; marked when it is obsolete.</summary>
    private static string Describe(IMethodSymbol method)
    {
        var definition = (method.ReducedFrom ?? method).OriginalDefinition;
        var parameters = definition.Parameters.Select((p, i) => (i == 0 && definition.IsExtensionMethod ? "this " : "") + p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + " " + p.Name);
        var obsolete = definition.GetAttributes().Any(a => a.AttributeClass?.Name == "ObsoleteAttribute") ? "[Obsolete] " : "";
        return obsolete + definition.ContainingType.Name + "." + definition.Name + "(" + string.Join(", ", parameters) + ")";
    }

    private static string Normalize(string text) => Regex.Replace(text, @"\s+", " ");

    private static string Short(string errors) => errors.Length == 0 ? "compiles" : errors;

    /// <summary>The verdict of one site in one define set, and whether it is a problem.</summary>
    private static (string Verdict, bool Problem) Judge(Site site, Outcome before, Outcome after)
    {
        var compiledBefore = before.Errors.Length == 0;
        var compiledAfter = after.Errors.Length == 0;
        if (compiledBefore && compiledAfter)
        {
            if (before.Binding == after.Binding && before.Run == after.Run) return ("same", false);
            return site.D1 ? ("rebinds (D1)", false) : ("CHANGED", true);
        }

        if (!compiledBefore && compiledAfter) return (before.Errors + " → compiles (new API)", false);
        if (compiledBefore) return ("compiles → " + after.Errors + (site.D2 && after.Errors == "CS0121" ? " (D2)" : " (NOT ALLOWED)"), !(site.D2 && after.Errors == "CS0121"));
        if (before.Errors == after.Errors && before.Binding == after.Binding) return ("same error " + before.Errors, false);
        if (before.Errors == after.Errors) return ("same error " + before.Errors + ", other candidates", false);
        return (before.Errors + " → " + after.Errors, false);
    }

    private static int Report(List<Site> sites, Dictionary<(string, string, string, string), Outcome> outcomes, string reportPath, string detailsPath)
    {
        var problems = 0;
        var report = new StringBuilder();
        var details = new StringBuilder();
        report.AppendLine("| Site | Call (`$T`: UniTask or Awaitable) | UniTask | Awaitable | Both defines, UniTask site | Both defines, Awaitable site |");
        report.AppendLine("|---|---|---|---|---|---|");
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var template = sites.Where(s => s.Backend == "UniTask").ToList();
        foreach (var site in template)
        {
            var awaitableSite = sites.Single(s => s.Backend == "Awaitable" && s.Id == site.Id);
            var cells = new List<string>();
            foreach (var (config, s) in new[] { ("UniTask", site), ("Awaitable", awaitableSite), ("both", site), ("both", awaitableSite) })
            {
                var before = outcomes[(config, s_release, s.Backend, s.Id)];
                var after = outcomes[(config, Branch, s.Backend, s.Id)];
                var (verdict, problem) = Judge(s, before, after);
                if (problem) problems++;
                counts[verdict] = counts.TryGetValue(verdict, out var n) ? n + 1 : 1;
                cells.Add(verdict);
                details.AppendLine(s.Backend + " " + s.Id + " [" + config + "] " + s.Text);
                foreach (var (version, o) in new[] { (s_release, before), (Branch, after) })
                {
                    details.AppendLine("  " + version + ": " + Short(o.Errors) + (o.Binding.Length > 0 ? "; binds " + o.Binding : "") + (o.Returns.Length > 0 && o.Errors.Length == 0 ? " → " + o.Returns : ""));
                    if (o.Run.Length > 0) details.AppendLine("           run: " + o.Run);
                }

                details.AppendLine("  verdict: " + verdict);
            }

            var text = site.Text.Replace("UniTask", "$T").Replace("asyncFunc", "$Func");
            report.AppendLine("| " + site.Id + " | `" + text.Replace("|", "\\|") + "` | " + string.Join(" | ", cells) + " |");
        }

        report.AppendLine();
        report.AppendLine("| Verdict | Cells |");
        report.AppendLine("|---|---:|");
        foreach (var (verdict, n) in counts) report.AppendLine("| " + verdict + " | " + n + " |");
        File.WriteAllText(reportPath, report.ToString());
        File.WriteAllText(detailsPath, details.ToString());
        Console.WriteLine(report.ToString());
        Console.WriteLine(problems == 0 ? "no site changed its binding or its run outside D1, and none stopped compiling outside D2" : problems + " problem(s): see " + detailsPath);
        return problems == 0 ? 0 : 1;
    }
}
