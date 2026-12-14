using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers
{
    /// <summary>
    /// Finds, for a method of NOPE.Runtime, the overload of the same name that passes a state to its callbacks
    /// (NOPE004). That overload has one more type parameter, TState, and one more parameter of that type; each
    /// callback that gets the state has it as one more parameter, after its own:
    /// <c>Map(this Result&lt;T, E&gt;, Func&lt;T, TNew&gt;)</c> and
    /// <c>Map(this Result&lt;T, E&gt;, TState, Func&lt;T, TState, TNew&gt;)</c>. Everything else is the same, up
    /// to the names of the type parameters, which differ between overloads (<c>T</c> and <c>TOriginal</c>).
    /// The match is structural, so an overload added to NOPE later counts without a change here.
    /// </summary>
    internal sealed class StateOverloads
    {
        private static readonly Overload None = new Overload(new bool[0], -1);

        private readonly IAssemblySymbol _nope;
        private readonly ConcurrentDictionary<IMethodSymbol, Overload> _found = new ConcurrentDictionary<IMethodSymbol, Overload>(SymbolEqualityComparer.Default);

        public StateOverloads(IAssemblySymbol nope)
        {
            _nope = nope;
        }

        /// <summary>True for a method declared in NOPE.Runtime.</summary>
        public bool IsNope(IMethodSymbol method) => SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, _nope);

        /// <summary>
        /// For each parameter of <paramref name="definition"/> (a method's original definition, not reduced),
        /// whether the overload with a state passes the state to it; null when NOPE has no such overload.
        /// </summary>
        public bool[] Stated(IMethodSymbol definition)
        {
            var stated = _found.GetOrAdd(definition, Find).Stated;
            return stated.Length == 0 ? null : stated;
        }

        /// <summary>
        /// Where the overload with a state takes the state: the index among its parameters, the receiver of an
        /// extension method counted. -1 when <see cref="Stated"/> is null. The code fix (#305) writes the state there.
        /// </summary>
        public int StateIndex(IMethodSymbol definition) => _found.GetOrAdd(definition, Find).State;

        private static Overload Find(IMethodSymbol definition)
        {
            var first = definition.IsExtensionMethod ? 1 : 0;
            foreach (var candidate in definition.ContainingType.GetMembers(definition.Name).OfType<IMethodSymbol>())
            {
                if (candidate.DeclaredAccessibility != Accessibility.Public || IsObsoleteError(candidate)) continue;
                if (candidate.Parameters.Length != definition.Parameters.Length + 1 || candidate.TypeParameters.Length != definition.TypeParameters.Length + 1) continue;
                if (candidate.IsStatic != definition.IsStatic || candidate.IsExtensionMethod != definition.IsExtensionMethod) continue;
                for (var index = first; index < candidate.Parameters.Length; index++)
                {
                    var stated = new Match(definition, candidate, index).Stated();
                    if (stated != null) return new Overload(stated, index);
                }
            }

            return None;
        }

        /// <summary>True when <paramref name="method"/> carries <c>[Obsolete(..., true)]</c>, so a call to it would not compile (CS0619).</summary>
        private static bool IsObsoleteError(IMethodSymbol method)
        {
            foreach (var attribute in method.GetAttributes())
            {
                if (!NopeRuntime.IsInNamespace(attribute.AttributeClass, "System") || attribute.AttributeClass.Name != "ObsoleteAttribute") continue;
                if (attribute.ConstructorArguments.Length == 2 && true.Equals(attribute.ConstructorArguments[1].Value)) return true;
            }

            return false;
        }

        /// <summary>What <see cref="Find"/> found for one method: the parameters that get the state, and where the overload takes it.</summary>
        private sealed class Overload
        {
            public readonly bool[] Stated;
            public readonly int State;

            public Overload(bool[] stated, int state)
            {
                Stated = stated;
                State = state;
            }
        }

        /// <summary>One way to read <c>candidate</c> as <c>definition</c> with a state: the state is its parameter at one index.</summary>
        private sealed class Match
        {
            private readonly IMethodSymbol _definition;
            private readonly IMethodSymbol _candidate;
            private readonly int _index;
            private readonly ITypeParameterSymbol _state;
            private readonly Dictionary<ITypeParameterSymbol, ITypeSymbol> _types = new Dictionary<ITypeParameterSymbol, ITypeSymbol>(SymbolEqualityComparer.Default);

            public Match(IMethodSymbol definition, IMethodSymbol candidate, int index)
            {
                _definition = definition;
                _candidate = candidate;
                _index = index;
                var parameter = candidate.Parameters[index];
                if (parameter.RefKind == RefKind.None && parameter.Type is ITypeParameterSymbol state && state.TypeParameterKind == TypeParameterKind.Method) _state = state;
            }

            /// <summary>Which parameters of the definition get the state, or null when this is not the overload with a state.</summary>
            public bool[] Stated()
            {
                if (_state == null) return null;
                var stated = new bool[_definition.Parameters.Length];
                var any = false;
                for (int i = 0, j = 0; j < _candidate.Parameters.Length; j++)
                {
                    if (j == _index) continue;
                    var parameter = _definition.Parameters[i];
                    var other = _candidate.Parameters[j];
                    if (parameter.RefKind != other.RefKind) return null;
                    if (WithState(parameter.Type, other.Type))
                    {
                        stated[i] = true;
                        any = true;
                    }
                    else if (!Same(parameter.Type, other.Type))
                    {
                        return null;
                    }

                    i++;
                }

                return any && Same(_definition.ReturnType, _candidate.ReturnType) ? stated : null;
            }

            /// <summary>
            /// True when <paramref name="other"/> is the delegate <paramref name="type"/> with the state as its last
            /// parameter: <c>Func&lt;A, R&gt;</c> and <c>Func&lt;A, TState, R&gt;</c>, <c>Action&lt;A&gt;</c> and
            /// <c>Action&lt;A, TState&gt;</c>, <c>Action</c> and <c>Action&lt;TState&gt;</c>.
            /// </summary>
            private bool WithState(ITypeSymbol type, ITypeSymbol other)
            {
                var callback = type as INamedTypeSymbol;
                var stated = other as INamedTypeSymbol;
                if (callback == null || stated == null || !IsSystemDelegate(callback) || !IsSystemDelegate(stated) || callback.Name != stated.Name || stated.Arity != callback.Arity + 1) return false;
                var inputs = callback.Name == "Func" ? callback.Arity - 1 : callback.Arity;
                for (int i = 0, j = 0; j < stated.Arity; j++)
                {
                    if (j == inputs)
                    {
                        if (!SymbolEqualityComparer.Default.Equals(stated.TypeArguments[j], _state)) return false;
                        continue;
                    }

                    if (!Same(callback.TypeArguments[i], stated.TypeArguments[j])) return false;
                    i++;
                }

                return true;
            }

            private static bool IsSystemDelegate(INamedTypeSymbol type) => (type.Name == "Func" || type.Name == "Action") && NopeRuntime.IsInNamespace(type, "System");

            /// <summary>True when the two types are the same, reading each type parameter of the definition as the one of the candidate it first met.</summary>
            private bool Same(ITypeSymbol type, ITypeSymbol other)
            {
                if (type is ITypeParameterSymbol parameter && parameter.TypeParameterKind == TypeParameterKind.Method)
                {
                    if (_types.TryGetValue(parameter, out var known)) return SymbolEqualityComparer.Default.Equals(known, other);
                    var counterpart = other as ITypeParameterSymbol;
                    if (counterpart == null || counterpart.TypeParameterKind != TypeParameterKind.Method) return false;
                    if (SymbolEqualityComparer.Default.Equals(counterpart, _state) || _types.ContainsValue(counterpart)) return false;
                    _types.Add(parameter, counterpart);
                    return true;
                }

                if (type is INamedTypeSymbol named && other is INamedTypeSymbol otherNamed)
                {
                    if (!SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, otherNamed.OriginalDefinition)) return false;
                    for (var i = 0; i < named.TypeArguments.Length; i++)
                    {
                        if (!Same(named.TypeArguments[i], otherNamed.TypeArguments[i])) return false;
                    }

                    return true;
                }

                if (type is IArrayTypeSymbol array && other is IArrayTypeSymbol otherArray) return array.Rank == otherArray.Rank && Same(array.ElementType, otherArray.ElementType);
                return SymbolEqualityComparer.Default.Equals(type, other);
            }
        }
    }
}
