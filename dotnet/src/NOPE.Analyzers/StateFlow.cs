using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace NOPE.Analyzers
{
    /// <summary>
    /// What one function (a method body, a lambda, a local function) knows about its Results and Maybes
    /// where it reads <c>Value</c> or <c>Error</c>: a forward flow over the function's control flow graph.
    ///
    /// The flow follows the locals it was given and the values the compiler keeps between the parts of
    /// one expression (flow captures). Each has a set of facts, joined where paths meet. A local starts as
    /// <see cref="Unknown"/>, and every value the flow cannot follow is Unknown too: a parameter, a field,
    /// a property, an <c>out</c> argument, a pattern variable. Only a call or an await makes a fresh
    /// <see cref="Unchecked"/> value, and any use of the local other than a read of Value or Error ends
    /// that (a call that takes it may have checked it). A branch on <c>IsSuccess</c>, <c>IsFailure</c>,
    /// <c>HasValue</c>, <c>HasNoValue</c> or a <c>TryGet...</c> call sets the state on each side.
    /// </summary>
    internal sealed class StateFlow
    {
        /// <summary>A fresh value from a call or an await that nothing on this path has checked.</summary>
        public const byte Unchecked = 1;

        /// <summary>A value the flow does not know, or one that the code has done something with.</summary>
        public const byte Unknown = 2;

        /// <summary>A success, or a Maybe with a value.</summary>
        public const byte Success = 4;

        /// <summary>A failure, or an empty Maybe.</summary>
        public const byte Failure = 8;

        private readonly ControlFlowGraph _graph;
        private readonly StateTypes _types;
        private readonly Dictionary<ILocalSymbol, int> _locals = new Dictionary<ILocalSymbol, int>(SymbolEqualityComparer.Default);
        private readonly Dictionary<CaptureId, int> _captures = new Dictionary<CaptureId, int>();
        private readonly HashSet<CaptureId> _aliases = new HashSet<CaptureId>();

        /// <summary>The value of each capture with one definition: a branch on the capture is a branch on it.</summary>
        private readonly Dictionary<CaptureId, IOperation> _conditions = new Dictionary<CaptureId, IOperation>();
        private int _slots;

        /// <summary>The reads of the pass that runs.</summary>
        private List<StateRead> _reads;

        /// <summary>Whether the pass that runs changed the entry of a block.</summary>
        private bool _changed;

        private StateFlow(ControlFlowGraph graph, StateTypes types)
        {
            _graph = graph;
            _types = types;
        }

        /// <summary>
        /// The reads of Value and Error in <paramref name="graph"/>'s reachable blocks, each with the facts
        /// about its receiver. <paramref name="locals"/> are the locals to follow: the function's own,
        /// of a Result or Maybe type, that no lambda or local function captures.
        /// </summary>
        public static List<StateRead> Run(ControlFlowGraph graph, StateTypes types, IEnumerable<ILocalSymbol> locals)
        {
            var flow = new StateFlow(graph, types);
            flow.Prepare(locals);
            return flow.Solve();
        }

        private void Prepare(IEnumerable<ILocalSymbol> locals)
        {
            foreach (var local in locals) _locals.Add(local, _slots++);

            // A capture of one of those locals is the local: the compiler keeps the variable, not a copy,
            // and reads it where the capture is used. A capture that holds a Result or a Maybe gets a slot.
            // A capture of a condition (a switch on IsSuccess) is kept to refine the branches on it.
            var definitions = new Dictionary<CaptureId, List<IFlowCaptureOperation>>();
            foreach (var block in _graph.Blocks)
            {
                foreach (var operation in Operations(block))
                {
                    foreach (var capture in operation.DescendantsAndSelf().OfType<IFlowCaptureOperation>())
                    {
                        if (!definitions.TryGetValue(capture.Id, out var list)) definitions.Add(capture.Id, list = new List<IFlowCaptureOperation>());
                        list.Add(capture);
                    }
                }
            }

            foreach (var entry in definitions)
            {
                var value = entry.Value[0].Value;
                if (entry.Value.Count == 1 && value is ILocalReferenceOperation reference && _locals.TryGetValue(reference.Local, out var slot))
                {
                    _captures.Add(entry.Key, slot);
                    _aliases.Add(entry.Key);
                }
                else if (entry.Value.TrueForAll(capture => _types.IsState(capture.Value.Type)))
                {
                    _captures.Add(entry.Key, _slots++);
                }
            }

            foreach (var entry in definitions)
            {
                if (entry.Value.Count == 1) _conditions.Add(entry.Key, entry.Value[0].Value);
            }
        }

        private List<StateRead> Solve()
        {
            var blocks = _graph.Blocks;
            var entries = new byte[blocks.Length][];

            // The entry block, and the first block of each catch, filter and finally: nothing jumps there in
            // the graph, an exception does. The flow knows nothing about the locals there.
            foreach (var block in blocks)
            {
                if (block.IsReachable && block.Predecessors.IsEmpty) entries[block.Ordinal] = Filled(Unknown);
            }

            // Passes over the blocks in the order of the graph until one changes nothing. A block runs after
            // the blocks before it unless a jump goes back, so most graphs take two. The reads of the last
            // pass have the facts of every path.
            do
            {
                _reads = new List<StateRead>();
                _changed = false;
                foreach (var block in blocks)
                {
                    var entry = entries[block.Ordinal];
                    if (entry == null) continue;
                    var state = (byte[])entry.Clone();
                    Transfer(block, state);

                    // A block that returns or throws has a value but no condition: nothing after it reads a local.
                    var condition = Condition(block.BranchValue);
                    var conditionalWhenTrue = block.ConditionKind == ControlFlowConditionKind.WhenTrue;
                    Flow(block.ConditionalSuccessor, Refined(state, condition, conditionalWhenTrue), entries);
                    Flow(block.FallThroughSuccessor, Refined(state, condition, !conditionalWhenTrue), entries);
                }
            }
            while (_changed);

            return _reads;
        }

        /// <summary>
        /// Joins <paramref name="state"/> into the entry of the branch's destination, and notes when that changed it.
        /// A block the graph marks unreachable (behind a condition that is the constant false) gets nothing: what it
        /// assigns does not reach the blocks after it.
        /// </summary>
        private void Flow(ControlFlowBranch branch, byte[] state, byte[][] entries)
        {
            var destination = branch?.Destination;
            if (destination == null || !destination.IsReachable) return;

            var entry = entries[destination.Ordinal];
            if (entry == null)
            {
                entries[destination.Ordinal] = (byte[])state.Clone();
                _changed = true;
                return;
            }

            for (var i = 0; i < state.Length; i++)
            {
                var joined = (byte)(entry[i] | state[i]);
                if (joined == entry[i]) continue;
                entry[i] = joined;
                _changed = true;
            }
        }

        private byte[] Filled(byte facts)
        {
            var state = new byte[_slots];
            for (var i = 0; i < state.Length; i++) state[i] = facts;
            return state;
        }

        private static byte[] Refined(byte[] state, Refinement condition, bool whenTrue)
        {
            var facts = whenTrue ? condition.WhenTrue : condition.WhenFalse;
            if (facts == 0) return state;
            var refined = (byte[])state.Clone();
            refined[condition.Slot] = facts;
            return refined;
        }

        private static IEnumerable<IOperation> Operations(BasicBlock block)
        {
            foreach (var operation in block.Operations) yield return operation;
            if (block.BranchValue != null) yield return block.BranchValue;
        }

        private void Transfer(BasicBlock block, byte[] state)
        {
            foreach (var operation in Operations(block)) Walk(operation, state);
        }

        /// <summary>Applies what <paramref name="operation"/> does to the facts, in the order it runs.</summary>
        private void Walk(IOperation operation, byte[] state)
        {
            if (operation == null || operation.ConstantValue.HasValue) return;
            var slot = 0; // set by Slot before each use
            switch (operation)
            {
                case ISimpleAssignmentOperation assignment when !assignment.IsRef && Slot(assignment.Target, out slot):
                    Walk(assignment.Value, state);
                    // A declaration or a statement only stores the value. An assignment whose value the code goes on
                    // to use (`(r = Save()) is { IsSuccess: true }`, `IsGood(r = Save())`) is a use of the local as
                    // well, as a plain `r` in that place would be. A branch condition that checks it refines the
                    // local afterwards (CheckedSlot).
                    state[slot] = assignment.Parent == null || assignment.Parent is IExpressionStatementOperation ? Evaluate(assignment.Value, state) : Looked(Evaluate(assignment.Value, state));
                    return;

                case IFlowCaptureOperation capture:
                    // A capture of a local is the local itself: its uses count where the capture is read.
                    if (_aliases.Contains(capture.Id)) return;
                    Walk(capture.Value, state);
                    if (_captures.TryGetValue(capture.Id, out slot)) state[slot] = Evaluate(capture.Value, state);
                    return;

                case IPropertyReferenceOperation property when _types.Access(property.Property) != StateAccess.None:
                    byte facts;
                    if (Slot(property.Instance, out slot))
                    {
                        facts = state[slot];
                    }
                    else
                    {
                        Walk(property.Instance, state);
                        facts = Evaluate(property.Instance, state);
                    }

                    var access = _types.Access(property.Property);
                    _reads.Add(new StateRead(property, access, facts));

                    // Past the read, the value is what the read needs: the read throws otherwise.
                    if (slot >= 0) state[slot] = access == StateAccess.ResultError ? Failure : Success;
                    return;

                case ILocalReferenceOperation _:
                    if (Slot(operation, out slot)) state[slot] = IsWritten(operation) ? Unknown : Looked(state[slot]);
                    return;

                case IFlowCaptureReferenceOperation capture:
                    // The compiler's own temporary is read once, where the code used the value: only a capture of a
                    // local stands for a use of that local.
                    if (_aliases.Contains(capture.Id) && Slot(capture, out slot)) state[slot] = IsWritten(capture) ? Unknown : Looked(state[slot]);
                    return;

                default:
                    foreach (var child in operation.Children) Walk(child, state);
                    return;
            }
        }

        /// <summary>The facts about the value of <paramref name="operation"/>, after <see cref="Walk"/> has run on it.</summary>
        private byte Evaluate(IOperation operation, byte[] state)
        {
            switch (operation)
            {
                case ILocalReferenceOperation _:
                case IFlowCaptureReferenceOperation _:
                    return Slot(operation, out var slot) ? state[slot] : Unknown;
                // The flow evaluates only values of a Result or a Maybe: the language puts a conversion
                // between a value of another type and the local or the read that takes it.
                case IInvocationOperation invocation:
                    return _types.Made(invocation.TargetMethod);
                case IAwaitOperation _:
                    return Unchecked;
                case IConversionOperation conversion when conversion.OperatorMethod != null:
                    return _types.Converted(conversion.OperatorMethod);
                case IConversionOperation conversion when conversion.Conversion.IsIdentity:
                    return Evaluate(conversion.Operand, state);
                case IPropertyReferenceOperation property when _types.IsNone(property.Property):
                    return Failure;
                default:
                    return Unknown;
            }
        }

        /// <summary>A use of a value that may have checked it: the fresh value is no longer unchecked.</summary>
        private static byte Looked(byte facts) => (facts & Unchecked) == 0 ? facts : (byte)((facts & ~Unchecked) | Unknown);

        /// <summary>True when the reference is where a value is stored: an out or ref argument, or the target of an assignment.</summary>
        private static bool IsWritten(IOperation reference)
        {
            var parent = reference.Parent;
            if (parent is IArgumentOperation argument)
            {
                var kind = argument.Parameter?.RefKind ?? RefKind.None;
                return kind == RefKind.Ref || kind == RefKind.Out;
            }

            // A deconstruction writes through the tuples and declarations around its variables.
            var child = reference;
            while (parent is ITupleOperation || parent is IDeclarationExpressionOperation)
            {
                child = parent;
                parent = parent.Parent;
            }

            return parent is IAssignmentOperation assignment && assignment.Target == child;
        }

        /// <summary>The slot of a followed local, or of a capture of a Result or a Maybe.</summary>
        private bool Slot(IOperation operation, out int slot)
        {
            switch (operation)
            {
                case ILocalReferenceOperation local when _locals.TryGetValue(local.Local, out slot):
                    return true;
                case IFlowCaptureReferenceOperation capture when _captures.TryGetValue(capture.Id, out slot):
                    return true;
                default:
                    slot = -1;
                    return false;
            }
        }

        /// <summary>The slot of a value checked in a branch condition, unwrapping an inline assignment such as <c>(r = Save()).IsSuccess</c>.</summary>
        private bool CheckedSlot(IOperation operation, out int slot)
        {
            var assignment = operation as ISimpleAssignmentOperation;
            return Slot(assignment != null ? assignment.Target : operation, out slot);
        }

        /// <summary>What a branch on <paramref name="condition"/> says about a followed value on each side.</summary>
        private Refinement Condition(IOperation condition)
        {
            switch (condition)
            {
                // The graph turns a ! of a condition into a branch on the other side, so no case for it here.
                case IPropertyReferenceOperation property when CheckedSlot(property.Instance, out var slot):
                    var told = _types.Told(property.Property);
                    return new Refinement(slot, told.WhenTrue, told.WhenFalse);

                case IBinaryOperation binary when binary.OperatorKind == BinaryOperatorKind.Equals || binary.OperatorKind == BinaryOperatorKind.NotEquals:
                    var notEquals = binary.OperatorKind == BinaryOperatorKind.NotEquals;
                    if (binary.RightOperand.ConstantValue.Value is bool right) return Compared(binary.LeftOperand, right, notEquals);
                    if (binary.LeftOperand.ConstantValue.Value is bool left) return Compared(binary.RightOperand, left, notEquals);
                    return Refinement.None;

                case IIsPatternOperation pattern:
                    return Matched(pattern.Value, pattern.Pattern);

                case IInvocationOperation invocation:
                    // The receiver of an extension: the argument of its first parameter, also when a named
                    // argument comes first.
                    foreach (var argument in invocation.Arguments)
                    {
                        if (argument.Parameter?.Ordinal != 0 || !CheckedSlot(argument.Value, out var receiver)) continue;
                        var tried = _types.Tried(invocation.TargetMethod);
                        return new Refinement(receiver, tried.WhenTrue, tried.WhenFalse);
                    }

                    return Refinement.None;

                case IFlowCaptureReferenceOperation capture when _conditions.TryGetValue(capture.Id, out var captured):
                    return Condition(captured);

                default:
                    return Refinement.None;
            }
        }

        private Refinement Compared(IOperation operand, bool constant, bool notEquals)
        {
            var refinement = Condition(operand);
            return constant == !notEquals ? refinement : refinement.Swapped();
        }

        private Refinement Matched(IOperation value, IPatternOperation pattern)
        {
            switch (pattern)
            {
                case IConstantPatternOperation constant when constant.Value.ConstantValue.Value is bool matched:
                    return Compared(value, matched, notEquals: false);
                case INegatedPatternOperation negated:
                    return Matched(value, negated.Pattern).Swapped();
                default:
                    return Refinement.None;
            }
        }

        private readonly struct Refinement
        {
            public static readonly Refinement None = new Refinement(-1, 0, 0);

            public readonly int Slot;
            public readonly byte WhenTrue;
            public readonly byte WhenFalse;

            public Refinement(int slot, byte whenTrue, byte whenFalse)
            {
                Slot = slot;
                WhenTrue = whenTrue;
                WhenFalse = whenFalse;
            }

            public Refinement Swapped() => new Refinement(Slot, WhenFalse, WhenTrue);
        }
    }

    /// <summary>A read of Value or Error, and the facts about the value it reads.</summary>
    internal readonly struct StateRead
    {
        public readonly IPropertyReferenceOperation Operation;
        public readonly StateAccess Access;
        public readonly byte Facts;

        public StateRead(IPropertyReferenceOperation operation, StateAccess access, byte facts)
        {
            Operation = operation;
            Access = access;
            Facts = facts;
        }
    }

    internal enum StateAccess
    {
        None,
        ResultValue,
        ResultError,
        MaybeValue,
    }
}
