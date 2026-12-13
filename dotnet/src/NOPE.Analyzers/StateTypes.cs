using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers
{
    /// <summary>The members of Result&lt;T, E&gt; and Maybe&lt;T&gt; that NOPE003 knows, by definition and name.</summary>
    internal sealed class StateTypes
    {
        private readonly INamedTypeSymbol _result;
        private readonly INamedTypeSymbol _maybe;

        public StateTypes(INamedTypeSymbol result, INamedTypeSymbol maybe)
        {
            _result = result;
            _maybe = maybe;
        }

        /// <summary>True for a constructed Result or Maybe.</summary>
        public bool IsState(ITypeSymbol type) => IsResult(type) || IsMaybe(type);

        private bool IsResult(ITypeSymbol type) => type is INamedTypeSymbol named && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, _result);

        private bool IsMaybe(ITypeSymbol type) => _maybe != null && type is INamedTypeSymbol named && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, _maybe);

        /// <summary>Which read of a value that throws in the wrong state <paramref name="property"/> is, if any.</summary>
        public StateAccess Access(IPropertySymbol property)
        {
            if (property.IsStatic) return StateAccess.None;
            switch (property.Name)
            {
                case "Value" when IsResult(property.ContainingType):
                    return StateAccess.ResultValue;
                case "Error" when IsResult(property.ContainingType):
                    return StateAccess.ResultError;
                case "Value" when IsMaybe(property.ContainingType):
                    return StateAccess.MaybeValue;
                default:
                    return StateAccess.None;
            }
        }

        /// <summary>What IsSuccess, IsFailure, HasValue or HasNoValue says when it is true and when it is false; (0, 0) for another property.</summary>
        public (byte WhenTrue, byte WhenFalse) Told(IPropertySymbol property)
        {
            switch (property.Name)
            {
                case "IsSuccess" when IsResult(property.ContainingType):
                case "HasValue" when IsMaybe(property.ContainingType):
                    return (StateFlow.Success, StateFlow.Failure);
                case "IsFailure" when IsResult(property.ContainingType):
                case "HasNoValue" when IsMaybe(property.ContainingType):
                    return (StateFlow.Failure, StateFlow.Success);
                default:
                    return (0, 0);
            }
        }

        /// <summary>True for Maybe&lt;T&gt;.None.</summary>
        public bool IsNone(IPropertySymbol property) => property.Name == "None" && IsMaybe(property.ContainingType);

        /// <summary>
        /// The facts about the value a call returns, the call returning a Result or a Maybe: Success and
        /// Failure make what they say, and every other call a fresh unchecked value. Maybe&lt;T&gt;.From is
        /// not followed: it makes an empty Maybe of null, and the caller may know that it has no null.
        /// </summary>
        public byte Made(IMethodSymbol method)
        {
            if (IsResult(method.ContainingType))
            {
                if (method.Name == "Success") return StateFlow.Success;
                if (method.Name == "Failure") return StateFlow.Failure;
            }
            else if (IsMaybe(method.ContainingType) && method.Name == "From")
            {
                return StateFlow.Unknown;
            }

            return StateFlow.Unchecked;
        }

        /// <summary>
        /// The facts about a user-defined conversion to a Result or a Maybe: Result's from T makes a success,
        /// from E a failure. Maybe's from T is From, which is not followed.
        /// </summary>
        public byte Converted(IMethodSymbol conversion)
        {
            var from = conversion.OriginalDefinition.Parameters[0].Type;
            if (SymbolEqualityComparer.Default.Equals(from, _result.TypeParameters[0])) return StateFlow.Success;
            if (SymbolEqualityComparer.Default.Equals(from, _result.TypeParameters[1])) return StateFlow.Failure;
            return StateFlow.Unknown;
        }

        /// <summary>
        /// What a <c>TryGet...</c> extension of NOPE says about its receiver when it returns true and when
        /// it returns false (0: nothing). TryGetAlive is not here: a Maybe with a value is never reported,
        /// and its false says nothing (the value may be a destroyed object).
        /// </summary>
        public (byte WhenTrue, byte WhenFalse) Tried(IMethodSymbol method)
        {
            // NOPE's TryGetValue and TryGetError are extensions of Result and Maybe (a test of this project
            // holds them to that): the caller gives the receiver.
            if (!SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, _result.ContainingAssembly)) return (0, 0);
            switch (method.Name)
            {
                case "TryGetValue":
                    return (StateFlow.Success, StateFlow.Failure);
                case "TryGetError":
                    return (StateFlow.Failure, StateFlow.Success);
                default:
                    return (0, 0);
            }
        }
    }
}
