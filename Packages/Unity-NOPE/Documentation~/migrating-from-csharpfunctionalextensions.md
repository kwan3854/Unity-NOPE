# Migrating from CSharpFunctionalExtensions

Written against: **CSharpFunctionalExtensions 3.7.0** (its `netstandard2.0` assembly, the one Unity loads) and **NOPE 1.8.0**.

If you have used [CSharpFunctionalExtensions](https://github.com/vkhorikov/CSharpFunctionalExtensions) (CFE below) on a
server, most of NOPE will look familiar: the two libraries share most operator names. That makes a migration look like a
search-and-replace, and it is not one. This guide lists every public method family of CFE 3.7.0 with what it becomes in
NOPE, and the behaviour that changes although the code still compiles. A project in the middle of a migration can
convert at the boundary with the [interop sample](#converting-at-the-boundary).

The guide is checked, not only written: [How this guide is checked](#how-this-guide-is-checked) says how.

Each row has a status:

- **same name**: NOPE has the operation under CFE's name. The notes say where a shape or a parameter differs.
- **renamed to**: NOPE has the operation under another name, given in the NOPE column.
- **not yet (#issue)**: NOPE does not have it yet; the issue tracks it. The notes give what to write until then.
- **skipped (reason)**: NOPE does not have it on purpose. The notes give what to write instead.

Most skips have one of these reasons:

- **composition**: one or two existing operators do it. An operator that is a composition of at most two others goes
  into the documentation as a recipe, not into the API (positioning, section 7.3, rule 4 (b)). Every operator costs up
  to seven methods in NOPE (one synchronous and three asynchronous shapes on two backends), and each one a game
  instantiates with value types is separate native code on IL2CPP.
- **conditional variant**: `BindIf`, `MapIf`, `TapIf`, `CheckIf`, `TapErrorIf` and `TapIfTry` are one existing operator
  and a condition, so they would add six families of seven shapes and no new capability.
- **deferred**: kept out until someone asks for it (LINQ query syntax on `Result`, `BindZip`, `CombineInOrder`).
- **System.Transactions**: there is no `TransactionScope` use case in a game client. The static field of CFE that touches
  `System.Transactions` is also why CFE throws `TypeInitializationException` in a Unity 6 Mono player with managed
  stripping set to Minimal or High (positioning, section 4.6).
- **one result type**: NOPE has `Result<T, E>` only. `Result<T>`, `Result` and `UnitResult<E>` become `Result<T, string>`,
  `Result<Unit, string>` and `Result<Unit, E>`.

The design record behind these decisions is `docs/design/positioning.md` in the repository, sections 7 and 9.

## Contents

- [Namespaces and types](#namespaces-and-types)
- [Creating and reading results](#creating-and-reading-results)
- [Operators on the result types (35 families)](#operators-on-the-result-types)
- [Maybe (27 families)](#maybe)
- [Asynchronous code](#asynchronous-code)
- [Passing state without a closure](#passing-state-without-a-closure)
- [Behaviour differences a search-and-replace will not catch](#behaviour-differences)
- [Unity objects](#unity-objects)
- [Converting at the boundary](#converting-at-the-boundary)
- [How this guide is checked](#how-this-guide-is-checked)

## Namespaces and types

| | CFE | NOPE | Notes |
|---|---|---|---|
| <a id="t-namespaces"></a>Namespaces | `using CSharpFunctionalExtensions;` | `using NOPE.Runtime.Core.Result;`, `using NOPE.Runtime.Core.Maybe;`, and `using NOPE.Runtime.Core;` for `Unit` | The operators are extension methods in the namespace of their type, `Deconstruct` included: a file without the `using` does not see them |
| <a id="t-result-t-e"></a>Result with a typed error | `Result<T, E>` | `Result<T, E>` | A `readonly struct` in both |
| <a id="t-result-t"></a>Result with a text error | `Result<T>` | `Result<T, string>` | One result type in NOPE (skipped: one result type) |
| <a id="t-unit-result"></a>Result without a value | `UnitResult<E>` | `Result<Unit, E>` | `Unit.Value` is the value of a success |
| <a id="t-result"></a>Result without a value, text error | `Result` | `Result<Unit, string>` | |
| <a id="t-maybe"></a>Optional value | `Maybe<T>` | `Maybe<T>` | |
| <a id="t-interfaces"></a>Interfaces | `IResult`, `IResult<T>`, `IResult<T, E>`, `IUnitResult<E>` and the others | none | One result type, so there is nothing to abstract over |
| <a id="t-properties"></a>Properties | `IsSuccess`, `IsFailure`, `Value`, `Error`; `HasValue`, `HasNoValue`, `Value` | the same names | Reading `Value` of a failure, or `Error` of a success, throws another exception: [behaviour differences](#behaviour-differences) |
| <a id="t-none"></a>No value | `Maybe<T>.None`, and `Maybe.None`, which converts to any `Maybe<T>` | `Maybe<T>.None` | Name the type: `Maybe<Item>.None` |
| <a id="t-configuration"></a>Global settings | `Result.Configuration` (`ErrorMessagesSeparator`, `DefaultConfigureAwait`, `DefaultTryErrorHandler`) | none | Skipped (global mutable setting): statics are not reset without a domain reload, and behaviour that depends on a global cannot be tested in isolation. [Asynchronous code](#asynchronous-code) has what replaces `DefaultConfigureAwait` |
| <a id="t-ddd"></a>Domain modelling | `ValueObject`, `Entity`, `EnumValueObject`, `SimpleValueObject`, `ComparableValueObject` | none | Out of scope: unrelated to error handling, and reflection-based equality is a poor fit for IL2CPP |
| <a id="t-json"></a>Serialisation | `System.Text.Json` converters (`CSharpFunctionalExtensions.Json.Serialization`; in the `net8.0` assembly, not in the `netstandard2.0` one that Unity loads) | none | Not in the core package |

## Creating and reading results

The static and instance methods of CFE's types, by name. Equality members (`Equals`, `GetHashCode`, `==`) are left
out; where they answer differently, [Behaviour differences](#behaviour-differences) has the rows.

<!-- members:begin -->
| Member | Status | NOPE | Notes |
|---|---|---|---|
| <a id="f-success"></a>`Success` | same name | `Result<T, E>.Success(value)` | CFE: `Result.Success<T, E>(value)`, `Result.Success(value)` for a `Result<T>`, `Result.Success()`, `UnitResult.Success<E>()`. NOPE: `Result<T, E>.Success(value)` on the generic type, `Result<T, string>.Success(value)`, `Result<Unit, E>.Success(Unit.Value)`. A value converts implicitly too: `Result<Item, GameError> r = item;` |
| <a id="f-failure"></a>`Failure` | same name | `Result<T, E>.Failure(error)` | CFE: `Result.Failure<T, E>(error)`, `Result.Failure<T>(message)`, `Result.Failure(message)`, `UnitResult.Failure(error)`. NOPE: `Result<T, E>.Failure(error)`, or an implicit conversion from `E`. CFE refuses a `null` or empty error, NOPE does not: [behaviour differences](#behaviour-differences) |
| <a id="f-successif"></a>`SuccessIf` | same name | `Result.SuccessIf(condition, value, error)` | NOPE needs a value: `Result.SuccessIf(condition, Unit.Value, error)` for CFE's `Result.SuccessIf(condition, error)`. Both take a `bool` or a `Func<bool>` |
| <a id="f-failureif"></a>`FailureIf` | same name | `Result.FailureIf(condition, value, error)` | As `SuccessIf` |
| <a id="f-of"></a>`Of` | renamed to | `Result<T, E>.Success(value)` | **Name trap.** CFE's `Result.Of(value)` wraps a value, and CFE's `Result.Of(func)` runs `func` and wraps its result; neither catches anything. NOPE's `Result.Of(func, errorConverter)` is CFE's `Result.Try`. Write `Result<T, E>.Success(value)` or `Result<T, E>.Success(func())` |
| <a id="f-try"></a>`Try` | renamed to | `Result.Of(func, errorConverter)` | Runs `func` inside `try` / `catch` and turns an exception into a failure. NOPE has no default error handler (CFE's is `Result.Configuration.DefaultTryErrorHandler`): pass one, such as `e => e.Message`. For an `Action`, return `Unit.Value` |
| <a id="f-combine"></a>`Combine` | same name | `Result.Combine(…)`, `Result.CombineValues(…)` | `Combine` returns a `Result<Unit, E>`; `CombineValues` returns the values, as a tuple (two to five results) or an array. **NOPE returns the first failure; CFE joins every error**: [behaviour differences](#behaviour-differences) |
| <a id="f-firstfailureorsuccess"></a>`FirstFailureOrSuccess` | renamed to | `Result.Combine(…)` | NOPE's `Combine` already returns the first failure |
| <a id="f-convertfailure"></a>`ConvertFailure` | skipped (composition) | | `Result<K, E>.Failure(result.Error)` |
| <a id="f-trygetvalue"></a>`TryGetValue` | same name | `TryGetValue(out value)` | On `Result` and `Maybe`. An extension method in NOPE: needs the `using` of its type. CFE's `Result<T>` and `Result<T, E>` also have `TryGetValue(out value, out error)`; NOPE has only the form with one `out`, and the other does not compile. `var (isSuccess, value, error) = result;` gives all three |
| <a id="f-trygeterror"></a>`TryGetError` | same name | `TryGetError(out error)` | CFE's `Result<T>` and `Result<T, E>` also have `TryGetError(out error, out value)`; NOPE has only the form with one `out`. `var (isSuccess, value, error) = result;` gives all three |
| <a id="f-getvalueordefault"></a>`GetValueOrDefault` | same name | `GetValueOrDefault(defaultValue)` | On `Maybe`, and on `Result` since 1.7.0 (synchronous). CFE's lazy `GetValueOrDefault(Func<T>)` is skipped (an overload rule: next to `GetValueOrDefault(T)`, a `null` argument would be ambiguous): `result.IsSuccess ? result.Value : factory()`. CFE's `GetValueOrDefault(selector, defaultValue)`: `maybe.Match(selector, () => defaultValue)`, `result.Match(selector, _ => defaultValue)` |
| <a id="f-getvalueorthrow"></a>`GetValueOrThrow` | same name | `GetValueOrThrow(exception)` | On `Maybe` only, in both libraries. CFE takes a message or an exception; NOPE takes an exception: `GetValueOrThrow(new InvalidOperationException(message))`. Without one, NOPE throws `InvalidOperationException` |
| <a id="f-tostring"></a>`ToString` | same name | `ToString()` | Since 1.7.0 (#90): `Success(42)`, `Failure(error)`, `Some(42)`, `None`. Four differences in the text: [behaviour differences](#behaviour-differences) |
| <a id="f-from"></a>`From` | same name | `Maybe<T>.From(value)` | Or the implicit conversion from `T`. CFE's `Maybe.From(value)` infers `T`; NOPE's needs `Maybe<T>.From`. CFE's lazy `Maybe<T>.From(Func<T>)`: `Maybe<T>.From(func())` |
<!-- members:end -->

## Operators on the result types

CFE 3.7.0 has 35 families of extension methods on `Result`, `Result<T>`, `Result<T, E>` and `UnitResult<E>`, counting
each name once over every result type and every asynchronous shape. In NOPE they all apply to `Result<T, E>`.

<!-- families:result:begin -->
| Family | Status | NOPE | Notes |
|---|---|---|---|
| <a id="r-asmaybe"></a>`AsMaybe` | skipped (composition) | | `result.IsSuccess ? Maybe<T>.From(result.Value) : Maybe<T>.None` |
| <a id="r-bind"></a>`Bind` | same name | `Bind` | CFE's `Bind` to a `UnitResult<E>` is `Bind` to a `Result<Unit, E>` |
| <a id="r-bindif"></a>`BindIf` | skipped (conditional variant) | | `result.Bind(x => condition ? step(x) : Result<T, E>.Success(x))` |
| <a id="r-bindoptional"></a>`BindOptional` | skipped (composition) | | `result.Bind(m => m.HasValue ? step(m.Value).Map(v => Maybe<K>.From(v)) : Result<Maybe<K>, E>.Success(Maybe<K>.None))` |
| <a id="r-bindtry"></a>`BindTry` | renamed to | `BindSafe` | The error handler (`Func<Exception, E>`) is required |
| <a id="r-bindwithtransactionscope"></a>`BindWithTransactionScope` | skipped (System.Transactions) | | |
| <a id="r-bindzip"></a>`BindZip` | skipped (deferred) | | `result.Bind(x => step(x).Map(y => (x, y)))` |
| <a id="r-check"></a>`Check` | same name | `Check` | Since 1.7.0 (#91), every shape |
| <a id="r-checkif"></a>`CheckIf` | skipped (conditional variant) | | `condition ? result.Check(step) : result` |
| <a id="r-combine"></a>`Combine` | renamed to | `Result.CombineValues` | CFE's `Combine()` on a list of results is NOPE's static `Result.CombineValues(results)` for a `List` or any `IReadOnlyList` (another sequence needs `ToArray()`), or `Result.Combine(results)` to drop the values. NOPE returns the first failure: [behaviour differences](#behaviour-differences) |
| <a id="r-combineinorder"></a>`CombineInOrder` | skipped (deferred) | | Await the tasks one after the other, then `Result.CombineValues` |
| <a id="r-compensate"></a>`Compensate` | renamed to | `OrElse` | `OrElse(() => fallback)` takes no argument and keeps `E`. For a fallback that reads the error or changes its type: `result.Match(v => Result<T, E2>.Success(v), e => fallback(e))`. `Or(fallbackResult)` is the eager form |
| <a id="r-deconstruct"></a>`Deconstruct` | same name | `Deconstruct` | Since 1.7.0 (#90), one shape: `var (isSuccess, value, error) = result;`. Replace `isFailure` with `!isSuccess`. The three-element form is a trap: [behaviour differences](#behaviour-differences) |
| <a id="r-ensure"></a>`Ensure` | same name | `Ensure` | `Ensure(predicate, error)` is the same. CFE's `Ensure(predicate, Func<T, E> errorFactory)` is `EnsureWith(predicate, errorFactory)` since 1.7.0 (#91): a name of its own, so that `Ensure(predicate, null)` and an error type that is a delegate keep binding to `Ensure` |
| <a id="r-ensurenot"></a>`EnsureNot` | skipped (composition) | | `result.Ensure(x => !predicate(x), error)` |
| <a id="r-ensurenotnull"></a>`EnsureNotNull` | skipped (composition) | | `result.Ensure(x => x != null, error)`. For a nullable value type, CFE's `EnsureNotNull` also turns a `Result<T?, E>` into a `Result<T, E>`; the recipe keeps `T?`, so add `.Map(x => x.Value)` |
| <a id="r-finally"></a>`Finally` | same name | `Finally` | |
| <a id="r-getvalueordefault"></a>`GetValueOrDefault` | same name | `GetValueOrDefault` | Since 1.7.0 (#91), synchronous. The lazy default: [Creating and reading results](#creating-and-reading-results) |
| <a id="r-map"></a>`Map` | same name | `Map` | CFE's `Map(func, context)`: [Passing state without a closure](#passing-state-without-a-closure) |
| <a id="r-maperror"></a>`MapError` | same name | `MapError` | CFE's `MapError` to a `string` gives a `Result<T>`; NOPE's gives a `Result<T, string>` |
| <a id="r-mapif"></a>`MapIf` | skipped (conditional variant) | | `result.Map(x => condition ? f(x) : x)` |
| <a id="r-maptry"></a>`MapTry` | renamed to | `MapSafe` | The error handler (`Func<Exception, E>`) is required |
| <a id="r-mapwithtransactionscope"></a>`MapWithTransactionScope` | skipped (System.Transactions) | | |
| <a id="r-match"></a>`Match` | same name | `Match` | NOPE's `Match` returns a value. CFE's `Match(Action, Action)`: `if (result.TryGetValue(out var v)) … else …`, or `Tap` and `TapError` |
| <a id="r-onfailurecompensate"></a>`OnFailureCompensate` | renamed to | `OrElse` | As `Compensate` |
| <a id="r-onsuccesstry"></a>`OnSuccessTry` | renamed to | `TapSafe` | `TapSafe(action, errorHandler)` keeps the value; CFE's `OnSuccessTry` returns a `Result` without it |
| <a id="r-required"></a>`Required` | skipped (composition) | | `result.Bind(m => m.ToResult(error))` |
| <a id="r-select"></a>`Select` | skipped (deferred) | | LINQ query syntax on `Result`. `Map` is `Select` |
| <a id="r-selectmany"></a>`SelectMany` | skipped (deferred) | | LINQ query syntax on `Result`. `Bind` is `SelectMany` |
| <a id="r-tap"></a>`Tap` | same name | `Tap` | With or without the value |
| <a id="r-taperror"></a>`TapError` | same name | `TapError` | Since 1.7.0 (#91), every shape. CFE's `TapError(Action)` without the error: `TapError(_ => …)` |
| <a id="r-taperrorif"></a>`TapErrorIf` | skipped (conditional variant) | | `result.TapError(e => { if (condition) action(e); })` |
| <a id="r-tapif"></a>`TapIf` | skipped (conditional variant) | | `result.Tap(x => { if (condition) action(x); })` |
| <a id="r-tapiftry"></a>`TapIfTry` | skipped (conditional variant) | | `condition ? result.TapSafe(action, errorHandler) : result` |
| <a id="r-taptry"></a>`TapTry` | renamed to | `TapSafe` | The error handler (`Func<Exception, E>`) is required |
<!-- families:result:end -->

Not counted above, because the `netstandard2.0` assembly that Unity loads does not have them (CFE's `net8.0` assembly
does): `ToResult` and `ToResultAsync` on nullable values, and `ReadResultAsync` and `ReadUnitResultAsync` on
`HttpResponseMessage`.

## Maybe

CFE 3.7.0 has 27 families of extension methods on `Maybe<T>`, counting the ones that make a `Maybe` from something else
(a value, a dictionary, a sequence).

<!-- families:maybe:begin -->
| Family | Status | NOPE | Notes |
|---|---|---|---|
| <a id="m-asmaybe"></a>`AsMaybe` | renamed to | `Maybe<T>.From` | `Maybe<T>.From(value)`, or the implicit conversion. A nullable value type: `x.HasValue ? Maybe<int>.From(x.Value) : Maybe<int>.None`. On a `Result`: [Operators on the result types](#operators-on-the-result-types) |
| <a id="m-asnullable"></a>`AsNullable` | skipped (composition) | | `maybe.HasValue ? maybe.Value : (int?)null` (#91) |
| <a id="m-bind"></a>`Bind` | same name | `Bind` | CFE's `Bind(func, context)`: [Passing state without a closure](#passing-state-without-a-closure) |
| <a id="m-bindoptional"></a>`BindOptional` | skipped (composition) | | `maybe.Match(v => step(v).Map(k => Maybe<K>.From(k)), () => Result<Maybe<K>, E>.Success(Maybe<K>.None))` |
| <a id="m-choose"></a>`Choose` | same name | `Choose` | |
| <a id="m-deconstruct"></a>`Deconstruct` | same name | `Deconstruct` | Since 1.7.0 (#90): `var (hasValue, value) = maybe;` |
| <a id="m-execute"></a>`Execute` | same name | `Execute` | CFE 3.7.0 marks `Execute` obsolete in favour of `Tap`; NOPE has both. CFE's returns `void` (`Task` when asynchronous); NOPE's returns the `Maybe` (a `UniTask` or `Awaitable` of it), so it chains like `Tap`. A call as a statement, or `await maybe.Execute(…)`, works unchanged |
| <a id="m-executenovalue"></a>`ExecuteNoValue` | same name | `ExecuteNoValue` | CFE 3.7.0 marks it obsolete in favour of `TapNoValue`; in NOPE it is the name. Returns the `Maybe` in NOPE and `void` or `Task` in CFE, as `Execute` |
| <a id="m-flatten"></a>`Flatten` | skipped (composition) | | `maybe.Bind(m => m)` (#91) |
| <a id="m-getvalueordefault"></a>`GetValueOrDefault` | same name | `GetValueOrDefault` | The lazy and the selector forms: [Creating and reading results](#creating-and-reading-results) |
| <a id="m-getvalueorthrow"></a>`GetValueOrThrow` | same name | `GetValueOrThrow` | Takes an exception, not a message |
| <a id="m-map"></a>`Map` | same name | `Map` | CFE's `Map(func, context)`: [Passing state without a closure](#passing-state-without-a-closure) |
| <a id="m-match"></a>`Match` | same name | `Match` | NOPE's `Match` returns a value. CFE's `Match(Action, Action)`: `Execute` and `ExecuteNoValue` |
| <a id="m-optional"></a>`Optional` | skipped (composition) | | `maybe.Match(r => r.Map(v => Maybe<T>.From(v)), () => Result<Maybe<T>, E>.Success(Maybe<T>.None))` |
| <a id="m-or"></a>`Or` | same name | `Or` | `Or(value)` and `Or(otherMaybe)` are eager. CFE's `Or(Func<…>)`: `OrElse(() => …)` |
| <a id="m-select"></a>`Select` | same name | `Select` | |
| <a id="m-selectmany"></a>`SelectMany` | same name | `SelectMany` | The form that query syntax uses, `SelectMany(binder, resultSelector)`. CFE's `SelectMany(binder)`: `Bind(binder)` |
| <a id="m-tap"></a>`Tap` | same name | `Tap` | |
| <a id="m-tapnovalue"></a>`TapNoValue` | renamed to | `ExecuteNoValue` | Every shape (#91) |
| <a id="m-toinvertedresult"></a>`ToInvertedResult` | skipped (composition) | | `maybe.HasValue ? Result<Unit, E>.Failure(error) : Result<Unit, E>.Success(Unit.Value)` |
| <a id="m-tolist"></a>`ToList` | skipped (composition) | | `maybe.Match(v => new List<T> { v }, () => new List<T>())` (#91) |
| <a id="m-toresult"></a>`ToResult` | same name | `ToResult(error)` | CFE's `ToResult(message)` for a `Result<T>` is `ToResult<T, string>(message)`. CFE's `ToResult(Func<E> errorFactory)`: [Passing state without a closure](#passing-state-without-a-closure) |
| <a id="m-tounitresult"></a>`ToUnitResult` | skipped (composition) | | `maybe.ToResult(error).Map(_ => Unit.Value)`; CFE's `ToUnitResult()` on a `Maybe<E>`: `maybe.HasValue ? Result<Unit, E>.Failure(maybe.Value) : Result<Unit, E>.Success(Unit.Value)` |
| <a id="m-tryfind"></a>`TryFind` | same name | `TryFind` | On `IReadOnlyDictionary<TKey, TValue>`, as CFE's, and on `Dictionary<TKey, TValue>` and `IDictionary<TKey, TValue>` (#103). With both libraries imported, which one a call binds depends on where the `using`s are, and NOPE's returns NOPE's `Maybe`: [TryFind with both libraries imported](#tryfind-with-both-libraries-imported) |
| <a id="m-tryfirst"></a>`TryFirst` | same name | `TryFirst` | |
| <a id="m-trylast"></a>`TryLast` | same name | `TryLast` | |
| <a id="m-where"></a>`Where` | same name | `Where` | |
<!-- families:maybe:end -->

### TryFind with both libraries imported

CFE's `TryFind` takes an `IReadOnlyDictionary<TKey, TValue>` and its key by value; NOPE's has one for
`IReadOnlyDictionary` that takes the key as `in`, one for `Dictionary` and one for `IDictionary` (#103). The compiler
takes the `TryFind` it finds first, searching outward from the call; between two at the same level it prefers CFE's
by-value key. An `IDictionary` receiver always binds NOPE's, as CFE has none for it.

| Where the `using`s are | `Dictionary` | `IReadOnlyDictionary` | `SortedDictionary`, `ReadOnlyDictionary` |
|---|---|---|---|
| At the same level: both at the top of the file, both inside the `namespace` block (StyleCop's SA1200), or both after a file-scoped `namespace` | NOPE's (until 1.7.0: `CS0121`) | CFE's | `CS0121`, as before |
| CFE's outside (at the top of the file, or a `global using`), NOPE's inside the `namespace` block or after a file-scoped `namespace` | NOPE's | **NOPE's, silently** (until 1.7.0: CFE's) | NOPE's, as before |
| NOPE's outside, CFE's inside | CFE's | CFE's | CFE's |

A call that moves from CFE's to NOPE's returns a `NOPE.Runtime.Core.Maybe.Maybe<TValue>` instead of a
`CSharpFunctionalExtensions.Maybe<TValue>`. Code that names CFE's type, or passes the result to a CFE parameter, stops
compiling (`CS0029`, `CS1503`). Code that writes `var` and uses only members both types have compiles and behaves
differently: `ToString()` prints `Some(v)` / `None` instead of `v` / `No value` ([below](#b-maybe-tostring)),
`ToResult(error)` returns NOPE's `Result<T, E>` instead of CFE's `Result<T>`, and a `null` dictionary throws
`ArgumentNullException` (`dict`) where CFE's throws `NullReferenceException`.

## Asynchronous code

| | CFE | NOPE | Notes |
|---|---|---|---|
| <a id="a-task-chains"></a>Chains | `Task<Result<T, E>>`, `Task<Maybe<T>>` | `UniTask<Result<T, E>>` with the define `NOPE_UNITASK`, `Awaitable<Result<T, E>>` with `NOPE_AWAITABLE` (Unity 6 and later) | The same operator names continue a chain on a task: `Map`, `Bind`, `Tap`, `TapError`, `Ensure`, `EnsureWith`, `Check`, `Match`, `MapError`, `Finally`, `Or`, `OrElse`, `MapSafe`, `BindSafe`, `TapSafe`, and on `Maybe` `Map`, `Bind`, `Tap`, `Where`, `Select`, `SelectMany`, `Match`, `Execute`, `ExecuteNoValue`, `Or`, `OrElse`, `Finally`, `ToResult`, `GetValueOrDefault`, `GetValueOrThrow`. A method that returns the chain returns the UniTask: `UniTask<int>` for CFE's `Task<int>` |
| <a id="a-async-methods"></a>`async` methods | `async Task<Result<T, E>>` | `async UniTask<Result<T, E>>` | An `async UniTask` method can `await` a `Task` |
| <a id="a-bridge"></a>An existing `Task` | | `task.AsUniTask()` | For a `Task` of a NOPE result. It continues on the caller's `SynchronizationContext`; on a thread without one (a worker thread) it throws `InvalidOperationException`: there, `task.AsUniTask(false)`, or `await` the task in an `async UniTask` method (`ContinuationThreadTests.AsUniTask_ThrowsWithoutASynchronizationContext`). For a `Task` of a CFE result, the sample's `ToNope()` ([Converting at the boundary](#converting-at-the-boundary)) |
| <a id="a-valuetask"></a>`ValueTask` chains | `CSharpFunctionalExtensions.ValueTasks` (in the `net8.0` assembly, not in the `netstandard2.0` one that Unity loads) | `UniTask` | Skipped: UniTask and `Awaitable` are the Unity-native choices, and a third backend adds about 120 methods |
| <a id="a-configureawait"></a>Thread after an `await` | `Result.Configuration.DefaultConfigureAwait` (default `false`) | nothing to configure | A NOPE operator adds no thread switch: the chain continues where its source completes. The row [Continuation after real async work](#b-continuation) has the measured cases |
| <a id="a-of"></a>An asynchronous function that may throw | `Result.Try(async () => …, errorHandler)` | `Result.Of(async () => …, errorConverter)` | Returns a `UniTask<Result<T, E>>` (or an `Awaitable`). CFE's `Result.Of(async () => …)` catches nothing: [`Of`](#f-of) |

## Passing state without a closure

CFE 3.7.0 has overloads that take a context argument after the function (`TContext`), so that the function captures
nothing, on six families: `Map`, `MapError` and `MapIf` on the result types, and `Bind`, `Map` and `Match` on
`Maybe`. Since 1.7.0, NOPE has the same overloads with the state first, before the functions (#81). Move the context to the
front and make the lambda `static`: the compiler then rejects a lambda that still captures, and the call allocates
nothing. Passing a method group in its place allocates a delegate on every call at C# 9, the version Unity compiles
with, so wrap it: `static (x, c) => func(x, c)`. Since 1.8.0, `Map`, `Bind`, `Tap`, `Ensure` and `Match` of a result
also take a state with a function that returns a task, and on a `UniTask` or `Awaitable` of a result (#105, #212).
After 1.8.0, `Map`, `Bind` and `Match` of `Maybe` take a state with a function that returns a task as well (#238). For
`MapError` of a result and `ToResultWith` of `Maybe`, a function that returns a task does not compile with a state
(CS0619: their asynchronous shapes are reserved for #105 and planned in #238); capture the state in the lambda of the
asynchronous overload instead.
Each row runs both libraries side by side in the test it names.

<!-- state-overloads:begin -->
| CFE | Status | NOPE | Notes |
|---|---|---|---|
| <a id="s-result-map"></a>`result.Map(func, context)` | same name | `result.Map(context, static (x, c) => func(x, c))` | The state comes first. `StatePassingRowTests.ResultMap` |
| <a id="s-result-maperror"></a>`result.MapError(func, context)` | same name | `result.MapError(context, static (e, c) => func(e, c))` | The state comes first. `StatePassingRowTests.ResultMapError` |
| <a id="s-result-mapif"></a>`result.MapIf(condition, func, context)` | skipped (conditional variant) | | `MapIf` is skipped: [Operators on the result types](#operators-on-the-result-types) |
| <a id="s-maybe-bind"></a>`maybe.Bind(func, context)` | same name | `maybe.Bind(context, static (x, c) => func(x, c))` | The state comes first. `StatePassingRowTests.MaybeBind` |
| <a id="s-maybe-map"></a>`maybe.Map(func, context)` | same name | `maybe.Map(context, static (x, c) => func(x, c))` | The state comes first. `StatePassingRowTests.MaybeMap` |
| <a id="s-maybe-match"></a>`maybe.Match(onValue, onNone, context)` | same name | `maybe.Match(context, static (x, c) => onValue(x, c), static c => onNone(c))` | The state comes first, then the two functions in CFE's order. `StatePassingRowTests.MaybeMatch` |
| <a id="s-maybe-toresult-factory"></a>`maybe.ToResult(() => error)` | renamed to | `maybe.ToResultWith(context, static c => makeError(c))` | The factory runs only for `None`. For a factory you already hold: `maybe.ToResultWith(factory, static f => f())`. `ToResult` has no factory overload: it would compete with `ToResult(error)` when the error type is itself a delegate. `StatePassingRowTests.MaybeToResultFactory` |
<!-- state-overloads:end -->

## Behaviour differences

Code that compiles after a search-and-replace can still behave differently. Each row is a test that runs both libraries
side by side (`dotnet/migration/Tests` in the repository).

| Topic | CFE 3.7.0 | NOPE 1.8.0 | Test |
|---|---|---|---|
| <a id="b-default"></a>`default(Result<T, E>)` | a success with `default(T)`; the same for `Result<T>`, `UnitResult<E>` and `Result`. It equals `Success(default(T))` | a failure with `default(E)`, which equals `Failure(default(E))`. Otherwise `Equals` agrees: two results are equal when both are successes with equal values or failures with equal errors. CFE's result types have no `==`; NOPE's `==` and `!=` answer as `Equals` | `BehaviourTableTests.Default_IsASuccessInCfe_AndAFailureInNope`, `BehaviourTableTests.ResultEquals_AgreesExceptForDefault` |
| <a id="b-null-error"></a>A failure with a `null` error, or an empty `string` | throws `ArgumentNullException`, for every result type | allowed | `BehaviourTableTests.NullOrEmptyError_ThrowsInCfe_AndIsAllowedInNope` |
| <a id="b-of"></a>`Result.Of(…)` | `Result.Of(value)` wraps a value; `Result.Of(func)` runs `func` and lets its exception through. Catching is `Result.Try(func, errorHandler)` | `Result.Of(func, errorConverter)` runs `func` inside `try` / `catch` and returns a failure | `BehaviourTableTests.ResultOf_CatchesNothingInCfe_AndCatchesInNope` |
| <a id="b-value-of-failure"></a>Reading `Value` of a failure | throws `ResultFailureException<E>` (`ResultFailureException` for a `Result<T>`), whose message contains the error | throws `InvalidOperationException("Attempted to access Value of a failed Result.")`, without the error: naming it would box it on the getter's call path, which Burst does not compile (`BC1020`, #90) | `BehaviourTableTests.ValueOfAFailure_ThrowsAnotherException` |
| <a id="b-error-of-success"></a>Reading `Error` of a success | throws `ResultSuccessException` | throws `InvalidOperationException("Attempted to access Error of a successful Result.")` | `BehaviourTableTests.ErrorOfASuccess_ThrowsAnotherException` |
| <a id="b-combine"></a>Combining several failures | `Result.Combine(…)`, and `Combine()` on a list, join every error with `Result.Configuration.ErrorMessagesSeparator` (`", "`): `Failure(a, b)`. A `Result<T, E>` needs an `E` that implements `ICombine`, or a function that composes the errors | `Result.Combine(…)` and `Result.CombineValues(…)` return the first failure: `Failure(a)` | `BehaviourTableTests.CombineOfTwoFailures_JoinsInCfe_AndKeepsTheFirstInNope` |
| <a id="b-continuation"></a>Continuation after real async work | on the thread pool by default (`ConfigureAwait(false)`); on the main thread with `DefaultConfigureAwait = true`, whatever thread completed the source | where the source completed: the main thread for `task.AsUniTask()` (measured, because `AsUniTask()` captures the context) and for Unity's player-loop UniTask sources (inferred from UniTask's design, not measured in the console harness); a worker thread for a `UniTaskCompletionSource` completed on a worker thread, or after `SwitchToThreadPool()` | `ContinuationThreadTests`, 20 runs per case, every one as stated. The positioning experiment measured the same (`docs/design/experiments/positioning/results/coreclr-net9.md`, section 6). A source that is already complete when the chain reaches it continues inline, on the thread that built the chain, in both libraries |
| <a id="b-tostring"></a>`result.ToString()` | `Success(42)` / `Failure(error)` | the same since 1.7.0 (#90); before, the type name | `BehaviourTableTests.ToString_OfAValueAndOfAnError_IsTheSame` |
| <a id="b-tostring-culture"></a>`ToString()` of a number, a date or another `IFormattable` payload | the current culture: `Success(1,5)` on a German system | the invariant culture: `Success(1.5)` everywhere (#90) | `BehaviourTableTests.ToString_OfAFormattablePayload_UsesTheCurrentCultureInCfe_AndTheInvariantCultureInNope` |
| <a id="b-tostring-null"></a>`ToString()` of a `null` payload; of `default` | `Success()`; `default` is a success, `Success(0)` | `Success(null)`; `default` is a failure, `Failure(null)` with a reference-type error such as `string`, and `default(E)` with a value-type error: `Failure(0)` for an `int` (#90) | `BehaviourTableTests.ToString_OfANullPayload_AndOfDefault` |
| <a id="b-tostring-unit"></a>`ToString()` of a success without a value | `Success` | `Success(())`: `Unit` prints `()` | `BehaviourTableTests.ToString_OfASuccessWithoutAValue` |
| <a id="b-maybe-tostring"></a>`maybe.ToString()` | the bare value, or `No value` | `Some(value)` or `None`, so that a maybe is not mistaken for its value (#90) | `BehaviourTableTests.MaybeToString_IsTheBareValueInCfe_AndSomeOrNoneInNope` |
| <a id="b-maybe-equals-value"></a>`maybe.Equals(value)` with the value typed `object`: a boxed value, a `HashSet<object>`, NUnit's `Assert.That(maybe, Is.EqualTo(5))` | `true` when the maybe holds an equal value: CFE's `Maybe<T>` implements `IEquatable<object>` | `false`: a `Maybe<T>` equals only another `Maybe<T>`. With the value typed `T`, `maybe.Equals(5)` and `maybe == 5` are `true` in both, through the conversion from `T` | `BehaviourTableTests.MaybeEquals_AValueAsObject_IsTrueInCfe_AndFalseInNope` |
| <a id="b-maybe-equals-default"></a>`maybe == default` for a value type, such as a `Maybe<int>` | compares with `default(T)`, the value `0`: `false` for `None`, `true` for `From(0)`. CFE's `==(Maybe<T>, T)` wins over its `==(Maybe<T>, Maybe<T>)` | compares with `default(Maybe<T>)`, which is `None`: `true` for `None`, `false` for `From(0)`. Write what is meant: `maybe.HasNoValue`, or `maybe == 0`. For a reference type, both are `true` for `None` only | `BehaviourTableTests.MaybeEqualsDefault_IsTheValueInCfe_AndNoneInNope` |
| <a id="b-deconstruct"></a>`var (isSuccess, isFailure, value) = result;` | the state twice, then the value | with `var` it always compiles, as NOPE's `(isSuccess, value, error)`: `isFailure` receives the value and `value` the error. Nothing warns where the types still fit: `if (isFailure)` with a `Result<bool, E>`, or `Use(value)` with a `Result<string, string>` (also `var (isSuccess, _, value) = result;`), which uses the error, `null` on a success. Write `var (isSuccess, value, _) = result;` (#90) | `BehaviourTableTests.Deconstruct_WithThreeNames_BindsOtherPositions` |

## Unity objects

`Maybe<T>.From(obj)` with a destroyed `UnityEngine.Object` has a value in both libraries: Unity's `== null` reports the
object as null, but a generic `Maybe<T>` cannot call Unity's operator. For CFE this was measured in Unity 6000.0.85f2
and 7000.0.0a23 (`docs/design/experiments/positioning/results/upm-package-depending-on-cfe.md`); for NOPE it is pinned
by `Maybe_From_DestroyedUnityObject_HasValue_Issue41_Issue62` in `Assets/Tests/Suite/Maybe/MaybeTypeTests.cs`, which
the Unity jobs run.

For Unity objects, NOPE has `Maybe<T>.FromAlive(obj)`, which returns `None` for a destroyed object, and `WhereAlive()`
and `TryGetAlive(out value)` (namespace `NOPE.Runtime.UnityKit`) for a `Maybe` that may have outlived its object.
`FromAlive_UnityObject_TreatsDestroyedAsNone_AndExistingFromIsUnchanged` in `Assets/Tests/Suite/Maybe/AliveTests.cs`
tests them in the Unity jobs. CFE has no equivalent. This is not a row of the table above, because no test outside
Unity can destroy a `UnityEngine.Object`.

## Converting at the boundary

A project rarely migrates in one commit. The package has an importable sample for the time in between: in the Package
Manager, select Unity NOPE, then *Samples*, then *Import* next to **CSharpFunctionalExtensions interop**. It adds `ToNope()`
for `Result<T, E>`, `Result<T>`, `UnitResult<E>`, `Result` and `Maybe<T>`, the way back (`ToCfe()`, `ToCfeResult()` or
`ToCfeUnitResult()`, by type), and turns a `Task` of a CFE
result into a `UniTask` of a NOPE result (with `NOPE_UNITASK`).

**Import it only into a project that already has CFE**: without it, the project stops compiling with `CS0246`. Delete
the imported folder to undo it. The NOPE package itself does not depend on CFE: its `dependencies` list is empty, and
the sample's code enters a project only when the sample is imported. Its README
(`Samples~/CSharpFunctionalExtensionsInterop/README.md`) has the details, including the one conversion that throws: a
NOPE failure without an error has no CFE equivalent.

## How this guide is checked

`dotnet/migration/Tests` in the repository runs on every pull request, against CFE from NuGet (the version this guide
names, with a locked restore) and NOPE's sources:

- **Every family is listed.** `FamilyInventoryTests` reads CFE's `netstandard2.0` assembly and groups its public
  extension methods by name and by what they extend: 35 families on the result types and 27 on `Maybe`. The two family
  tables above must list exactly these names, each with one of the four statuses; a "not yet" row names an issue and a
  "skipped" row its reason. The table of members is checked the same way against the static and instance methods of
  CFE's types. Every name the NOPE column gives for a "same name" or "renamed to" row must be a public method of NOPE
  on the same type (for a member, on each type of CFE's that declares it), and a "skipped" or "not yet" family must not
  exist in NOPE on the same type.
- **The version is the one tested.** `FamilyInventoryTests.GuideVersion_IsThePinnedAndLoadedCfeVersion` compares the
  version in this guide's first line with the pinned version and with the CFE assembly that the tests load.
- **Every behaviour row is a test.** Each row of [Behaviour differences](#behaviour-differences) names its test, and
  `BehaviourTableTests.EveryRowNamesATestThatExists` checks that the test exists. The test runs both libraries.
- **The guide is enough to migrate.** The CFE purchase scenarios of the positioning experiment
  (`docs/design/experiments/positioning/Scenarios/CfeScenarios.cs` and `AsyncCfeTask.cs`) were migrated using these
  rows only: every line that changed names the row it applies (`// guide: <row id>`), and `MigrationDiffTests` checks
  each annotation against this guide. `MigratedScenarioChecksumTests` runs the CFE original and the migrated NOPE code on
  the experiment's inputs and requires the same checksums.
- **The state-passing rows follow NOPE.** `StatePassingBlockTests` fails when NOPE has state-passing overloads and the
  rows above still say "not yet", and the other way around. Each filled row names its own test of
  `StatePassingRowTests`, whose code is the row's code as printed here: CFE's call and NOPE's call compile in the test,
  and run on a value and on a failure or `None` with the same outcome. `EveryFilledRow_IsTheCodeOfItsOwnTest` checks
  that each call of the row is in the test named after the row.
- **The sample converts both ways.** `InteropRoundTripTests` runs every conversion of the sample, and
  `PackageBoundaryTests` checks that `package.json` has no dependency and that no assembly definition of the package
  outside `Samples~` mentions CFE.
- **The prose is reviewed, not tested.** No test reads the notes and recipes of the tables, or the CFE and NOPE columns
  of the behaviour table: a review checks them against both libraries.
