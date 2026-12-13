# Analyzers

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/analyzers.md) · [日本語](ja/analyzers.md) · [中文](zh-CN/analyzers.md)</sub>

The package ships five Roslyn analyzers (`Runtime/Analyzers/NOPE.Analyzers.dll`). There is nothing to install: Unity runs them in the assemblies that reference `NOPE.Runtime`, on Unity 2022.3, 6000.0, 6000.6 and the Unity 7 alpha. `NOPE.Runtime` is auto-referenced, so these are `Assembly-CSharp` and every assembly whose `.asmdef` references `NOPE.Runtime`. An assembly that does not reference `NOPE.Runtime` is never reported in, and the DLL is not copied into a player build.

| Rule | Default | What it reports |
|---|---|---|
| `NOPE001` | Warning | A statement drops a `Result<T, E>`, so a failure would vanish. Also when the result is inside a `Task`, `ValueTask`, `UniTask` or `Awaitable`, awaited or not. |
| `NOPE002` | Off | A `catch (Exception)` or a `catch` without a type follows a `try` block that awaits. Cancelling the awaited operation throws `OperationCanceledException`, and this catch handles it like any failure. |
| `NOPE006` | Off | An `async` lambda that a NOPE method takes as a synchronous callback. Taken as an `Action`, it runs as `async void`: the chain goes on before it ends, and an exception in it goes to the synchronization context. Taken as a `Func`, its task ends up inside the returned value (`Map` gives a `Result<Task<X>, E>`) and nothing awaits it. This happens where no async overload fits, for example in a project without `NOPE_UNITASK` or `NOPE_AWAITABLE`. |
| `NOPE007` | Off | `default(Result<T, E>)` or `new Result<T, E>()`. The value is a failure whose error is `default(E)`, `null` for a reference type, and no code chose it. |
| `NOPE008` | Off | `Success(null)`, `Failure(null)`, or a constant `null` converted to a `Result<T, E>`. The runtime does not check these arguments, so code that reads `Value` or `Error` gets `null`. |

```csharp
Save(data);                         // NOPE001
await SaveAsync(data);              // NOPE001
store?.Save(data);                  // NOPE001
button.onClick.AddListener(() => Save(data));   // NOPE001: the handler drops the result

_ = Save(data);                     // fine: the discard is explicit
return Save(data);                  // fine
Log(Save(data));                    // fine: an argument
Save(data).Match(ok => 1, e => 0);  // fine: the chain ends in a value that is not a Result

try { await LoadAsync(token); }
catch (Exception e) { return e.Message; }   // NOPE002: a cancelled load is now a failure

try { await LoadAsync(token); }
catch (Exception e) { throw new LoadException(e); }   // NOPE002: a failure for the caller too

try { await LoadAsync(token); }
catch (OperationCanceledException) { throw; }
catch (Exception e) { return e.Message; }   // fine

try { await LoadAsync(token); }
catch (Exception e) when (!(e is OperationCanceledException)) { return e.Message; }   // fine

try { await LoadAsync(token); }
catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
catch (Exception e) { return e.Message; }   // fine: a timeout is a failure here, on purpose

// In a project without NOPE_UNITASK or NOPE_AWAITABLE:
Save(data).Tap(async x => await UploadAsync(x));     // NOPE006: async void, the chain does not wait
Load(id).Map(async x => await ScoreAsync(x));        // NOPE006: a Result<Task<int>, E> that nothing awaits
Load(id).Tap(new Action<int>(async x => await UploadAsync(x)));   // NOPE006 in every build

// With NOPE_UNITASK or NOPE_AWAITABLE, the first two lines take NOPE's async overloads, which await the lambda: fine
await Load(id).Match(async x => await ShowAsync(x), async e => await LogAsync(e));   // fine: Match returns the task

return default(Result<Level, string>);       // NOPE007: a failure whose error is null
return new Result<Level, string>();          // NOPE007
Result<Level, string> level = default;       // fine: the default literal, assigned before it is read

return Result<Level, string>.Failure(null);  // NOPE008: code that reads Error gets null
return null;                                 // NOPE008, in a method that returns Result<int, string>
return Result<int?, string>.Success(null);   // fine: the type says that null is meant
```

**Not reported, on purpose.**

- `NOPE001`: `_ = call`, an assignment, a `return`, an argument, and a chain whose last call returns something else (`Match`, `TryGetValue`, ...). A lambda that becomes an expression tree, as in `mock.Verify(s => s.Save())`: nothing runs there, and `_ =` does not compile in one. A lambda that NUnit takes as a test delegate, as in `Assert.Throws(() => Save())`.
- `NOPE006`: a lambda that an async overload of NOPE took: with `NOPE_UNITASK` or `NOPE_AWAITABLE`, `Tap(async x => ...)` takes a `Func<T, UniTask>` or a `Func<T, Awaitable>` and awaits it. A `Func` whose task the method returns to the caller (`Match`, `Finally`). A lambda that is a value, not a callback (`Result<Func<Task>, E>.Success(async () => ...)`). A delegate made before the call (`Action<int> a = async x => ...; result.Tap(a);`): its type is the code's own choice. A method group, and a call of a method outside `NOPE.Runtime` (`List<T>.ForEach`, your own extension methods).
- `NOPE007`: the `default` literal: `Result<T, E> r = default;` before the branches that assign it, or an optional parameter `= default`. `default(Result<T, E>?)`, which is `null`. A field that is never assigned. **Test code is not analyzed** (an assembly that references NUnit): a test makes a default `Result` on purpose, to pin down what it does.
- `NOPE008`: a type argument declared to hold `null`: `int?`, or `string?` in a nullable context. A `null` that is not a constant (a variable, a call). `SuccessIf`, `FailureIf` and the other factories. Test code is not analyzed, as for `NOPE007`.
- `NOPE002`: a catch with any `when` filter; a catch after an earlier clause that takes every `OperationCanceledException` (a `catch (OperationCanceledException)` without a filter, `catch (Exception e) when (e is OperationCanceledException)`, or UniTask's `when (e.IsOperationCanceledException())`); a catch after `catch (OperationCanceledException) when (token.IsCancellationRequested)` or another filter of that clause on a `CancellationToken`, which is how code tells its own cancellation from a timeout; a catch block that rethrows (`throw;`, `throw e;`, a throw of an `OperationCanceledException`, `ExceptionDispatchInfo.Capture(e).Throw()`, also inside a `try`/`finally` of the block), or that looks at cancellation (`OperationCanceledException`, `IsCancellationRequested`, `ThrowIfCancellationRequested`, UniTask's `IsOperationCanceledException()`); a `try` block without an `await` of its own, or whose only awaits are of UniTask's `SuppressCancellationThrow()`, which returns a cancellation as a value; a narrower catch such as `catch (IOException)`.

**Known gaps.**

- `NOPE001` loses a result once its task is used as a task without a value: `Task t = SaveAsync(); await t;`, a method `Task Run() => SaveAsync();`, `Func<Task> f = () => SaveAsync();`, `await SaveUniTask().AsUniTask();`. It does not look inside another value either: a tuple, an array, `Task.WhenAll(...)`, `SuppressCancellationThrow()`, a `Maybe<Result<T, E>>`. `Maybe<T>` and the result types of other libraries are not covered.
- `NOPE001` reports `await Task.WhenAny(a, b);` for tasks of results, because the statement drops the task that finished first. Write `_ = await Task.WhenAny(a, b);` when the tasks are read afterwards.
- `NOPE006` reads the overload the compiler chose, so a line is reported in a build without `NOPE_UNITASK` and `NOPE_AWAITABLE` and not in a build with one of them. A project whose defines differ per platform sees the finding in some builds only. A delegate made at the call (`new Action<T>(async x => ...)`, or a cast) is reported in every build. A lambda kept in a local or a field before the call is not followed. The task types it knows are those of .NET (`Task`, `ValueTask`), UniTask (`UniTask`, `UniTaskVoid`) and Unity (`Awaitable`); a task-like type of the project's own is not reported.
- `NOPE007` sees only the expression that makes the value: an array of results (`new Result<T, E>[n]`), a field that is never assigned and the `default(T)` of a generic method that a `Result` fills in are not reported.
- `NOPE008` sees only a constant `null`: a variable that holds `null` is not reported.
- `NOPE002` looks at the catch of everything only: `catch (SystemException)` swallows cancellation too and is not reported. It does not judge conditions: `if (e is IOException) throw;` counts as a rethrow. It trusts a filter on a token: after `catch (OperationCanceledException) when (token.IsCancellationRequested)`, the cancellations of other tokens reach the catch of everything without a report. An `await` inside a nested `try` that handles cancellation itself still counts as an `await` of the outer `try`.

**Severity.** `NOPE001` is a warning: the Unity Console shows it, and by itself it does not stop a compile.

> **If your project turns warnings into errors, an ignored result now fails the compile.** That is the case with `-warnaserror+` in a `csc.rsp`, and with a `.globalconfig` that raises every analyzer diagnostic (`dotnet_analyzer_diagnostic.severity = error`). Handle the result, discard it with `_ =`, or lower the rule to `Info` with one line.

In a ruleset (`Assets/Default.ruleset`), the line is `<Rule Id="NOPE001" Action="Info" />`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<RuleSet Name="NOPE" ToolsVersion="15.0">
  <Rules AnalyzerId="NOPE.Analyzers" RuleNamespace="NOPE.Analyzers">
    <Rule Id="NOPE001" Action="Info" />
  </Rules>
</RuleSet>
```

In a `.globalconfig` (`Assets/Default.globalconfig`), it is `dotnet_diagnostic.NOPE001.severity = suggestion`:

```ini
is_global = true
dotnet_diagnostic.NOPE001.severity = suggestion
```

The `.globalconfig` line needs a compiler from Roslyn 3.11 on: from there, a line that names a rule wins over `dotnet_analyzer_diagnostic.severity`. Every Unity version that CI tests brings one: Roslyn 4.3.1 in Unity 2022.3.62f2 and 6000.0.85f2, 4.10.0 in 6000.6.12f1, 5.6.0 in the Unity 7 alpha. With Roslyn 3.8 or 3.9 the line for every analyzer wins and the ignored result stays an error; there, use the ruleset line or `-nowarn:NOPE001` in a `csc.rsp`. Those two, `dotnet_analyzer_diagnostic.category-NOPE.severity` and the per-site suppressions below work on every compiler.

`NOPE002` is off. It would reach every `catch (Exception)` after an `await` in `Assembly-CSharp` and in every assembly that references NOPE, so a project turns it on when it wants it: `<Rule Id="NOPE002" Action="Warning" />` in the ruleset, or `dotnet_diagnostic.NOPE002.severity = warning` in the `.globalconfig`. Only a line that names `NOPE002` turns it on. `-warnaserror+`, `dotnet_analyzer_diagnostic.severity` and `dotnet_analyzer_diagnostic.category-<name>.severity` leave it off, whatever they are set to.

`NOPE006`, `NOPE007` and `NOPE008` are off in the same way, and each is turned on by a line that names it. Their default severity is `Info`; the line gives the severity a project wants. Turning a rule on by default, or making it a warning by default, is the maintainer's decision (CONTRIBUTING.md), so a project chooses both. In the `.globalconfig`:

```ini
is_global = true
dotnet_diagnostic.NOPE006.severity = warning
dotnet_diagnostic.NOPE007.severity = warning
dotnet_diagnostic.NOPE008.severity = warning
```

In the ruleset, the lines are `<Rule Id="NOPE006" Action="Warning" />`, and the same for `NOPE007` and `NOPE008`. Outside Unity, the same `dotnet_diagnostic` lines work in the `[*.cs]` section of an `.editorconfig`. Unity's Console shows warnings and errors; `Info` (`suggestion`) shows only in the IDE.

- `Assets/Default.ruleset` applies to every assembly of the project. A `.ruleset` next to an `.asmdef` applies to that assembly and replaces `Default.ruleset` there.
- `Assets/Default.globalconfig` applies to every assembly too, and a `.globalconfig` next to an `.asmdef` replaces it there. A ruleset does not replace a `.globalconfig`, so name a rule in one of the two files, not in both.
- `Action` is `Error`, `Warning`, `Info`, `Hidden` or `None` (off). In a `.globalconfig` the values are `error`, `warning`, `suggestion`, `silent` and `none`.
- Every rule is in the category `NOPE`. `dotnet_analyzer_diagnostic.category-NOPE.severity` sets `NOPE001`; a line for another category does not reach the rules.
- In an assembly compiled with `-warnaserror+`, `-warnaserror-:NOPE001` in the same `csc.rsp` keeps `NOPE001` a warning. `-warnaserror+:NOPE002` names the rule, so it turns it on as an error; so does `-warnaserror+:NOPE006` (or `NOPE007`, `NOPE008`). Write it after a plain `-warnaserror+`: the compiler drops the `-warnaserror+:<id>` options that come before one.

**Suppressing one place.** `#pragma warning disable NOPE001` around the lines, or `[SuppressMessage("NOPE", "NOPE001")]` on the member. `-nowarn:NOPE001` in a `csc.rsp` switches the rule off for that assembly.
