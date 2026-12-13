using System;
using System.Collections.Generic;
using System.Linq;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// One build setup of a project that ignores a result, and what a compiler makes of NOPE001 under it.
    /// The rows are checked twice: in the kit, on the compiler library of the test project
    /// (SeverityTableTests), and by starting command-line compilers (RealCompilerTests). Both read the
    /// expectation from here, so the kit cannot say something the compiler does not do.
    /// </summary>
    internal sealed class SeverityRow
    {
        /// <summary>Stands for the path of the ruleset that holds <c>&lt;Rule Id="NOPE001" Action="Info" /&gt;</c>.</summary>
        public const string LoweringRuleset = "{ruleset}";

        public const string Source = @"
    async Task M(int bonus)
    {
        Save(); // expect NOPE001
        try { await WorkTask(); }
        catch (Exception) { } // expect NOPE002
        Log(Save().Value); // expect NOPE003
        Use(Save().Map(x => x + bonus)); // expect NOPE004
        _ = Save().Tap(new Action<int>(async x => await WorkTask())); // expect NOPE006
        Use(default(Result<int, string>)); // expect NOPE007
        Use(Result<int, string>.Failure(null)); // expect NOPE008
    }";

        private const string EveryAnalyzerAnError = "dotnet_analyzer_diagnostic.severity = error";
        private const string CategoryAnError = "dotnet_analyzer_diagnostic.category-NOPE.severity = error";
        private const string Suggestion = "dotnet_diagnostic.NOPE001.severity = suggestion";
        private const string GlobalConfig = "Assets/Default.globalconfig";

        /// <summary>From this compiler on, a .globalconfig line that names a rule wins over a line for many rules.</summary>
        private static readonly Version NamedLineWinsFrom = new Version(3, 11);

        public static readonly IReadOnlyList<SeverityRow> All = new[]
        {
            Row("no severity option", "Warning"),
            Row("-warnaserror+", "Error").With("/warnaserror+"),
            Row("-warnaserror+, ruleset line", "Info").With("/warnaserror+", "/ruleset:" + LoweringRuleset),
            Row("-warnaserror+, .globalconfig line", "Info").With("/warnaserror+").Global(Suggestion),
            Row("-warnaserror+, -warnaserror-:NOPE001", "Warning").With("/warnaserror+", "/warnaserror-:NOPE001"),
            Row("-warnaserror+, -nowarn:NOPE001", "").With("/warnaserror+", "/nowarn:NOPE001"),
            Row("every analyzer = error", "Error").Global(EveryAnalyzerAnError).AroundTheChange(),
            Row("every analyzer = error, .globalconfig line", "Error", "Info").Global(EveryAnalyzerAnError, Suggestion).AroundTheChange(),
            Row("every analyzer = error, .globalconfig line in a second file", "Error", "Info")
                .Global(EveryAnalyzerAnError)
                .File("Assets/Game/Game.globalconfig", "is_global = true", Suggestion)
                .AroundTheChange(),
            Row("category-NOPE = error, .globalconfig line", "Error", "Info").Global(CategoryAnError, Suggestion).AroundTheChange(),
            Row("every analyzer = error, ruleset line", "Info").Global(EveryAnalyzerAnError).With("/ruleset:" + LoweringRuleset).AroundTheChange(),
            Row("every analyzer = error, category-NOPE = suggestion", "Info")
                .Global(EveryAnalyzerAnError, "dotnet_analyzer_diagnostic.category-NOPE.severity = suggestion")
                .AroundTheChange(),
            Row("every analyzer = error, -nowarn:NOPE001", "").Global(EveryAnalyzerAnError).With("/nowarn:NOPE001"),
            Row("every analyzer = error, -warnaserror-:NOPE001", "Warning").Global(EveryAnalyzerAnError).With("/warnaserror-:NOPE001"),
            Row("every analyzer = error, NOPE001 = none", "").Global(EveryAnalyzerAnError, "dotnet_diagnostic.NOPE001.severity = none"),
            Row("every analyzer = error, .editorconfig section", "Info")
                .Global(EveryAnalyzerAnError)
                .File(".editorconfig", "root = true", "[*.cs]", Suggestion),
            Row("category-Reliability = error", "Warning").Global("dotnet_analyzer_diagnostic.category-Reliability.severity = error"),
        };

        private readonly string _before;
        private readonly string _from;
        private readonly List<string> _arguments = new List<string>();
        private readonly List<KeyValuePair<string, string>> _files = new List<KeyValuePair<string, string>>();

        private SeverityRow(string name, string before, string from)
        {
            Name = name;
            _before = before;
            _from = from;
        }

        public string Name { get; }

        /// <summary>The command line; <see cref="LoweringRuleset"/> stands for a path.</summary>
        public IReadOnlyList<string> Arguments => _arguments;

        /// <summary>The analyzer config files, as path (relative to the project) and text.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> Files => _files;

        /// <summary>True for the rows that are also run on the compilers on both sides of Roslyn 3.11.</summary>
        public bool IsAroundTheChange { get; private set; }

        public static IEnumerable<string> Names => All.Select(row => row.Name);

        public static SeverityRow Named(string name)
        {
            return All.Single(row => row.Name == name);
        }

        /// <summary>
        /// What the compiler of that version reports for the ignored result: "NOPE001 Error", "NOPE001
        /// Warning", "NOPE001 Info", or "" for nothing. NOPE002 to NOPE008 are off in every row.
        /// </summary>
        public string Expected(Version compiler)
        {
            var severity = compiler >= NamedLineWinsFrom ? _from : _before;
            return severity.Length == 0 ? "" : "NOPE001 " + severity;
        }

        private static SeverityRow Row(string name, string everywhere)
        {
            return new SeverityRow(name, everywhere, everywhere);
        }

        private static SeverityRow Row(string name, string beforeRoslyn311, string fromRoslyn311)
        {
            return new SeverityRow(name, beforeRoslyn311, fromRoslyn311);
        }

        private SeverityRow With(params string[] arguments)
        {
            _arguments.AddRange(arguments);
            return this;
        }

        private SeverityRow Global(params string[] lines)
        {
            return File(GlobalConfig, new[] { "is_global = true" }.Concat(lines).ToArray());
        }

        private SeverityRow File(string path, params string[] lines)
        {
            _files.Add(new KeyValuePair<string, string>(path, string.Join("\n", lines) + "\n"));
            return this;
        }

        private SeverityRow AroundTheChange()
        {
            IsAroundTheChange = true;
            return this;
        }
    }
}
