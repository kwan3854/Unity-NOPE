# Analyzers

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/analyzers.md) · [日本語](ja/analyzers.md) · [中文](zh-CN/analyzers.md)</sub>

The package ships two Roslyn analyzers (`Runtime/Analyzers/NOPE.Analyzers.dll`). There is nothing to install: Unity runs them in the assemblies that reference `NOPE.Runtime`, on Unity 2022.3, 6000.0, 6000.6 and the Unity 7 alpha. `NOPE.Runtime` is auto-referenced, so these are `Assembly-CSharp` and every assembly whose `.asmdef` references `NOPE.Runtime`. An assembly that does not reference `NOPE.Runtime` is never reported in, and the DLL is not copied into a player build.

| Rule | Default | What it reports |
|---|---|---|
| `NOPE001` | Warning | A statement drops a `Result<T, E>`, so a failure would vanish. Also when the result is inside a `Task`, `ValueTask`, `UniTask` or `Awaitable`, awaited or not. |
| `NOPE002` | Off | A `catch (Exception)`, a `catch (SystemException)` or a `catch` without a type follows a `try` block that awaits. Cancelling the awaited operation throws `OperationCanceledException`, and this catch handles it like any failure. |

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
```

**Not reported, on purpose.**

- `NOPE001`: `_ = call`, an assignment, a `return`, an argument, and a chain whose last call returns something else (`Match`, `TryGetValue`, ...). A lambda that becomes an expression tree, as in `mock.Verify(s => s.Save())`: nothing runs there, and `_ =` does not compile in one. A lambda that NUnit takes as a test delegate, as in `Assert.Throws(() => Save())`.
- `NOPE002`: a catch with any `when` filter. A catch after an earlier clause that takes the caller's own cancellation: a `catch (OperationCanceledException)`, `catch (SystemException)`, `catch (Exception)` or `catch` without a filter, or with a filter that is true for that cancellation. Such a filter is `e is OperationCanceledException`, UniTask's `e.IsOperationCanceledException()`, `token.IsCancellationRequested` (of any token: `source.Token`, `GetToken()`), `e.CancellationToken == token` or `e.CancellationToken.Equals(token)` (not with `CancellationToken.None` or `default`, which no source cancels), an `||` with one of them, or an `&&` of two; it is how code tells its own cancellation from a timeout. A catch block that rethrows (`throw;`, `throw e;`, a throw of an `OperationCanceledException`, `ExceptionDispatchInfo.Capture(e).Throw()`, also inside a `try`/`finally` of the block), or that looks at cancellation (`OperationCanceledException`, `IsCancellationRequested`, `ThrowIfCancellationRequested`, UniTask's `IsOperationCanceledException()`, `task.IsCanceled`, `TaskStatus.Canceled`, `UniTaskStatus.Canceled`, UniTask's `status.IsCanceled()`). A `try` block without an `await` of its own, or whose only awaits are of UniTask's `SuppressCancellationThrow()`, which returns a cancellation as a value, or sit in a nested `try` that keeps the cancellation: a clause there takes it, and neither that clause nor an earlier one that can catch a cancellation rethrows or looks at cancellation (an earlier `catch (IOException) { throw; }` does not count). A narrower catch such as `catch (IOException)`.

**Known gaps.**

- `NOPE001` loses a result once its task is used as a task without a value: `Task t = SaveAsync(); await t;`, a method `Task Run() => SaveAsync();`, `Func<Task> f = () => SaveAsync();`, `await SaveUniTask().AsUniTask();`. It does not look inside another value either: a tuple, an array, `Task.WhenAll(...)`, `SuppressCancellationThrow()`, a `Maybe<Result<T, E>>`. `Maybe<T>` and the result types of other libraries are not covered.
- `NOPE001` reports `await Task.WhenAny(a, b);` for tasks of results, because the statement drops the task that finished first. Write `_ = await Task.WhenAny(a, b);` when the tasks are read afterwards.
- `NOPE001` does not see a call through a function pointer (`delegate*<Result<T, E>>`, in unsafe code): Roslyn 3.8, which the analyzer is built against, has no operation for that call.
- `NOPE002` does not judge conditions: `if (e is IOException) throw;` counts as a rethrow, though no cancellation passes that `if`. `return e is IOException ? 0 : throw e;` looks the same and passes every cancellation on; telling the two apart means working out the condition for a cancellation, which the rule does not do.
- `NOPE002` does not know which token is the caller's. After `catch (OperationCanceledException) when (token.IsCancellationRequested)`, the cancellations of other tokens reach the catch of everything without a report; `when (e.CancellationToken == token)` is false for a cancellation that came through a linked token source. Nor does it check which exception's token a filter compares: `when (other.CancellationToken == token)`, with `other` an exception other than the caught one, counts as well.
- `NOPE002` reports the catch of everything after a filter it cannot read, as after one that is false for the caller's cancellation (`when (!token.IsCancellationRequested)`, a clause for timeouts): `when (IsMine(e))`, `when (token.IsCancellationRequested == true)`, `when (Equals(e.CancellationToken, token))`, `when (e.CancellationToken.Equals((object)token))`. When such a filter takes the caller's cancellation, suppress the report there.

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

- `Assets/Default.ruleset` applies to every assembly of the project. A `.ruleset` next to an `.asmdef` applies to that assembly and replaces `Default.ruleset` there.
- `Assets/Default.globalconfig` applies to every assembly too, and a `.globalconfig` next to an `.asmdef` replaces it there. A ruleset does not replace a `.globalconfig`, so name a rule in one of the two files, not in both. `Assets/Default.globalconfig` was measured on Unity 6000.0 and the Unity 7 alpha, and is not verified on Unity 2022.3; CI checks a `.globalconfig` next to an `.asmdef` there.
- `Action` is `Error`, `Warning`, `Info`, `Hidden` or `None` (off). In a `.globalconfig` the values are `error`, `warning`, `suggestion`, `silent` and `none`.
- Both rules are in the category `NOPE`. `dotnet_analyzer_diagnostic.category-NOPE.severity` sets `NOPE001`; a line for another category does not reach the rules.
- In an assembly compiled with `-warnaserror+`, `-warnaserror-:NOPE001` in the same `csc.rsp` keeps `NOPE001` a warning. `-warnaserror+:NOPE002` names the rule, so it turns it on as an error.

**Suppressing one place.** `#pragma warning disable NOPE001` around the lines, or `[SuppressMessage("NOPE", "NOPE001")]` on the member. `-nowarn:NOPE001` in a `csc.rsp` switches the rule off for that assembly.
