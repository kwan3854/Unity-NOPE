// Probe B2 (C# 14 / Unity 7): Extended property patterns (C# 10) and list patterns (C# 11)
// for error lists / validation results.
#nullable enable
using System;
using System.Collections.Generic;

namespace Probes
{
    public sealed class ValidationError
    {
        public string Field { get; }
        public string Message { get; }
        public ValidationError(string field, string message) { Field = field; Message = message; }
        public override string ToString() => $"{Field}:{Message}";
    }

    public readonly struct ProfileBox
    {
        public string Name { get; }
        public int Level { get; }
        public ProfileBox(string name, int level) { Name = name; Level = level; }
    }

    public static class P_B2_PatternsC14
    {
        // C# 10 extended property pattern: `{ IsSuccess: true, Value.Level: >= 10 }`
        static string CheckHighLevel(Result<ProfileBox, ValidationError[]> r) => r switch
        {
            { IsSuccess: true, Value.Level: >= 10, Value.Name: var n } => $"vet:{n}",
            { IsSuccess: true, Value.Name: var n } => $"rookie:{n}",
            // C# 11 list patterns on error array/list!
            { IsSuccess: false, Error: [] } => "err:empty",
            { IsSuccess: false, Error: [var only] } => $"err:single({only})",
            { IsSuccess: false, Error: [var first, .. var rest] } => $"err:first({first})+{rest.Length}more",
            _ => "unreachable"
        };

        public static string Run()
        {
            Result<ProfileBox, ValidationError[]> vet = new ProfileBox("Ann", 42);
            Result<ProfileBox, ValidationError[]> rookie = new ProfileBox("Bob", 3);
            Result<ProfileBox, ValidationError[]> e1 = new[] { new ValidationError("name", "empty") };
            Result<ProfileBox, ValidationError[]> e2 = new[]
            {
                new ValidationError("name", "empty"),
                new ValidationError("level", "0"),
                new ValidationError("region", "bad")
            };
            return $"vet={CheckHighLevel(vet)}; rookie={CheckHighLevel(rookie)}; "
                 + $"e1={CheckHighLevel(e1)}; e2={CheckHighLevel(e2)}";
        }
    }
}
