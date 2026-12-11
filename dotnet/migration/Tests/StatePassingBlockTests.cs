using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// The guide's block "Passing state without a closure" (between the state-overloads markers) follows NOPE: its rows
    /// say "not yet (#81)" while NOPE has no state-passing overload for them, and must change when NOPE gets one
    /// (#81, PR #211). Whichever of #87 and #211 merges second fills the block.
    /// </summary>
    public class StatePassingBlockTests
    {
        // Row id -> where NOPE's state-passing overload would be, and its name.
        private static readonly Dictionary<string, (string Kind, string Name)> Rows = new Dictionary<string, (string, string)>
        {
            ["s-result-map"] = (Surface.Result, "Map"),
            ["s-result-maperror"] = (Surface.Result, "MapError"),
            ["s-maybe-bind"] = (Surface.Maybe, "Bind"),
            ["s-maybe-map"] = (Surface.Maybe, "Map"),
            ["s-maybe-match"] = (Surface.Maybe, "Match"),
            ["s-maybe-toresult-factory"] = (Surface.Maybe, "ToResultWith"),
        };

        private const string SkippedRow = "s-result-mapif";

        [Test]
        public void TheBlock_HasItsSevenRows()
        {
            var ids = Guide.Rows(Guide.Section("state-overloads")).Select(r => r.Id);
            Assert.That(ids, Is.EquivalentTo(Rows.Keys.Append(SkippedRow)));
        }

        [Test]
        public void EachRow_SaysNotYet_ExactlyWhileNopeHasNoStateOverloadForIt()
        {
            var nope = NopeStateOverloads();
            foreach (var row in Guide.Rows(Guide.Section("state-overloads")))
            {
                if (row.Id == SkippedRow)
                {
                    StringAssert.StartsWith("skipped", row.Cell(1), row.Id);
                    continue;
                }

                var target = Rows[row.Id];
                bool has = nope.Contains(target);
                if (has)
                {
                    Assert.That(row.Cell(1), Is.EqualTo("same name").Or.EqualTo("renamed to"),
                        row.Id + ": NOPE now has a state-passing " + target.Name + " (#81): fill this row of the guide");
                    Assert.That(Guide.MethodName(row.Cell(2)), Is.EqualTo(target.Name), row.Id);
                    var cfeName = Regex.Match(row.Name, @"^(?:result|maybe)\.([A-Za-z]+)\(").Groups[1].Value;
                    if (row.Cell(1) == "same name")
                        Assert.That(target.Name, Is.EqualTo(cfeName), row.Id + ": 'same name', but NOPE's is " + target.Name);
                    else
                        Assert.That(target.Name, Is.Not.EqualTo(cfeName), row.Id + ": 'renamed to' the same name");
                }
                else
                {
                    Assert.That(row.Cell(1), Is.EqualTo("not yet (#81)"),
                        row.Id + ": NOPE has no state-passing " + target.Name + ", the row cannot say '" + row.Cell(1) + "'");
                }
            }
        }

        [Test]
        public void TheBlock_CoversEveryContextOverloadOfCfe()
        {
            var listed = Guide.Rows(Guide.Section("state-overloads"))
                .Select(r => Regex.Match(r.Name, @"^(result|maybe)\.([A-Za-z]+)\("))
                .Where(m => m.Success)
                .Select(m => (m.Groups[1].Value, m.Groups[2].Value))
                .ToList();

            var cfe = Surface.CfeNetStandard.GetExportedTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(m => m.IsDefined(typeof(ExtensionAttribute), false) && m.IsGenericMethodDefinition)
                .Where(m => m.GetGenericArguments().Any(a => a.Name == "TContext"))
                .Select(m => (Kind(m.GetParameters()[0].ParameterType), m.Name))
                .Distinct()
                .ToList();

            Assert.That(cfe, Is.Not.Empty, "CFE has no TContext overloads any more: rewrite the block");
            Assert.That(cfe.Except(listed), Is.Empty, "TContext overloads of CFE that the block does not list");
        }

        private static string Kind(Type type)
        {
            while (type.IsGenericType && type.GetGenericTypeDefinition().Name == "Task`1")
                type = type.GetGenericArguments()[0];
            return type.Name.StartsWith("Maybe", StringComparison.Ordinal) ? Surface.Maybe : Surface.Result;
        }

        // NOPE's synchronous extension methods with a generic parameter TState, by the type they extend.
        private static HashSet<(string Kind, string Name)> NopeStateOverloads()
        {
            var found = new HashSet<(string, string)>();
            foreach (var method in Surface.Nope.GetExportedTypes()
                         .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                         .Where(m => m.IsDefined(typeof(ExtensionAttribute), false) && m.IsGenericMethodDefinition)
                         .Where(m => m.GetGenericArguments().Any(a => a.Name == "TState")))
            {
                var receiver = method.GetParameters()[0].ParameterType;
                if (!receiver.IsGenericType) continue;
                var name = receiver.GetGenericTypeDefinition().Name;
                if (name == "Result`2") found.Add((Surface.Result, method.Name));
                if (name == "Maybe`1") found.Add((Surface.Maybe, method.Name));
            }

            return found;
        }
    }
}
