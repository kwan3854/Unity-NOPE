# Analyzers

<sub>[← Guides](README.md) · [README](../../../README.md) · **English** · [한국어](ko/analyzers.md) · [日本語](ja/analyzers.md) · [中文](zh-CN/analyzers.md)</sub>

The package ships eight Roslyn analyzers (`Runtime/Analyzers/NOPE.Analyzers.dll`). There is nothing to install: Unity runs them in the assemblies that reference `NOPE.Runtime`, on Unity 2022.3, 6000.0, 6000.6 and the Unity 7 alpha. `NOPE.Runtime` is auto-referenced, so these are `Assembly-CSharp` and every assembly whose `.asmdef` references `NOPE.Runtime`. An assembly that does not reference `NOPE.Runtime` is never reported in, and the DLL is not copied into a player build. `NOPE003`, `NOPE004` and `NOPE005` come with a code fix for the IDE: see **Code fixes** at the end.

| Rule | Default | What it reports |
|---|---|---|
| `NOPE001` | Warning | A statement drops a `Result<T, E>`, so a failure would vanish. Also when the result is inside a `Task`, `ValueTask`, `UniTask` or `Awaitable`, awaited or not. |
| `NOPE002` | Off | A `catch (Exception)`, a `catch (SystemException)` or a `catch` without a type follows a `try` block that awaits. Cancelling the awaited operation throws `OperationCanceledException`, and this catch handles it like any failure. |
| `NOPE003` | Off | `Value` or `Error` is read where it can throw: `Value` of a `Result<T, E>` or `Maybe<T>` that came from a call or an `await` and that a path reaches without a check, or a read where the state is sure to be the wrong one (`Value` after `if (r.IsFailure)`). |
| `NOPE004` | Off | A lambda passed to a NOPE operator captures a local, a parameter or `this`, and the operator has an overload that passes a state to the lambda. Every call of the capturing form allocates a closure and a delegate; with the [state-passing overload](result.md#6-pipelines-that-need-context) the lambda captures nothing. |
| `NOPE005` | Off | `Maybe<T>.From(x)`, or the conversion of `x` to a `Maybe<T>`, where `x` is a `UnityEngine.Object` (a `GameObject`, a component, an asset). A destroyed object is not `null` in C#, so the `Maybe` keeps it as a value. [`Maybe<T>.FromAlive`](maybe.md#5-unity-object-liveness-destroyed-objects) makes it `None`. The same goes for `GetComponent<T>()` of a missing component in the Editor: it returns a placeholder that is not `null` in C#, so `From` of it has a value in Play Mode and none in a player. |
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

var level = await LoadLevelAsync(id);
Show(level.Value);                  // NOPE003: a failed load throws here
Show(Load(id).Value);               // NOPE003
if (level.IsFailure) Log(level.Value);      // NOPE003: here it is a failure

if (level.IsFailure) return;
Show(level.Value);                  // fine: every path to it checked
Show(found.HasValue ? found.Value : fallback);       // fine
if (Find(id).TryGetValue(out var item)) Show(item);  // fine: no read at all

Show(Load(id).Map(x => x + bonus));                  // NOPE004: captures 'bonus'
Show(Load(id).Ensure(x => x <= player.Level, err));  // NOPE004: captures 'player'
Show(Load(id).Map(bonus, static (x, b) => x + b));   // fine: the state is passed
Show(Load(id).Map(x => x + 1));                      // fine: captures nothing

Show(Maybe<Texture2D>.From(icon));                   // NOPE005: a destroyed icon is a value
Maybe<Transform> anchor = transform;                 // NOPE005: the conversion does the same
Show(Maybe<Texture2D>.FromAlive(icon));              // fine: a destroyed icon is None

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
- `NOPE002`: a catch with any `when` filter. A catch after an earlier clause that takes the caller's own cancellation: a `catch (OperationCanceledException)`, `catch (SystemException)`, `catch (Exception)` or `catch` without a filter, or with a filter that is true for that cancellation. Such a filter is `e is OperationCanceledException`, UniTask's `e.IsOperationCanceledException()`, `token.IsCancellationRequested` (of any token: `source.Token`, `GetToken()`), `e.CancellationToken == token` or `e.CancellationToken.Equals(token)` (not with `CancellationToken.None` or `default`, which no source cancels), an `||` with one of them, or an `&&` of two; it is how code tells its own cancellation from a timeout. A catch block that rethrows (`throw;`, `throw e;`, a throw of an `OperationCanceledException`, `ExceptionDispatchInfo.Capture(e).Throw()`, also inside a `try`/`finally` of the block), or that looks at cancellation (`OperationCanceledException`, `IsCancellationRequested`, `ThrowIfCancellationRequested`, UniTask's `IsOperationCanceledException()`, `task.IsCanceled`, `TaskStatus.Canceled`, `UniTaskStatus.Canceled`, UniTask's `status.IsCanceled()`). A `try` block without an `await` of its own, or whose only awaits are of UniTask's `SuppressCancellationThrow()`, which returns a cancellation as a value, or sit in a nested `try` that keeps the cancellation: a clause there takes it, and neither that clause nor an earlier one that can catch a cancellation rethrows or looks at cancellation (an earlier `catch (IOException) { throw; }` does not count). A narrower catch such as `catch (IOException)`.
- `NOPE003` follows only what a method gets from a call or an `await` and keeps in a local, or reads at once (`Load(id).Value`). It leaves a value alone that came from a parameter, a field, a property, an array, a `foreach`, a pattern or an `out` argument: a caller or another method may have checked it. It counts every other use of the value as a check: passing it to a method, reading `IsSuccess` into a variable, deconstructing it, calling `Match` on it. It does not follow a local that a lambda or a local function captures, that a `finally` block uses or that a `ref` local points to. Where paths disagree (a success on one, a failure on another), it stays silent. `Success(...)` and a value converted to a `Result` are successes it knows; `Failure(...)`, an error converted to a `Result` and `Maybe<T>.None` are failures. It does not follow `Maybe<T>.From` or a value converted to a `Maybe`: they make an empty `Maybe` of `null`, and the caller may know there is no `null`. A lambda that becomes an expression tree is not run. **Test code is not analyzed**: a class with a test (a method that carries NUnit's `Test`, `TestCase`, `TestCaseSource`, `Theory`, `SetUp`, `TearDown` or their `OneTime` forms, or Unity's `UnityTest`, `UnitySetUp` or `UnityTearDown`), a class that carries `TestFixture` or `TestFixtureSource`, and a class derived from or nested in one of these. There `Assert.That(Load(id).Value, Is.EqualTo(level))` is how a test says what it expects, and a read that throws fails the test. A reference to NUnit or to Unity's Test Framework does not count: in Unity 6 every assembly sees NUnit, and every Editor assembly sees `UnityEngine.TestRunner`. So a helper without a test attribute is analyzed, also in a test assembly; to turn a rule off for a whole assembly, set it in a ruleset or `.globalconfig` next to that assembly's `.asmdef`.
- `NOPE004` reports a lambda only when NOPE has an overload of the same operator that takes a state and the same callbacks with the state added as their last parameter, as `Map(state, (x, s) => ...)` for `Map(x => ...)`. It is silent for a lambda that captures nothing, for a call that passes a state already, for an operator without such an overload (`Map` with a synchronous selector on a `UniTask<Maybe<T>>`, or `Tap` with a callback that takes no value), and for a method group or a delegate kept in a variable. It is silent too where a state would change what the code does: a captured variable that is written after its declaration (a state is a copy, and the lambda would no longer see the change), a captured struct that is not `readonly` (the same), a lambda that uses `base` or calls a local function of the method that is not `static`. **Test code is not analyzed**, as for `NOPE003`.
- `NOPE005` looks at the type of the value as written. A value of type `object` or of an interface (`Maybe<ITarget>.From(target)`) is not reported, although it may hold a `UnityEngine.Object`. Neither are `null`, `default` and a `new` object, which cannot be destroyed, nor a `From` whose `Maybe` goes straight to `WhereAlive()` or `TryGetAlive(...)`, which ask Unity themselves. **Test code is not analyzed**, as for `NOPE003`: a test makes a `Maybe` of a destroyed object to show what `From` does.
- `NOPE006`: a lambda that an async overload of NOPE took: with `NOPE_UNITASK` or `NOPE_AWAITABLE`, `Tap(async x => ...)` takes a `Func<T, UniTask>` or a `Func<T, Awaitable>` and awaits it. A `Func` whose task the method returns to the caller (`Match`, `Finally`). A lambda that is a value, not a callback (`Result<Func<Task>, E>.Success(async () => ...)`). A delegate made before the call (`Action<int> a = async x => ...; result.Tap(a);`): its type is the code's own choice. A method group, and a call of a method outside `NOPE.Runtime` (`List<T>.ForEach`, your own extension methods).
- `NOPE007`: the `default` literal: `Result<T, E> r = default;` before the branches that assign it, or an optional parameter `= default`. `default(Result<T, E>?)`, which is `null`. A field that is never assigned. **Test code is not analyzed**, as for `NOPE003`: a test makes a default `Result` on purpose, to pin down what it does.
- `NOPE008`: a type argument declared to hold `null`: `int?`, or `string?` in a nullable context. A `null` that is not a constant (a variable, a call). `SuccessIf`, `FailureIf` and the other factories. Test code is not analyzed, as for `NOPE007`.

**Known gaps.**

- `NOPE001` loses a result once its task is used as a task without a value: `Task t = SaveAsync(); await t;`, a method `Task Run() => SaveAsync();`, `Func<Task> f = () => SaveAsync();`, `await SaveUniTask().AsUniTask();`. It does not look inside another value either: a tuple, an array, `Task.WhenAll(...)`, `SuppressCancellationThrow()`, a `Maybe<Result<T, E>>`. `Maybe<T>` and the result types of other libraries are not covered.
- `NOPE001` reports `await Task.WhenAny(a, b);` for tasks of results, because the statement drops the task that finished first. Write `_ = await Task.WhenAny(a, b);` when the tasks are read afterwards.
- `NOPE002` does not judge conditions: `if (e is IOException) throw;` counts as a rethrow, though no cancellation passes that `if`. `return e is IOException ? 0 : throw e;` looks the same and passes every cancellation on; telling the two apart means working out the condition for a cancellation, which the rule does not do.
- `NOPE002` does not know which token is the caller's. After `catch (OperationCanceledException) when (token.IsCancellationRequested)`, the cancellations of other tokens reach the catch of everything without a report; `when (e.CancellationToken == token)` is false for a cancellation that came through a linked token source. Nor does it check which exception's token a filter compares: `when (other.CancellationToken == token)`, with `other` an exception other than the caught one, counts as well.
- `NOPE002` reports the catch of everything after a filter it cannot read, as after one that is false for the caller's cancellation (`when (!token.IsCancellationRequested)`, a clause for timeouts): `when (IsMine(e))`, `when (token.IsCancellationRequested == true)`, `when (Equals(e.CancellationToken, token))`, `when (e.CancellationToken.Equals((object)token))`. When such a filter takes the caller's cancellation, suppress the report there.
- `NOPE003` does not know what NOPE's own methods return: `Result<int, string>.Success(1).Map(f).Value` is reported like any call. It does not see a check in another method, and stops instead: after `Validate(result)`, a read of `result` is no longer reported as unchecked. A check kept in a variable (`var ok = r.IsSuccess; if (ok) ...`) also ends it. `default(Result<T, E>)`, which is a failure, is not followed.
- `NOPE004` does not know how often a call runs: a capturing lambda in code that runs once costs one closure and is reported all the same. It looks at NOPE's operators only, and at a lambda written in the call; a lambda kept in a variable first is not followed. When a lambda captures several variables, the message proposes a tuple of them as the state.
- `NOPE005` knows `Maybe<T>.From` and the conversion only: a `Maybe` that another method makes of a `UnityEngine.Object` (`TryFirst()` on a list of components, for example) is not reported. It cannot tell whether an object may be destroyed when the `Maybe` is made, so it reports a component's own `transform` too. `FromAlive` asks Unity, and in the Editor that needs the main thread for a destroyed `GameObject` or `Transform`: off the main thread, keep `From` and suppress the finding.
- `NOPE006` reads the overload the compiler chose, so a line is reported in a build without `NOPE_UNITASK` and `NOPE_AWAITABLE` and not in a build with one of them. A project whose defines differ per platform sees the finding in some builds only. A delegate made at the call (`new Action<T>(async x => ...)`, or a cast) is reported in every build. A lambda kept in a local or a field before the call is not followed. The task types it knows are those of .NET (`Task`, `ValueTask`), UniTask (`UniTask`, `UniTaskVoid`) and Unity (`Awaitable`); a task-like type of the project's own is not reported.
- `NOPE007` sees only the expression that makes the value: an array of results (`new Result<T, E>[n]`), a field that is never assigned and the `default(T)` of a generic method that a `Result` fills in are not reported.
- `NOPE008` sees only a constant `null`: a variable that holds `null` is not reported.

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

`NOPE003` is off in the same way, and turned on the same way: `<Rule Id="NOPE003" Action="Warning" />` in the ruleset, or `dotnet_diagnostic.NOPE003.severity = warning` in the `.globalconfig`. Code can know a result's state without a check the rule sees, so a project chooses it. `NOPE004` too: `<Rule Id="NOPE004" Action="Warning" />`, or `dotnet_diagnostic.NOPE004.severity = warning`. A closure costs an allocation per call, which matters in code that runs every frame and hardly anywhere else, so a project turns it on where that cost counts, for example in the `.ruleset` or `.globalconfig` next to the `.asmdef` of its gameplay code. `NOPE005` is off and turned on the same way: `<Rule Id="NOPE005" Action="Warning" />`, or `dotnet_diagnostic.NOPE005.severity = warning`. Code often knows that an object is alive when it makes the `Maybe`, which the rule cannot see, so a project chooses it. Unity's Console shows warnings and errors; `Info` (`suggestion`) shows only in the IDE.

```ini
is_global = true
dotnet_diagnostic.NOPE002.severity = warning
dotnet_diagnostic.NOPE003.severity = warning
dotnet_diagnostic.NOPE004.severity = warning
dotnet_diagnostic.NOPE005.severity = warning
```

`NOPE006`, `NOPE007` and `NOPE008` are off in the same way, and each is turned on by a line that names it. Their default severity is `Info`; the line gives the severity a project wants. Turning a rule on by default, or making it a warning by default, is the maintainer's decision (CONTRIBUTING.md), so a project chooses both. In the `.globalconfig`:

```ini
is_global = true
dotnet_diagnostic.NOPE006.severity = warning
dotnet_diagnostic.NOPE007.severity = warning
dotnet_diagnostic.NOPE008.severity = warning
```

In the ruleset, the lines are `<Rule Id="NOPE006" Action="Warning" />`, and the same for `NOPE007` and `NOPE008`. Outside Unity, the same `dotnet_diagnostic` lines work in the `[*.cs]` section of an `.editorconfig`. Unity's Console shows warnings and errors; `Info` (`suggestion`) shows only in the IDE.

- `Assets/Default.ruleset` applies to every assembly of the project. A `.ruleset` next to an `.asmdef` applies to that assembly and replaces `Default.ruleset` there.
- `Assets/Default.globalconfig` applies to every assembly too, and a `.globalconfig` next to an `.asmdef` replaces it there. A ruleset does not replace a `.globalconfig`, so name a rule in one of the two files, not in both. `Assets/Default.globalconfig` was measured on Unity 6000.0 and the Unity 7 alpha, and is not verified on Unity 2022.3; CI checks a `.globalconfig` next to an `.asmdef` there.
- `Action` is `Error`, `Warning`, `Info`, `Hidden` or `None` (off). In a `.globalconfig` the values are `error`, `warning`, `suggestion`, `silent` and `none`.
- Every rule is in the category `NOPE`. `dotnet_analyzer_diagnostic.category-NOPE.severity` sets `NOPE001`; a line for another category does not reach the rules.
- In an assembly compiled with `-warnaserror+`, `-warnaserror-:NOPE001` in the same `csc.rsp` keeps `NOPE001` a warning. `-warnaserror+:NOPE002` names the rule, so it turns it on as an error; so do `-warnaserror+:NOPE003` to `-warnaserror+:NOPE008`. Write it after a plain `-warnaserror+`: the compiler drops the `-warnaserror+:<id>` options that come before one.

**Suppressing one place.** `#pragma warning disable NOPE001` around the lines, or `[SuppressMessage("NOPE", "NOPE001")]` on the member. `-nowarn:NOPE001` in a `csc.rsp` switches the rule off for that assembly.

**Code fixes.** For `NOPE003`, `NOPE004` and `NOPE005` the IDE offers to rewrite the code: the light bulb, `Alt+Enter` in Rider, `Ctrl+.` in Visual Studio and VS Code. The fixes are a second DLL, `Runtime/Analyzers/NOPE.Analyzers.CodeFixes.dll`. A fix is offered where its rule reports, so the rule has to be on (see **Severity**); `suggestion` is enough.

| Rule | Fix | Before | After |
|---|---|---|---|
| `NOPE003` | Guard with a check | `Show(level.Value);` | `if (level.IsSuccess) { Show(level.Value); }` |
| `NOPE003` | Use `TryGetValue` | `Show(level.Value);` | `if (level.TryGetValue(out var value)) { Show(value); }` |
| `NOPE004` | Pass what the lambda captures as the state | `Map(x => x + bonus)` | `Map(bonus, static (x, bonus) => x + bonus)` |
| `NOPE005` | Use `FromAlive` | `Maybe<Texture2D>.From(icon)` | `Maybe<Texture2D>.FromAlive(icon)` |

- `NOPE003`: the check is `IsFailure` or `TryGetError` for a read of `Error`, and `HasValue` for a `Maybe`. When the statement declares a variable, the guard holds the rest of the block too, where the variable lives. A declaration that is only the read, `var item = level.Value;` or `var item = Load(id).Value;`, becomes the `out` variable of `TryGetValue`. Both fixes change what happens on a failure: the code now skips what the guard holds, where it threw before. That is a decision for each read, so `NOPE003` has no Fix All.
- `NOPE004`: one captured variable is the state, and the lambda's new parameter has its name, so the body stays as it is. `this` alone is passed as the state and named `self` in the lambda. Several captures become a tuple: `Map((bonus, scale), static (x, state) => x * state.scale + state.bonus)`. Every lambda of the call that takes the state gets the parameter, a call inside the lambda that is given the same captures takes them as its own state, and the lambdas become `static` from C# 9 on. The fix needs C# 8.
- `NOPE005`: a value that is converted becomes the argument of a `FromAlive` that is written out. `Maybe<Transform> anchor = transform;` becomes `Maybe<Transform> anchor = Maybe<Transform>.FromAlive(transform);`.
- `NOPE004` and `NOPE005` have Fix All for the document, the project and the solution.
- **No fix is offered where the rewrite would do something the code does not do, or would not compile.** `NOPE003`: a read that the statement does not always evaluate (after `&&`, `||` or `??`, in a branch of `?:`, inside a lambda), a value read at once in the middle of other code (`Show(Load(id).Value)`), a read where the state is sure to be the wrong one, a method that would then end without a return value. `NOPE004`: a call that names an argument or writes its type arguments, another callback of the call that is a method or captures a variable that is written, captured names that a tuple cannot have (`Item1`, `Rest`). The diagnostic stays; rewrite those by hand.

Unity names the DLL in the project files it generates, as it names the analyzers, so there is nothing to install. If the IDE does not offer the fixes after an update of the package, regenerate the project files (Preferences > External Tools > Regenerate project files).

| IDE | What was checked |
|---|---|
| Rider | The generated project files name the DLL (Unity 2022.3, 6000.0 and the Unity 7 alpha). The Roslyn that Rider 2025.3 brings loaded the fixes and applied one in a console host. The Rider window itself was not run. |
| Visual Studio | The generated project files name the DLL as an `<Analyzer>`, in both project styles. Visual Studio itself was not run. |
| VS Code with C# Dev Kit | It reads the same project files. It was not run. |

The fixes are built against Roslyn 3.8, like the analyzers, and tested on Roslyn 3.8, 4.3 and 5.6.

**Unity itself does not change.** The compiler is handed the DLL as it is handed the analyzers, finds no analyzer in it and does not load it: the same diagnostics and the same compile time with and without it, measured on Unity 2022.3, 6000.0 and the Unity 7 alpha. The DLL is not copied into a player build. There is no Editor hook and no setting, so there is nothing to turn off: a fix changes code only when you choose it in the IDE.
