# NOPE 2.0 Research B — Workstream B2: Error Handling & Result Ergonomics Across Other Languages

- **Workstream:** B2 (Other Languages & Cross-Cutting C# 9 vs. C# 14 Expressibility)
- **Access date for all citations:** `2026-12-08`
- **Target context:** NOPE 2.0 for Unity 6 (C# 9.0 / Mono & IL2CPP) and Unity 7 (CoreCLR / C# 14 & IL2CPP AOT), anchored to NOPE 2.0's core thesis: **"Errors are values, bugs are exceptions, cancellation is not a failure."**

---

## Executive Synthesis: Cross-Language Comparison Matrix

| Language / Ecosystem | Primary Sum / Error Representation | Early-Return Mechanism | Error Context & Tracing | Must-Use Enforcement | Cancellation vs. Failure Separation | Error Accumulation (Validation) | Happy-Path Heap Allocation |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Rust** | `Result<T, E>`, `Option<T>` | Postfix `?` (`Try` / `FromResidual` + `From<E1>` widening); `let ... else` | `thiserror` (`#[source]`/`#[from]`) + `anyhow`/`eyre` (`.context()`, backtraces, `tracing` spans) | Built-in `#[must_use]` on `Result` (`unused_must_use` warning) | Async cancellation is dropping a `Future` (not an `Err(E)`) | `itertools::partition_result`, `validator` / `garde` crates | Zero (`enum` value on stack) |
| **Swift 6** | `throws(E)` / `throws(any Error)`, `Result<S, F>` | `try` propagation; `guard let ... else { return }` | `Error` protocol, `LocalizedError`, typed enums | **Default must-use** for all non-`Void` functions (`SE-0047`); opt out via `@discardableResult` | `CancellationError` is an `Error` — **clashes** with concrete `throws(MyError)` in `async` | Manual / custom combinators | Low / zero for typed throws (`SE-0413` avoids existential boxing) |
| **Kotlin + Arrow 2.x** | `kotlin.Result<T>` (`Throwable`); Arrow `Either<E, A>` / `Raise<E>` | Arrow `either { x.bind(); ensure(...) }` (non-local short-circuiting); context params (`KEEP-0367`) | `Throwable` stack trace (`kotlin.Result`); typed ADTs (`Arrow`) | None in stdlib (linters / Detekt needed) | **Stdlib `runCatching` swallows `CancellationException`** (`kotlinx.coroutines#1814`); Arrow `Raise` & `Either.catch` rethrow fatal/cancellation | `zipOrAccumulate`, `mapOrAccumulate` into `NonEmptyList<E>` | `@JvmInline value class` (boxes on generic/nullable); `Raise` uses singleton/control-flow exception on failure path |
| **F# + FsToolkit** | `Result<'T, 'TError>`, `Option<'T>` | Computation expressions: `result { let! x = ... }`, `taskResult {}` | Typed DU cases; exceptions retained for bugs/diagnostics | Compiler warning `FS0020` for ignored non-`unit` values | `CancellationToken` / `OperationCanceledException` separate from `Result` | `validation { let! a = ... and! b = ... }` (`FS-1063` `MergeSources`) | DU reference type (unless `[<Struct>]`) |
| **Zig** | Error sets `error{...}`, error unions `E!T`, inferred `!T` | Prefix `try` (`x catch \|err\| return err`); `errdefer` for error-path cleanup | **Error Return Traces**: hidden register pointer + `@returnAddress()` buffer (zero heap alloc) | Compile error to discard an error union (`_ =` rejected for error unions; must `catch`/`try`) | N/A (manual / explicit error values) | Explicit arrays / slices | Zero (tagged value + stack trace buffer) |
| **Go** | Multiple returns `(T, error)` | Explicit `if err != nil { return ..., err }` (syntactic shortcuts rejected 2018–2025) | `fmt.Errorf("...: %w", err)`, `errors.Is` / `errors.As` (Go 1.13), `errors.Join` (Go 1.20) | None in compiler; relies on external `errcheck` linter | `context.Canceled` is a sentinel `error` value (checked via `errors.Is`) | `errors.Join(...)` (Go 1.20) | Zero on `nil` error; boxing on concrete error interface |
| **TypeScript (`neverthrow` / `Effect`)** | `neverthrow`: `Result<T, E>`, `ResultAsync`; `Effect`: `Effect<A, E, R>` | Generators: `safeTry(function* () { yield* ... })` / `Effect.gen(function* () { yield* ... })` | `Effect` structured `Cause` tree + OpenTelemetry-style spans/tracing | `neverthrow`: `eslint-plugin-neverthrow` (`must-use-result`); `Effect`: type-level `Effect` execution | **`Effect` strictly separates `Cause.Fail` (typed error) vs. `Cause.Die` (defect) vs. `Cause.Interrupt` (cancellation)** | `Effect.all(..., { mode: "validate" })` / `Result.combineWithAllErrors` | JS object allocation (GC-managed) |
| **Elm** | `Result e a`, `Maybe a` | `Result.andThen` / `case` pipelines | Typed ADTs + legendary human-centric compiler diagnostics | Pure expressions + exhaustive `case` | No exceptions in user code | Applicative `map2`..`mapN` / custom `Validation` | JS object allocation |
| **Haskell** | `Either e a`, `ExceptT e m a`, `Validation e a` | `do`-notation (`>>=`), GHC `ApplicativeDo` | `Semigroup` error lists, `HasCallStack` | Pure expression values + `-Wunused-do-bind` | Async exceptions separate from `Either` | `Data.Validation` (`Applicative` + `Semigroup`, no `Monad`) | Lazy thunk / heap ADT |

---

## 1. Rust

Rust is the modern gold standard for value-based error handling without exceptions: recoverable failures are values (`Result<T, E>`), unrecoverable bugs panic (`panic!`), and async cancellation is structural (dropping a `Future`) rather than an error variant.

### 1.1 `Result<T, E>`, `Option<T>`, Combinators, and `let ... else`
- **Core combinators** in [`std::result::Result`](https://doc.rust-lang.org/std/result/enum.Result.html) (accessed 2026-12-08) and [`std::option::Option`](https://doc.rust-lang.org/std/option/enum.Option.html) (accessed 2026-12-08) form the vocabulary that most other ecosystems (including NOPE) echo:
  - Transformation & chaining: `map`, `map_err`, `and_then` (monadic bind), `or_else`.
  - Bridging `Option` ↔ `Result`: `Option::ok_or(err)` (eager error) vs. `Option::ok_or_else(|| ...)` (lazy error — critical when constructing the error allocates or formats strings), plus `Result::ok` / `Result::err`.
  - Commuting nested containers: `Result<Option<T>, E>::transpose() -> Option<Result<T, E>>` and `Option<Result<T, E>>::transpose() -> Result<Option<T>, E>`, indispensable when optional lookup and fallible parsing compose.
  - Side-effect tapping without breaking chains: `Result::inspect`, `Result::inspect_err`, and `Option::inspect` — stabilized in [Rust 1.76.0 (2024-02-08)](https://blog.rust-lang.org/2024/02/08/Rust-1.76.0/) (accessed 2026-12-08) — borrow `&T` / `&E` cleanly for logging/telemetry before `?` propagation.
  - Fallback extraction: `unwrap_or_else(|e| ...)` (lazy) vs. `unwrap_or(default)` (eager).
- **`let ... else` (Rust 1.65.0, RFC 3137):** Stabilized in [Rust 1.65.0 (2022-11-03)](https://blog.rust-lang.org/2022/11/03/Rust-1.65.0/) per [RFC 3137 (`let-else`)](https://rust-lang.github.io/rfcs/3137-let-else.html) (accessed 2026-12-08), `let Ok(v) = res else { return ...; };` (or `let Some(x) = opt else { continue; };`) provides Swift `guard let`-style flat early returns whenever `?` does not apply (e.g., inside loops with `break`/`continue`, or when returning a non-`Try` type). The `else` block is required to diverge (`!`). Community guidance such as [Corrode: Rust Option Handling Best Practices](https://corrode.dev/blog/rust-option-handling-best-practices/) (accessed 2026-12-08) highlights `let ... else` as eliminating right-drift indentation without abusing `unwrap()`.

### 1.2 The `?` Operator (`Try` / `FromResidual` & Automatic Error Widening)
- Introduced originally as a replacement for `try!()` in [RFC 0243: Trait-based exception handling](https://rust-lang.github.io/rfcs/0243-trait-based-exception-handling.html) (accessed 2026-12-08) and redesigned in [RFC 3058: Try Trait v2](https://rust-lang.github.io/rfcs/3058-try-trait-v2.html) (accessed 2026-12-08) around [`std::ops::Try`](https://doc.rust-lang.org/std/ops/trait.Try.html) and [`std::ops::FromResidual`](https://doc.rust-lang.org/std/ops/trait.FromResidual.html) (accessed 2026-12-08).
- **Why `?` actually works ergonomically:** It is *not* just early return — on the error path, `FromResidual::from_residual` invokes `From<E1> for E2`, **automatically widening** a callee's narrow error `E1` into the caller's broader error `E2` (e.g., `io::Error` → `AppError::Io(io::Error)` or `anyhow::Error`). Without automatic error conversion, every `?` site would still need `.map_err(...)`, eroding most of the ergonomic win.
- Try v2 separates the "residual" type (`Result<Infallible, E>`) from the output type so `?` works uniformly across `Result`, `Option`, `ControlFlow`, and `Poll<Result<T, E>>`.

### 1.3 Ecosystem Split: `thiserror` (Libraries) vs. `anyhow` / `eyre` (Applications)
Rust's community converged on a crisp architectural split between **typed, matchable errors at library/domain boundaries** and **erased, context-rich error reports at application edges**:
- **[`thiserror`](https://docs.rs/thiserror/latest/thiserror/) / [GitHub `dtolnay/thiserror`](https://github.com/dtolnay/thiserror) (accessed 2026-12-08):** Derive macro implementing [`std::error::Error`](https://doc.rust-lang.org/std/error/trait.Error.html) and `Display` for concrete `enum` / `struct` error types with zero runtime overhead:
  - `#[error("failed to load asset {id}")]` generates `Display`.
  - `#[from]` generates `From<InnerErr> for OuterErr` (enabling `?` auto-widening) and automatically sets `Error::source()`.
  - `#[source]` marks an underlying cause without generating a `From` impl (avoiding ambiguous `From` collisions when two variants wrap the same inner type).
  - Used in libraries and domain cores where callers must branch exhaustively on failure variants (`match err { ... }`).
- **[`anyhow`](https://docs.rs/anyhow/latest/anyhow/) / [GitHub `dtolnay/anyhow`](https://github.com/dtolnay/anyhow) (accessed 2026-12-08):** Provides type-erased `anyhow::Error` (thin single-pointer heap allocation wrapping any `Error + Send + Sync + 'static`), automatic `?` conversion from any `std::error::Error`, and the `anyhow::Context` trait:
  - `.context("loading save slot")` (eager) and `.with_context(|| format!("loading slot {slot}"))` (lazy — zero allocation on `Ok`) layer human-readable breadcrumbs onto the error chain as it bubbles up.
  - Captures `std::backtrace::Backtrace` automatically when `RUST_BACKTRACE=1` (and preserves inner backtraces).
- **[`eyre`](https://docs.rs/eyre/latest/eyre/) / [GitHub `eyre-rs/eyre`](https://github.com/eyre-rs/eyre) & [`color-eyre`](https://docs.rs/color-eyre/latest/color_eyre/) (accessed 2026-12-08):** Fork of `anyhow` adding pluggable `EyreHandler`s; `color-eyre` attaches colored backtraces, source snippets, suggestion sections, and `tracing_error::SpanTrace` integration.
- **Multilingual community consensus:** Japanese, Korean, and Chinese engineering guides consistently teach the **layered hybrid**: `thiserror` in domain/infrastructure modules, `anyhow`/`eyre` at application entrypoints — e.g., Qiita ["thiserror vs anyhowで設計するRustエラーハンドリング実践ガイド"](https://qiita.com/0h-n0/items/36b6071417025136f2a4) (accessed 2026-12-08), Qiita ["【Rust】色々あるエラークレートを触ってみる【eyre・snafu・miette】"](https://qiita.com/namn1125/items/39f7b09644cafeebeb55) (accessed 2026-12-08), Korean Tistory ["Rust, Custom Error Handling"](https://mystory07092.tistory.com/55) (accessed 2026-12-08), and Chinese Juejin ["Rust thiserror / anyhow practice"](https://juejin.cn/post/7625941919236390947) (accessed 2026-12-08).

### 1.4 `#[must_use]` Enforcement & Ergonomics
- In Rust, `enum Result<T, E>` carries `#[must_use = "this `Result` may be an `Err` variant, which should be handled"]` (see [The Rust Reference — Diagnostics (`must_use`)](https://doc.rust-lang.org/reference/attributes/diagnostics.html) and [`std::result`](https://doc.rust-lang.org/std/result/), accessed 2026-12-08). `Option<T>` itself is *not* `#[must_use]` as a type (returning a discarded previous value from `HashMap::insert` is normal), but pure combinator methods on `Option` (like `Option::map`, `Option::and_then`, `Option::ok_or`) *are* annotated `#[must_use]`.
- Ignoring a `Result` emits the warn-by-default `unused_must_use` lint (commonly elevated to `#![deny(unused_must_use)]` in CI). Explicit suppression uses `let _ = fallible();`, signaling deliberate intent to code reviewers — highlighted in Zenn ["Rust の must_use 属性を使ったことはありますか？"](https://zenn.dev/doctormate/articles/32dd1afef9555c) (accessed 2026-12-08).

### 1.5 Takeaways for NOPE 2.0
1. **Separate domain errors from application error reports:** Provide a lightweight typed `Result<T, E>` for library/domain logic *and* a pragmatic default/ergonomic `Error` (or 1-arity `Result<T>` with a structured `Error` value) for game-app code so Unity devs aren't forced to invent 40 micro-error enums.
2. **Lazy variants matter for zero-GC:** Pair eager methods with lazy equivalents (`ToResult(() => ...)`, `WithContext(...)`, `GetValueOrElse(...)`) and add `Inspect` / `InspectError` (NOPE's `Tap` / `TapError`) plus `Transpose` between `Maybe<T>` and `Result<T, E>`.
3. **`#[must_use]` must be emulated via Roslyn analyzers:** C# has no built-in `#[must_use]` attribute on types, so a UPM-bundled `NOPE001` analyzer is mandatory to achieve Rust-level safety.

---

## 2. Swift

Swift demonstrates how a mainstream imperative/OOP-adjacent language blends **syntax-first error propagation** (`try` / `throws`), **typed vs. untyped errors** (Swift 6), **early-return guards** (`guard let`), and **default must-use warnings**, while also revealing a subtle trap when typed errors meet structured concurrency cancellation.

### 2.1 Swift 6 Typed Throws (`SE-0413`)
- [SE-0413: Typed throws](https://github.com/swiftlang/swift-evolution/blob/main/proposals/0413-typed-throws.md) (implemented in **Swift 6.0**, accessed 2026-12-08) allows functions and closures to declare a concrete error type: `func parse() throws(ParseError) -> AST`.
- **Unified mathematical model:**
  - Non-throwing functions are equivalent to `throws(Never)` — `Never` is the bottom type conforming to `Error`, enabling generic higher-order functions (e.g., `map<E>(_ body: (T) throws(E) -> U) throws(E) -> [U]`) to work for both throwing and non-throwing closures without duplicating overloads (`rethrows` generalization).
  - Traditional untyped `throws` is defined as `throws(any Error)` (existential type-erased error).
- **Exhaustive `do`/`catch`:** Inside a `do` block where every throwing call throws `ParseError`, Swift infers the `catch` error variable as `ParseError` and enforces **compile-time exhaustiveness** across `ParseError` cases without needing a trailing catch-all `catch { ... }` — also removing heap/existential boxing overhead (crucial for Embedded Swift). See also Japanese walkthrough Qiita ["【Swift】throwするエラーの型を指定する方法"](https://qiita.com/Ryuto_Yuz/items/82a54287de31022c2c69) (accessed 2026-12-08).
- Crucially, SE-0413 itself notes that untyped `throws` (`throws(any Error)`) *"remains a good default for most code"* (particularly across resilient module boundaries), reserving typed throws for narrow domains where callers genuinely handle all error cases or where existential overhead is prohibitive.

### 2.2 `Result<Success, Failure>` (`SE-0235`) vs. `throws`
- Standardized in [SE-0235: Add `Result` to the Standard Library](https://github.com/swiftlang/swift-evolution/blob/main/proposals/0235-add-result.md) and documented in [Apple Developer Documentation: `Result`](https://developer.apple.com/documentation/swift/result) (accessed 2026-12-08).
- **Bridging:** `Result { try throwingCall() }` captures a throwing closure into `Result<T, any Error>` (and with SE-0413, typed `Result<T, E>`), while `result.get()` rethrows back into `try` control flow.
- **When Swift developers still use `Result` over `throws`:**
  1. Storing an outcome as a value (caches, UI state, delayed handling, batching multiple results in a collection).
  2. Callback / completion-handler APIs and bridging them to `async throws` via `withCheckedThrowingContinuation { cont in legacyApi { cont.resume(with: $0) } }` (see [The Swift Programming Language: Error Handling](https://docs.swift.org/latest/documentation/the-swift-programming-language/errorhandling/), accessed 2026-12-08).

### 2.3 Early-Return Ergonomics: `guard let`, `try?`, `try!`, and `?.`
- **`guard let ... else { return ... }`:** Swift's workhorse for flat control flow (see [The Swift Programming Language: Control Flow](https://docs.swift.org/latest/documentation/the-swift-programming-language/controlflow/), accessed 2026-12-08). Unlike `if let`, the unwrapped binding stays in scope for the rest of the enclosing block, and the compiler enforces that the `else` branch exits the current scope (`return`, `throw`, `break`, `continue`, `fatalError`).
- **`try?`** converts a throwing expression into an `Optional` (discarding the error), **`try!`** asserts infallibility (trapping on error like Rust `.unwrap()`), and **`?.`** chains optionals concisely.

### 2.4 Structured Concurrency Cancellation vs. Typed Throws
- Under Swift's Structured Concurrency ([SE-0304: Structured concurrency](https://github.com/swiftlang/swift-evolution/blob/main/proposals/0304-structured-concurrency.md), accessed 2026-12-08), cooperative task cancellation throws [`CancellationError`](https://developer.apple.com/documentation/swift/cancellationerror) (accessed 2026-12-08) — which is a regular type conforming to `Error`.
- **The friction with Swift 6 typed throws:** If an `async` function declares `async throws(AppError)` and calls `try await Task.sleep(...)` or `try Task.checkCancellation()`, the compiler **rejects** direct propagation because `CancellationError` is not `AppError`. Developers are forced either to pollute every domain error enum with `case cancelled(CancellationError)`, catch-and-map cancellation manually, or revert `async` APIs to untyped `async throws` (`throws(any Error)`).
- **Direct lesson for NOPE 2.0:** Because `UniTask<Result<T, E>>` / `Awaitable<Result<T, E>>` in Unity carries cancellation on the **async task channel** (`OperationCanceledException`) while domain failures live on the **`Result<T, E>` value channel**, NOPE 2.0 naturally *avoids* Swift's typed-throws vs. `CancellationError` collision — **provided** NOPE never swallows `OperationCanceledException` into `Result.Failure`!

### 2.5 Must-Use by Default (`SE-0047` & `@discardableResult`)
- [SE-0047: Defaulting non-Void functions so they warn on unused results](https://github.com/swiftlang/swift-evolution/blob/main/proposals/0047-nonvoid-warn.md) (Swift 3, accessed 2026-12-08) flipped the traditional C/C# default: **every non-`Void` function in Swift warns if its return value is ignored**. Call sites must write `_ = foo()` or API authors must opt out with `@discardableResult` (see [Sarunw: What is `@discardableResult` in Swift](https://sarunw.com/posts/what-is-discardableresult/), accessed 2026-12-08).

### 2.6 Takeaways for NOPE 2.0
1. Keep domain errors (`Result<T, E>`) and cooperative cancellation (`OperationCanceledException` on `UniTask`/`Awaitable`) on **orthogonal channels**; Swift 6's `CancellationError` clash proves how painful mixing them into a single typed error channel becomes.
2. In C#, `if (!r.TryGetValue(out var v, out var e)) return e;` is the exact structural equivalent of Swift's `guard let` — keeping `v` in outer scope with zero nesting.

---

## 3. Kotlin & Arrow (`arrow-kt`)

Kotlin offers two indispensable case studies for NOPE 2.0: (1) a textbook cautionary tale in `kotlin.Result` + `runCatching` swallowing coroutine cancellation, and (2) Arrow 2.x's `Raise<E>` DSL showing how ergonomic typed errors + error accumulation can become without a built-in `?` operator.

### 3.1 Stdlib `kotlin.Result<T>` (`KEEP-0127`)
- Defined in [KEEP-0127: Encapsulate successful or failed function execution](https://github.com/Kotlin/KEEP/blob/main/proposals/stdlib/KEEP-0127-result.md) (`KT-18608`, authored by Roman Elizarov; API docs at [`kotlin.Result`](https://kotlinlang.org/api/core/kotlin-stdlib/kotlin/-result/), accessed 2026-12-08).
- Implemented as a `@JvmInline value class Result<out T>` wrapping `Any?` (`T` directly on success, or an internal `Failure(val exception: Throwable)` wrapper on failure) — avoiding wrapper allocation on the unboxed happy path on the JVM (though boxing occurs when used generically/nullably).
- **Why it is untyped (`Throwable` only):** KEEP-0127 explicitly designed `Result<T>` for capturing arbitrary Kotlin/JVM exception outcomes across continuation/async boundaries (such as `Continuation.resumeWith(result: Result<T>)` and parallel fan-out), *not* as a general typed-error `Either<E, A>`.
- **Why Kotlin 1.3 forbade returning `Result` directly (and why Kotlin 1.5 relaxed it):** From Kotlin 1.3 to 1.4, returning `Result<T>` from user functions was a compile error (requiring `-Xallow-result-return-type`) because the Kotlin team worried developers would misuse `Result` instead of idiomatic exceptions and wanted room for future language-level union/nullability integration. Community demand for explicit failure-returning APIs led JetBrains to lift the restriction in [Kotlin 1.5.0](https://kotlinlang.org/docs/whatsnew15.html) (accessed 2026-12-08).

### 3.2 `runCatching` and the Notorious `CancellationException` Swallowing Bug
- Kotlin's stdlib `runCatching` is simply:
  ```kotlin
  public inline fun <R> runCatching(block: () -> R): Result<R> =
      try { Result.success(block()) } catch (e: Throwable) { Result.failure(e) }
  ```
- **The bug:** Kotlin Coroutines implement structured concurrency cancellation by throwing `CancellationException` ([Kotlin Docs: Cancellation and timeouts](https://kotlinlang.org/docs/cancellation-and-timeouts.html), accessed 2026-12-08). Because `runCatching` catches `Throwable`, calling it inside a `suspend` function **silently swallows `CancellationException`** and turns cooperative cancellation into a normal `Result.failure(CancellationException)` — breaking parent-child cancellation, leaking coroutines, and triggering bogus "error" UI states.
- **Official & community backlash across EN / JA / KO / ZH:**
  - Open since 2020: [`Kotlin/kotlinx.coroutines#1814`: *"Provide a `runCatching` that does not handle a `CancellationException` but re-throws it instead."*](https://github.com/Kotlin/kotlinx.coroutines/issues/1814) (accessed 2026-12-08).
  - Roman Elizarov's influential essay [*"Kotlin and Exceptions"*](https://elizarov.medium.com/kotlin-and-exceptions-8062f589d07) (accessed 2026-12-08) emphasizes separating expected domain failures from exceptional control flow and warns against indiscriminate broad `catch`.
  - **Japanese:** Qiita ["[Kotlin Coroutine] Coroutine内では runCatchingを使わないようにする"](https://qiita.com/grhg/items/7fff6f8f291352c319be) (accessed 2026-12-08) warns against stdlib `runCatching` in coroutines and recommends rethrowing `CancellationException`.
  - **Korean:** Velog ["Coroutine CancellationException 따로 처리해야하는 케이스"](https://velog.io/@mraz3068/Coroutine-CancellationException-UseCase) (accessed 2026-12-08) documents the exact `cancellableRunCatching` workaround pattern.
  - **Chinese:** Juejin ["Kotlin Coroutines runCatching & CancellationException"](https://juejin.cn/post/7628131346834473010) (accessed 2026-12-08) highlights broken structured concurrency and leaked coroutines when `CancellationException` is wrapped in `Result.failure`.
- **Direct analogy to NOPE #59 (`Result.Of` / `*Safe`):** NOPE 1.x's `Result.Of` (`Packages/Unity-NOPE/Runtime/Core/Result/Result.ResultFactory.cs`) and `BindSafe`/`MapSafe`/`TapSafe` use bare `catch (Exception ex)` — catching `OperationCanceledException` (including `TaskCanceledException` and UniTask cancellation) identically to Kotlin's `runCatching`. **Lesson:** Any exception-to-`Result` boundary in NOPE 2.0 MUST unconditionally rethrow `OperationCanceledException` (`catch (OperationCanceledException) { throw; }`) — and consider scoping exception catching to explicitly expected exception types rather than blind `catch (Exception)`.

### 3.3 Arrow (`arrow-kt`) 1.2 / 2.x `Raise<E>` DSL & Error Accumulation
- Rather than forcing chains of `Either.flatMap` / `mapLeft`, [Arrow's `Raise<E>` DSL](https://arrow-kt.io/learn/typed-errors/from-either-to-raise/) and [Working with typed errors](https://arrow-kt.io/learn/typed-errors/working-with-typed-errors/) (accessed 2026-12-08) provide an imperative typed-error computation scope:
  ```kotlin
  fun register(name: String, age: Int): Either<DomainError, User> = either {
      ensure(name.isNotBlank()) { DomainError.EmptyName }
      val validAge = parseAge(age).bind() // short-circuits on Left
      User(name, validAge)
  }
  ```
- **Safe exception bridging:** Arrow's `Either.catch` / `Raise.catch` explicitly uses `nonFatalOrThrow()`, automatically rethrowing `CancellationException` and JVM fatal errors (`VirtualMachineError`, `OutOfMemoryError`) — fixing Kotlin stdlib's `runCatching` bug by design.
- **Context Receivers → Kotlin 2.2 Context Parameters:** Earlier Arrow 1.2/2.0 relied on `Raise<E>` extension receivers (`fun Raise<E>.step()`) or experimental context receivers; [Kotlin 2.2.0](https://kotlinlang.org/docs/whatsnew22.html) introduced **Context Parameters** ([KEEP-0367](https://github.com/Kotlin/KEEP/blob/main/proposals/KEEP-0367-context-parameters.md), accessed 2026-12-08), and [Arrow 2.2.0](https://arrow-kt.io/community/blog/2025/11/01/arrow-2-2/) (accessed 2026-12-08) shipped `arrow.core.raise.context`, letting functions declare `context(_: Raise<DomainError>)` cleanly without polluting receiver scope.
- **Ergonomic Error Accumulation:** [Arrow Validation docs](https://arrow-kt.io/learn/typed-errors/validation/) and [`mapOrAccumulate` API](https://apidocs.arrow-kt.io/arrow-core/arrow.core.raise.context/map-or-accumulate.html) (accessed 2026-12-08) allow switching from fail-fast (`bind()`) to accumulating (`NonEmptyList<E>`) *inside the same `either { ... }` block* via `zipOrAccumulate({ checkA() }, { checkB() }) { a, b -> ... }` and `list.mapOrAccumulate { item -> ... }`, eliminating applicative `<*>` boilerplate!

### 3.4 Takeaways for NOPE 2.0
1. **Never swallow `OperationCanceledException`:** Fix #59 permanently at the core boundary — every `Try`/`Catch`/`Of` helper in NOPE 2.0 must rethrow `OperationCanceledException` (mirroring Arrow's `nonFatalOrThrow()`).
2. **`Ensure` guards + `Combine`/`Accumulate` ergonomics:** Arrow's `zipOrAccumulate` and `mapOrAccumulate` show that developers don't want two totally separate ecosystems for fail-fast vs. accumulating validation; providing clean `Combine` / `ValidateAll` helpers that bridge seamlessly into `Result<T, E>` keeps API surface small.

---

## 4. F#

F# runs on the same .NET runtime as C# and Unity, making its idioms — and its community's hard-won caveats about overusing `Result` — uniquely informative for NOPE 2.0.

### 4.1 `Result<'T, 'TError>` and `Option<'T>`
- Standard F# defines [`Result<'T, 'TError>`](https://learn.microsoft.com/en-us/dotnet/fsharp/language-reference/results) (`Ok of 'T | Error of 'TError`) and [`Option<'T>`](https://learn.microsoft.com/en-us/dotnet/fsharp/language-reference/options) (`Some of 'T | None`) (accessed 2026-12-08), composed idiomatically with forward pipes (`|>`), `Option.bind`, `Option.map`, `Option.defaultValue`, and `Option.defaultWith` (lazy).

### 4.2 Computation Expressions (`FsToolkit.ErrorHandling`) — `let!` vs. `and!`
- F#'s [Computation Expressions](https://learn.microsoft.com/en-us/dotnet/fsharp/language-reference/computation-expressions) (accessed 2026-12-08) give library authors programmable `do`-notation via builder methods (`Bind`, `Return`, `ReturnFrom`, `MergeSources`).
- **[`FsToolkit.ErrorHandling`](https://github.com/demystifyfp/FsToolkit.ErrorHandling)** (accessed 2026-12-08) is the de facto F# library providing `result { ... }`, `option { ... }`, `taskResult { ... }`, `asyncResult { ... }`, and `validation { ... }`:
  - **`let!` (Monadic Bind / Early Return):** Sequential dependent steps; short-circuits immediately on the first `Error`.
  - **`and!` (Applicative `MergeSources` / Error Accumulation):** Introduced in F# 5.0 via [RFC FS-1063: Support `let!...and!...` for Applicative Functors](https://github.com/fsharp/fslang-design/blob/main/FSharp-5.0/FS-1063-support-letbang-andbang-for-applicative-functors.md) (accessed 2026-12-08). Inside `validation { let! a = validateA x; and! b = validateB y; return create a b }`, the compiler desugars independent `let! ... and!` bindings into `MergeSources`, accumulating all errors into `'TError list` (see [Jimmy Byrd: FsToolkit.ErrorHandling v2 / Validation](https://www.jimmybyrd.me/FsToolkit-ErrorHandling2/), accessed 2026-12-08).
- **Crucial breaking-change lesson in `FsToolkit.ErrorHandling` v5:** Earlier versions added `MergeSources` to the regular `result { ... }` builder too, letting users write `and!` inside `result { ... }`. Because `result` only holds a *single* `'TError` (not a list), `and!` silently failed fast — confusing users who expected error accumulation! Newer `FsToolkit.ErrorHandling` releases ([GitHub Releases](https://github.com/demystifyfp/FsToolkit.ErrorHandling/releases), accessed 2026-12-08) removed `MergeSources` from `result` so **`result` is unambiguously fail-fast** and **`validation` is unambiguously accumulating**.

### 4.3 Scott Wlaschin's ROP — and *"Against Railway-Oriented Programming"*
- Scott Wlaschin popularized `Result` pipelines across .NET in [Railway Oriented Programming](https://fsharpforfunandprofit.com/rop/) / [Recipe Part 2](https://fsharpforfunandprofit.com/posts/recipe-part2/) (accessed 2026-12-08).
- Six years later, seeing developers force `Result` everywhere, Wlaschin published the landmark corrective [*"Against Railway-Oriented Programming"* (Dec 2019)](https://fsharpforfunandprofit.com/posts/against-railway-oriented-programming/) (accessed 2026-12-08), listing **8 concrete anti-patterns**:
  1. **Don't use `Result` if you need diagnostics** (bugs/crashes need exception stack traces).
  2. **Don't use `Result` to reinvent exceptions** (stuffing arbitrary `Exception` objects into `Result<T, Exception>` destroys domain clarity).
  3. **Don't use `Result` if you need to fail fast** (broken invariants / panics should abort immediately).
  4. **Don't use `Result` if no one will see it** (private internal helpers don't all need `Result`).
  5. **Don't use `Result` if no one cares about the error cases** (when failure is just logged and ignored).
  6. **Be careful when using `Result` for I/O errors** (panics/transient infra crashes vs. expected domain I/O errors like "file not found").
  7. **Don't use `Result` if you care about performance** (especially heap-allocated DUs / closure allocations in hot loops — relevant to Unity frame loops!).
  8. **Don't use `Result` if you care about interop** (cross-boundary API ergonomics).

### 4.4 Takeaways for NOPE 2.0
1. **Explicitly document when *not* to use NOPE:** Echo Wlaschin's criteria directly in NOPE 2.0's docs ("Errors are values, bugs are exceptions") — stop encouraging `Result.Of` to catch `NullReferenceException` or `IndexOutOfRangeException`.
2. **Never conflate fail-fast and accumulating semantics under ambiguous syntax:** Keep `Combine` (or `Validation`) error-collection semantics unmistakably distinct from fail-fast `Bind` / early return.

---

## 5. Zig & Go

Zig and Go represent two radically different "systems-language" answers to explicit value-based error handling without exceptions: **Zig** invests in compiler-enforced error unions, `try`/`errdefer`, and zero-allocation error return traces; **Go** deliberately refuses syntactic sugar and relies on explicit `if err != nil` + library wrapping + external linters.

### 5.1 Zig
- **Error sets & Error unions:** In the [Official Zig Language Reference](https://ziglang.org/documentation/master/) and [zig.guide: Errors](https://zig.guide/language-basics/errors/) (accessed 2026-12-08), errors are lightweight global integer tags grouped into compile-time **error sets** (`const FileOpenError = error{ AccessDenied, OutOfMemory, FileNotFound };`) and combined with a payload via an **error union** (`FileOpenError!u32`).
- **Inferred error sets (`!T`):** Writing `fn foo() !u32` lets the compiler infer the exact error set from the function body. Trade-off documented in the Zig Reference: inferred error sets make the function implicitly generic, are **incompatible with recursion**, and are discouraged at public/ABI library boundaries where explicit error sets keep APIs stable.
- **Control flow (`try`, `catch |err|`, `errdefer`):**
  - `try expr` is pure syntax sugar for `expr catch |err| return err` (see also Japanese summary Zenn ["Zig のエラーハンドリング"](https://zenn.dev/r_mutax/scraps/530d8fd4bc3cd0), accessed 2026-12-08).
  - `catch |err| { ... }` handles or substitutes a fallback inline; discarding an error union without handling it is a **compile error**.
  - **`errdefer`** registers cleanup actions (freeing memory, rolling back partial initialization) that execute in LIFO order **only if the scope exits via an error return**, skipped completely on the success path.
- **Error Return Traces (Zero Heap Allocation!):** Designed by Andrew Kelley ([Zig January 2018 in Review](https://andrewkelley.me/post/zig-january-2018-in-review.html) and [Zig Language Reference — Error Return Traces](https://ziglang.org/documentation/master/#Error-Return-Traces), accessed 2026-12-08):
  - Instead of capturing an expensive heap-allocated stack unwind when an error is created, Zig passes a hidden `?*StackTrace` pointer in a register to error-returning functions and records each `@returnAddress()` into a fixed stack buffer *only as an error propagates upward* through `return error.X` / `try`.
  - Result: **zero heap allocation**, near-zero happy-path cost, yet full line-by-line propagation traces in debug/safe builds — even across `catch` re-throws!

### 5.2 Go
- **Core idiom:** Multiple return values `(T, error)` checked via `if err != nil { return zero, err }`.
- **Wrapping & Multi-errors:**
  - [Go 1.13 (`Working with Errors in Go 1.13`)](https://go.dev/blog/go1.13-errors) (accessed 2026-12-08) standardized error wrapping via `fmt.Errorf("load config: %w", err)`, `Unwrap() error`, `errors.Is(err, target)` (value/sentinel identity across chains), and `errors.As(err, &target)` (typed extraction across chains).
  - [Go 1.20 Release Notes](https://go.dev/doc/go1.20) (accessed 2026-12-08) added `errors.Join(errs...)` and multi-`%w` formatting (`Unwrap() []error`), enabling lightweight error accumulation.
- **The 2018–2025 Rejected Error-Syntax Saga:** Despite `if err != nil` verbosity repeatedly topping Go developer surveys:
  - 2018: [`check`/`handle` Go 2 draft](https://go.googlesource.com/proposal/+/master/design/go2draft-error-handling-overview.md) (accessed 2026-12-08) — rejected as too complex.
  - 2019: [`golang/go#32437` (`try` built-in)](https://github.com/golang/go/issues/32437) / [Design doc](https://go.googlesource.com/proposal/+/master/design/32437-try-builtin.md) (accessed 2026-12-08) — closed after heavy pushback over hidden control flow and poor debugging/annotating ergonomics.
  - 2025: [`golang/go#71203` (`?` operator)](https://github.com/golang/go/issues/71203) and [`golang/go#71528` (`? return` / `? err`)](https://github.com/golang/go/issues/71528) (accessed 2026-12-08) — both closed.
  - **Final verdict (June 2025):** Robert Griesemer's official Go Blog post [**"[ On | No ] syntactic support for error handling"**](https://go.dev/blog/error-syntax) (accessed 2026-12-08) announced: *"For the foreseeable future, the Go team will stop pursuing syntactic language changes for error handling. We will also close all open and incoming proposals that concern themselves primarily with the syntax of error handling, without further investigation."*
- **Well-documented Go critiques (critical warnings for NOPE 2.0):**
  1. **Silent ignored errors:** The Go compiler allows calling `f.Close()` and ignoring the returned `error`; teams *must* run external static analysis like [`kisielk/errcheck`](https://github.com/kisielk/errcheck) (accessed 2026-12-08).
  2. **Typed-`nil` interface footgun:** Because a Go interface holds `(dynamic type T, value V)`, returning a typed `nil` pointer (`(*MyError)(nil)`) as `error` produces `err != nil == true`! Documented in [Go FAQ: Why is my nil error value not equal to nil?](https://go.dev/doc/faq#nil_error) and Japanese pitfall guide [yunabe.jp: Go 言語 はまりどころ](https://www.yunabe.jp/docs/golang_pitfall.html) (accessed 2026-12-08).
  3. **No exhaustiveness & coupling of `(T, error)`:** Callers can inspect `T` even when `err != nil` (or vice versa), and the open `error` interface cannot be exhaustively `switch`-checked by the compiler.
  4. **Repetitive boilerplate** when propagating without context — though Go's defense (*encouraging developers to wrap errors with `%w` context instead of blindly `?`-forwarding*) is itself a nuanced point.

### 5.3 Takeaways for NOPE 2.0
1. **Zig's Error Return Traces inspire opt-in, zero-happy-path-cost diagnostics:** C# cannot inject hidden register parameters, but NOPE 2.0 can attach `[CallerFilePath]`/`[CallerLineNumber]`/`[CallerMemberName]` on `Error` creation and opt-in breadcrumbs *only on the failure path* — keeping the happy path 0-byte GC.
2. **Go's pain points prove what NOT to imitate:** Never return an unchecked `(T, E)` tuple where `T` is reachable on failure, guard against `default(Result<T, E>)` invalid/uninitialized struct states (the C# analogue of Go's nil-interface trap!), and ship a Roslyn analyzer (`errcheck` equivalent) out of the box.

---

## 6. TypeScript (`neverthrow` & `Effect`)

TypeScript has no built-in `Result`, no `?` operator, and untyped `catch (e: unknown)` exceptions — making its userland libraries a remarkably close laboratory for what NOPE 2.0 faces in C#.

### 6.1 `neverthrow`: Lightweight `Result`, `safeTry` (`yield*`), and `eslint-plugin-neverthrow`
- **[`supermacro/neverthrow`](https://github.com/supermacro/neverthrow)** (accessed 2026-12-08) provides `Result<T, E>` (`ok` / `err`), `ResultAsync<T, E>` (wrapping `Promise<Result<T, E>>` so chains stay flat across async boundaries), `andThen`, `map`, `mapErr`, `match`, `Result.combine` (fail-fast), and `Result.combineWithAllErrors` (error accumulation).
- **`safeTry` (`yield*` early-return emulation):** Because TypeScript lacks `?`, `neverthrow` leverages JS generators (`function*` / `async function*`) so `yield*` acts as a library-level `?` operator:
  ```ts
  const res = safeTry(function* () {
    const a = yield* mayFail1(); // unwraps Ok, or aborts generator & returns Err
    const b = yield* mayFail2(a);
    return ok(a + b);
  });
  ```
  Note that C# `yield return` iterators cannot receive a typed value *back* from `yield` (unlike JS two-way generators), which is why C# cannot replicate `safeTry` with `IEnumerator`, pushing C# experiments toward `await` + custom `[AsyncMethodBuilder]` instead (see Section 8.i).
- **Must-use via ESLint:** `neverthrow` explicitly recommends [`eslint-plugin-neverthrow`](https://github.com/mdbetancourt/eslint-plugin-neverthrow) / community maintained [`must-use-result` rule](https://github.com/ninoseki/eslint-plugin-neverthrow/blob/main/docs/rules/must-use-result.md) (accessed 2026-12-08), which enforces that every `Result` is consumed via `.match`, `.unwrapOr`, `._unsafeUnwrap`, `return`, or `yield*`.
- **Multilingual community reception:** Widely discussed in Korean Velog ["[TS] problem in try/catch"](https://velog.io/@dongkyun/TS-problem-in-trycatch) (accessed 2026-12-08) and Chinese Juejin ["neverthrow，ts 中优雅的异常处理方案"](https://juejin.cn/post/7674152041585295398) (accessed 2026-12-08) as the lowest-friction entry point compared to full effect systems.

### 6.2 `Effect` (Effect-TS): The 3-Channel Type & 3-Way Failure Taxonomy
- **[Effect-TS](https://effect.website/docs/error-management/expected-errors/)** (accessed 2026-12-08) models computations as a 3-channel type **`Effect<Success, Error, Requirements>`** (`A`, `E`, `R`), inspired by Scala's ZIO.
- **The 3-way failure split (a direct mirror of NOPE 2.0's core thesis!):**
  In [Expected Errors](https://effect.website/docs/error-management/expected-errors/), [Unexpected Errors](https://effect.website/docs/error-management/unexpected-errors/), and [Fibers](https://effect.website/docs/concurrency/fibers/) (accessed 2026-12-08), Effect enforces a strict ontological distinction inside its lossless **`Cause<E>`** data type:
  1. **Expected Failures (`E` → `Cause.Fail(error)`):** Recoverable domain errors tracked statically in the `Error` type channel (`Effect.fail`, `Data.TaggedError`), automatically merged as TypeScript union types (`FooError | BarError`) and exhaustively handled with `Effect.catchTag`.
  2. **Defects (`Cause.Die(defect)`):** Unexpected bugs / broken invariants / thrown JS errors. Deliberately **excluded** from the `E` channel so business logic isn't polluted by `NullReference`-style crashes; they terminate the fiber and are caught only at system boundaries for telemetry/crash reporting.
  3. **Fiber Interruption (`Cause.Interrupt(fiberId)`):** Cooperative cancellation (timeouts, user cancel, structured concurrency races). Distinct from both `Fail` and `Die` — ordinary error recovery (`catchAll`, `catchTag`) **cannot accidentally swallow interruption**!
- **Structured `Cause` trees & Tracing:** `Cause` preserves concurrent and sequential failure combinations (`Cause.Sequential`, `Cause.Parallel`) without dropping errors (unlike `try/finally` overwriting exceptions). Built-in [Tracing in Effect](https://effect.website/docs/observability/tracing/) (accessed 2026-12-08) attaches OpenTelemetry-compatible spans to fibers, so when a failure reaches a boundary, the `Cause` carries the full span hierarchy.
- **Imperative ergonomics via `Effect.gen`:** [Using Generators](https://effect.website/docs/getting-started/using-generators/) (accessed 2026-12-08) lets developers write sequential `yield*` code while automatically widening the union error type `E` across every step.
- **CJK adoption commentary:** Japanese Zenn ["「Effect」ってなんだろう？"](https://zenn.dev/bitkey_dev/articles/192224cc6b66d1) (accessed 2026-12-08) and Korean Velog ["Typescript의 Effect-TS 사용해보기"](https://velog.io/@j_6367/Typescript%EC%9D%98-Effect-TS-%EC%82%AC%EC%9A%A9%ED%95%B4%EB%B3%B4%EA%B8%B0) (accessed 2026-12-08) praise the 3-way error/defect/interruption discipline while noting Effect's steep learning curve and framework lock-in vs. lightweight `neverthrow`.

### 6.3 Takeaways for NOPE 2.0
1. **Direct validation of NOPE 2.0's thesis:** Effect-TS's `Fail` / `Die` / `Interrupt` tripartition is the clearest industry formalization of *"Errors are values (`Result`), bugs are exceptions (uncaught `Exception`), cancellation is not a failure (`OperationCanceledException`)"*.
2. **Stay lightweight like `neverthrow`, borrow the failure ontology of `Effect`:** Unity game projects will not adopt a heavy ZIO-style runtime/DI framework, but adopting Effect's strict 3-way separation inside a zero-alloc `readonly struct Result` captures its core cancellation/defect separation without the framework lock-in.

---

## 7. Elm & Haskell (Distinct Contributions)

### 7.1 Elm: Zero Runtime Exceptions & "Compiler Errors for Humans"
- **Total absence of runtime exceptions in user code:** As documented in [An Introduction to Elm: Error Handling](https://guide.elm-lang.org/error_handling/) (accessed 2026-12-08), Elm has no `null`, no `undefined`, and no `throw` in user code. All optionality uses `Maybe a` (`Just a | Nothing`), all fallible operations use `Result error value` (`Ok value | Err error`), and **exhaustive `case` checking** guarantees every branch is handled at compile time.
- **Diagnostic UX as a first-class feature:** Evan Czaplicki's seminal post [*"Compiler Errors for Humans"*](https://elm-lang.org/news/compiler-errors-for-humans) (accessed 2026-12-08) pioneered showing exact code snippets, plain-language explanations, and concrete fix suggestions — directly influencing Rust's compiler diagnostics.
- **Takeaway for NOPE 2.0:** When NOPE 2.0 ships Roslyn analyzers (`NOPE001`, `NOPE002`, etc.), write Elm-grade diagnostic messages and IDE CodeFixes (e.g., *"Result of `LoadSave()` is ignored; check with `TryGetValue`, chain with `Bind`, or discard explicitly with `_ = ...`"*).

### 7.2 Haskell: Why `Monad` Cannot Accumulate Errors (`Validation` vs. `Either`) & `ApplicativeDo`
- **`Either` / `ExceptT` vs. `Data.Validation`:**
  - Standard `Either e a` (and transformer [`Control.Monad.Trans.Except`](https://hackage.haskell.org/package/transformers/docs/Control-Monad-Trans-Except.html), accessed 2026-12-08) is a **`Monad`** whose bind operator has type:
    `(>>=) :: m a -> (a -> m b) -> m b`
    **Mathematical reason `Monad` cannot accumulate errors:** The second computation (`a -> m b`) *cannot even be constructed* until an actual value `a` is produced by the first computation. If the first fails with `Left e1`, there is no `a` to pass to the continuation — short-circuiting is forced by the type signature itself!
  - By contrast, [`Data.Validation`](https://hackage.haskell.org/package/validation/docs/Data-Validation.html) (accessed 2026-12-08) is isomorphic to `Either`, deliberately has **no `Monad` instance**, and provides an **`Applicative`** instance constrained on `Semigroup e`:
    `(<*>) :: Validation e (a -> b) -> Validation e a -> Validation e b`
    Because both operands are independent values already in hand, `Failure e1 <*> Failure e2 = Failure (e1 <> e2)` combines all errors via `Semigroup` (`NonEmpty e` / list concatenation). (See also Japanese explanation Zenn ["Applicative / Validation"](https://zenn.dev/eagle/articles/learn-haskell-from-ai), accessed 2026-12-08.)
- **GHC `ApplicativeDo`:** Documented in the [GHC User's Guide — 6.2.4. Applicative do-notation](https://ghc.gitlab.haskell.org/ghc/doc/users_guide/exts/applicative_do.html) (accessed 2026-12-08), `{-# LANGUAGE ApplicativeDo #-}` analyzes variable dependencies inside imperative-looking `do` blocks and automatically desugars independent bindings into `(<*>)` instead of `(>>=)`, enabling error accumulation (or parallelism) without manual applicative syntax.
- **Takeaway for NOPE 2.0:** Don't fight mathematics — sequential dependent steps (`TryGetValue` / `Bind`) must fail fast, while independent multi-field validations need an explicit applicative combinator (`Combine` / `Validate`) that accepts independent inputs and aggregates errors into an error collection.

---

## 8. Cross-Cutting Analysis: C# 9 (Unity 6) vs. C# 14 (Unity 7 CoreCLR) Expressibility

**Unity C# baseline reality (2026):**
- **Unity 6 (6000.x):** Officially targets **C# 9.0** with `.NET Standard 2.1` (Mono / IL2CPP) — see [Unity 6000.0 Manual: C# compiler and language version reference](https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/overview-of-dot-net-in-unity/csharp-compiler) (accessed 2026-12-08), though Unity 6 bundles a newer Roslyn compiler (4.3+) that still respects certain polyfilled attributes.
- **Unity 7 (CoreCLR):** Transitions Editor/Desktop runtimes to CoreCLR targeting **.NET 10 / C# 14** (with IL2CPP remaining for AOT mobile/console targets) — see [Microsoft Learn: What's new in C# 14](https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-14) and Japanese deep-dive Zenn ["Unity：CoreCLR が来るので、C# 14 / .NET 10 までに増えた機能をおさらいする"](https://zenn.dev/ruccho/articles/unity-coreclr-features) (accessed 2026-12-08).
- **C# 15 (.NET 11) horizon:** [C# 15 Unions specification](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/proposals/csharp-15.0/unions) / [`csharplang` `unions.md`](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-15.0/unions.md) (accessed 2026-12-08) introduces native union types and exhaustive `switch` matching — still **not** available in Unity 6 or initial Unity 7 (C# 14), and importantly **does not include a `?` early-return operator**.

---

### Theme (i): Early-Return Ergonomics (The `?` Problem in C#)

**Other languages:** Rust `?` (+ `From` widening) & `let ... else`; Swift `try` & `guard let`; Kotlin Arrow `either { x.bind() }`; F# `result { let! x = ... }`; Zig `try`; TS `safeTry` / `Effect.gen` (`yield*`).

**What C# 9 (Unity 6) vs. C# 14 (Unity 7) can actually express:**

| Mechanism | C# 9 (Unity 6) | C# 14 (Unity 7) | Zero-Alloc Happy Path? | Works with `UniTask` / `Awaitable`? | Error Widening (`E1` → `E2`)? | Verdict for NOPE 2.0 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **1. Dual-out guard:** `if (!r.TryGetValue(out var v, out var e)) return e;` (+ implicit `E → Result<T, E>`) | **Yes** (works everywhere; needs 2-out overload — NOPE 1.x only has 1-out `TryGetValue(out v)`!) | **Yes** (+ C# 14 `extension` blocks make syntax cleaner; still same 1-line idiom) | **Yes (0 B)** | **Yes** — works identically after `await` inside `async UniTask<Result<T, E>>`! | Explicit (`return Map(e)`) or implicit user-defined conversion on `E2` | **Primary recommended idiom** (Swift `guard let` / Go explicit style, 0 GC, AOT-safe, readable debugger stepping) |
| **2. Custom `[AsyncMethodBuilder]` `await` on `Result<T>`** (e.g., [arkleseizure.net: Abusing await with a result type](https://www.arkleseizure.net/awaitable-results), Zenn ["C#のasync/awaitで手続きを巻き戻す"](https://zenn.dev/aakei/articles/async-playback), accessed 2026-12-08) | **1-arity `Result<T>` only** (type-level attr from C# 7); **blocked on 2-arity `Result<T, E>`** by C# compiler's 1-type-parameter arity cap ([`dotnet/csharplang#3723`](https://github.com/dotnet/csharplang/issues/3723), [`#3403`](https://github.com/dotnet/csharplang/discussions/3403), accessed 2026-12-08) | Same **1-arity cap** remains; method-level `[AsyncMethodBuilder]` (C# 10, [spec](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/attributes#2355-the-asyncmethodbuilder-attribute), accessed 2026-12-08) still doesn't lift arity | Struct state machine in Release, but **boxes on async suspension** or adds state-machine codegen bloat under IL2CPP | **Clashes** with `async UniTask<Result<T>>` (can't be both `async UniTask` and `async Result` in one method!) | Only if error type is fixed/erased (`Error` struct) | **Do NOT make primary**; at most an opt-in experimental package for sync 1-arity `Result<T>`, never core (hijacks `await`, breaks async composition, bloats IL2CPP) |
| **3. LINQ query syntax:** `from a in Step1() from b in Step2(a) select a + b` | **Yes** (via `Select` + `SelectMany`) | **Yes** | **No** — compiler generates anonymous display classes & delegates for every multi-`from` capture | Poor (`await` inside query clauses is awkward; requires async `SelectMany` overloads) | No (same `E` required unless manual `MapError`) | **Optional secondary sugar** (familiar to C# FP fans, unacceptable for hot Unity frames due to closure allocs) |
| **4. Fluent `Bind` / `Map` chains** | **Yes** (NOPE 1.x core) | **Yes** (+ `static` lambdas from C# 9 + state-passing overloads `Bind(state, static (v, s) => ...)` to avoid closures) | **Only with `static` lambdas + explicit `TState`**; capturing locals allocates a closure object | Yes (causes combinator matrix explosion across `UniTask` + `Awaitable`) | Explicit `.MapError(...)` | **Keep slim core combinators** (`Map`, `Bind`, `MapError`, `Tap`, `Ensure`, `Match`) + `TState` zero-alloc overloads, *not* a 200-overload sync×async matrix |
| **5. Roslyn Source Generators / C# 12 Interceptors** ([Roslyn Interceptors doc](https://github.com/dotnet/roslyn/blob/main/docs/features/interceptors.md), Zenn ["【Unity】Source Generator の使いみち"](https://zenn.dev/ruccho/articles/05e08bd6ec10af), accessed 2026-12-08) | Source Generators **Yes** (Roslyn 4.3+ in Unity 6); Interceptors **No** | Source Generators **Yes**; Interceptors experimental/preview, **call-site swap only** | Yes for generated code | Depends on DSL | Custom | **Cannot implement `?`:** Interceptors can only redirect a method call to another method — they **cannot** inject `return` control flow into the caller's body! Full SG rewriting requires non-idiomatic `partial` methods |
| **6. C# 14 `extension` members / C# 15 Unions** ([`csharp-14.0/extensions.md`](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-14.0/extensions.md), [`csharp-15.0/unions.md`](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-15.0/unions.md), accessed 2026-12-08) | **No** | C# 14: **`extension` blocks** (extension properties/operators on `Result<T, E>`). C# 15 Unions: **Not in C# 14** | Yes | Yes | Exhaustive `switch` in C# 15, **no `?` operator** | Design NOPE 2.0 `Result` to be **union-ready** (clean `IsSuccess`, `TryGetValue`, `Deconstruct` / pattern-matching friendliness) without depending on C# 15 |

**Key insight for Theme (i):** Unlike Rust/Zig/F#/Swift, neither C# 9 nor C# 14 has expression-level early return. Go's 7-year history (`go.dev/blog/error-syntax`) shows that explicit guard returns (`if (!r.TryGetValue(out var v, out var e)) return e;`) are battle-tested, debugger-friendly, and 0-allocation — and unlike Go's `(T, error)`, NOPE's `Result<T, E>` prevents accessing `v` when `TryGetValue` returns `false` (paired with `[MaybeNullWhen(false)]` / `[NotNullWhen(true)]`!). Notice also that NOPE 1.x (`ResultExtensions.TryGet.cs`) currently lacks the 2-out `TryGetValue(out T value, out E error)` overload — adding it (plus implicit `E` → `Result<T, E>` conversion and `TryGetValue` on `Result<T>`!) is an immediate high-impact win in both C# 9 and C# 14.

---

### Theme (ii): Error Context and Tracing

**Other languages:**
- Rust `thiserror` (`#[source]` causal chain) + `anyhow` (`.context()` / `.with_context()` lazy breadcrumbs + `Backtrace`) + `color-eyre` (`SpanTrace`).
- Zig **Error Return Traces** (zero-heap-alloc propagation trace via hidden pointer + `@returnAddress()`).
- Go `fmt.Errorf("...: %w", err)` + `errors.Is` / `errors.As`.
- Effect-TS lossless **`Cause`** tree + OpenTelemetry-style spans.

**What C# 9 (Unity 6) vs. C# 14 (Unity 7) can express:**

1. **Compile-time zero-cost callsite metadata (works in BOTH C# 9 and C# 14):**
   - `[CallerFilePath]`, `[CallerLineNumber]`, `[CallerMemberName]` ([Microsoft Learn: Caller Information](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/attributes/caller-information), accessed 2026-12-08) are built into `.NET Standard 2.1` / C# 5+ and bake literal strings/ints at compile time — **zero reflection, zero stack-walk, zero allocation**.
   - **`[CallerArgumentExpression]` (C# 10 feature, polyfillable in Unity 6!):** Officially [C# 10 (`23.5.6.5`)](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/attributes#23565-the-callerargumentexpression-attribute) (accessed 2026-12-08), but because Unity 6 runs a modern Roslyn compiler, defining an `internal sealed class CallerArgumentExpressionAttribute` polyfill under `namespace System.Runtime.CompilerServices` works in Unity 6 for `Ensure(cond, ...)` diagnostics — documented in Japanese Zenn ["UnityでなぜC# 10以降を使うライブラリが動くのか"](https://zenn.dev/s4k1/articles/ba87c0ff3c1d47) (accessed 2026-12-08) (guard polyfill with `#if !NETCOREAPP3_0_OR_GREATER` so it compiles cleanly on Unity 7 / .NET 10 without collision!).
2. **Lightweight stackless `Error` struct + opt-in failure-path context chains:**
   - **Happy path = 0 bytes allocated** (just `readonly struct Result<T, E>`).
   - **Failure path (tiered):**
     - *Leaf `Error` struct*: compact value holding `(string Code, string Message, ErrorKind Kind, ...)` + optional compile-time `(file, line, member)` in `#if DEBUG || NOPE_ERROR_TRACE` (zero allocation!).
     - *Wrapped context (`.WithContext("loading save slot 2")` — `anyhow` / Go `%w` style)*: allocates a small immutable inner/linked `Error` node (or pooled context record) **only when an error actually occurs and context is explicitly attached**, supporting Go-style `HasCode(...)` / `FindInner<T>()` traversal (`errors.Is` / `errors.As` analogue) without capturing a heavy `System.Diagnostics.StackTrace` unless explicitly requested in debug builds!
   - **C# 14 upgrade:** C# 14's `ReadOnlySpan<char>` / interpolated string handlers (`DefaultInterpolatedStringHandler` on .NET 10) let `.WithContext($"loading slot {id}")` skip string formatting completely on the `IsSuccess` branch — matching Rust's `.with_context(|| format!(...))` with *even cleaner* syntax! (In C# 9, offer a `Func<string>` or `TState` overload for lazy formatting.)

---

### Theme (iii): Must-Use Enforcement

**Other languages:**
- **Rust:** `#[must_use]` on `Result<T, E>` (and `Option` combinators) → built-in `unused_must_use` compiler lint.
- **Swift:** **Default must-use** for all non-`Void` functions (`SE-0047`), opt-out via `@discardableResult`.
- **Go:** Compiler allows ignoring errors → requires third-party `errcheck` linter.
- **TypeScript:** Compiler allows ignoring `Result` → requires `eslint-plugin-neverthrow` (`must-use-result`).

**What C# 9 (Unity 6) vs. C# 14 (Unity 7) can express:**
- **Neither C# 9 nor C# 14 has a built-in `#[must_use]` language attribute.**
- **Why built-in `IDE0058` is NOT enough:** [.NET `IDE0058` ("Remove unnecessary expression value")](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0058) (accessed 2026-12-08) triggers on *every* unused non-`void` expression (`List.Remove`, `StringBuilder.Append`, `HashSet.Add`, Unity fluent builders), making it far too noisy to enable as a warning across a Unity project — so almost nobody turns it on.
- **The exact solution for NOPE 2.0 (works identically in Unity 6 C# 9 AND Unity 7 C# 14): UPM-bundled Roslyn Analyzer!**
  - Unity natively supports Roslyn analyzers packaged inside UPM packages by placing a `netstandard2.0` analyzer `.dll` in the package with all platforms unchecked and the **`RoslynAnalyzer`** asset label applied ([Unity 6000.0 Manual: Code analysis and source generation](https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/roslyn-analyzers), accessed 2026-12-08).
  - Diagnostics surface directly in Unity Console, `csc` builds, Visual Studio, and JetBrains Rider!
  - **Recommended analyzer ruleset inspired by Rust + Elm + Kotlin:**
    - **`NOPE001` (Warning / configurable Error):** Unused `Result<T, E>`, `Result<T>`, `Result`, `UniTask<Result<...>>`, `Awaitable<Result<...>>`, or `ValueTask<Result<...>>` expression statement — silenced explicitly with `_ = expr;` (matching Rust `let _ =` and Swift `_ =`).
    - **`NOPE002`:** Accessing `.Value` / `.Error` without a preceding `IsSuccess` / `IsFailure` guard (nudging users toward `TryGetValue` or `Match`).
    - **`NOPE003`:** Calling `.Of` / exception-catching wrappers or custom `catch (Exception)` inside `async` methods without rethrowing `OperationCanceledException` (preventing Kotlin's `runCatching` bug in user code too!).
    - **Elm-style messaging + CodeFix:** Clear one-line diagnostic with quick-fix actions (`Use TryGetValue`, `Discard explicitly with _ =`).

---

### Theme (iv): Validation That Accumulates Errors

**Other languages:**
- **Haskell:** `Data.Validation` (`Applicative` + `Semigroup`, provably not a `Monad`) + GHC `ApplicativeDo`.
- **F#:** `FsToolkit.ErrorHandling` `validation { let! a = ... and! b = ... }` (`FS-1063` `MergeSources`) — deliberately kept separate from fail-fast `result {}`.
- **Kotlin (Arrow):** `zipOrAccumulate` & `mapOrAccumulate` accumulating into `NonEmptyList<E>` inside the same `either {}` block.
- **Rust:** [`itertools::Itertools::partition_result`](https://docs.rs/itertools/latest/itertools/trait.Itertools.html) (splitting iterators of `Result` into `(Vec<T>, Vec<E>)`, accessed 2026-12-08) and declarative struct validation via [`validator`](https://crates.io/crates/validator) (accessed 2026-12-08) / `garde`.
- **Go / TS:** Go 1.20 `errors.Join`; `neverthrow` `Result.combineWithAllErrors`.

**What C# 9 (Unity 6) vs. C# 14 (Unity 7) can express:**

| Design Option | C# 9 (Unity 6) | C# 14 (Unity 7) | Allocation on All-Valid Path | Allocation on Invalid Path | Ergonomics & Fit |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **1. `Result.Combine` / `Validate` returning `Result<(T1, T2, ...), ErrorList<E>>`** (Arity 2..8 overloads) | **Yes** | **Yes** | **0 bytes** (`ErrorList<E>` is a `readonly struct` with `null` backing when valid!) | 1 small list/array only when ≥1 failure (or 0 B for single error stored inline in struct!) | Direct C# analogue of Arrow's `zipOrAccumulate` and F#'s `validation { let! ... and! ... }` |
| **2. Inline-1 + overflow `ErrorList<E>` struct** (`readonly struct ErrorList<E>` holding `_first: E` + `_rest: E[]?` / `List<E>?`) | **Yes** | **Yes** (+ `ReadOnlySpan<E>` view / `CollectionBuilder` from C# 12!) | **0 bytes** | **0 bytes for 1 error**, 1 small allocation only when ≥2 errors accumulate | Ideal Unity sweet spot: common 0-error and 1-error cases are completely GC-free |
| **3. Ref-struct / `Span<E>` accumulator (`ref struct ValidationScope<E>`)** | **Yes** (`stackalloc` for unmanaged `E` only; `ArrayPool<E>` for managed `E`) | **Much better!** C# 14 **first-class `Span<T>` / `ReadOnlySpan<T>`** conversions, `params ReadOnlySpan<T>` (C# 13), and `ref struct` implementing interfaces / generics (`allows ref struct`, C# 13) | **0 bytes** | **0 bytes** (caller-supplied `Span<E>` or pooled buffer, `using`-disposed) | Great for hot gameplay/physics validation loops in Unity 7; cannot cross `await` boundaries (`ref struct` rule) |
| **4. Collection `ValidateAll` / `PartitionResults`** (Arrow `mapOrAccumulate` / Rust `partition_result`) | **Yes** (extension on `ReadOnlySpan<T>` / `IReadOnlyList<T>`, writing into caller-provided `List<T>` / `List<E>`) | **Yes** (+ C# 14 `extension` receiver directly on `ReadOnlySpan<T>`) | **0 bytes** (with caller buffer) | Reuses caller buffer / 1 list | Cleanly covers batch asset/config/inventory validation without LINQ allocations |

**Key insight for Theme (iv):** Don't force a separate monad-transformer hierarchy (`Validation<E, T>` duplicating every combinator of `Result<T, E>`). Instead, follow **Arrow's + FsToolkit v5's converged lesson**:
- Keep `Result<T, E>` strictly **fail-fast** (`TryGetValue`, `Bind`, `Map`).
- Provide explicit **applicative accumulation entrypoints** (`Result.Validate(r1, r2, ...)` / `ValidationBuilder` / `PartitionResults`) returning `Result<TCombined, ErrorList<E>>` (where `ErrorList<E>` is a `readonly struct` storing 1 error inline with zero allocation, overflowing only at 2+ errors — or writing into a caller-supplied `Span<E>` / `List<E>`).

---

## 9. Consolidated Design Recommendations for NOPE 2.0 (From Workstream B2)

1. **Adopt Effect-TS's 3-way ontology + Wlaschin's boundaries verbatim:**
   - **Expected domain failures** → `Result<T, E>` / `Result<T>` values.
   - **Bugs & invariant violations** → uncaught exceptions (never wrap `NullReferenceException` / `ArgumentException` into `Result`).
   - **Cooperative cancellation** → `OperationCanceledException` on `UniTask` / `Awaitable`, **never** swallowed into `Result.Failure` (permanently fixing #59 and avoiding both Kotlin `runCatching`'s bug and Swift 6 typed-throws' `CancellationError` clash).
2. **Make `if (!r.TryGetValue(out var v, out var e)) return e;` the flagship early-return pattern:**
   - Add 2-out `TryGetValue(out T value, out E error)` (missing in NOPE 1.x!) + implicit `E → Result<T, E>` conversion + `[NotNullWhen(true)]`/`[MaybeNullWhen(false)]`.
   - Reject `[AsyncMethodBuilder]` hacks for core `Result<T, E>` (blocked by `csharplang#3723` 1-arity cap, clashes with `UniTask`/`Awaitable`, hurts IL2CPP).
3. **Embrace Rust's library/app split with a lightweight stackless `Error` + opt-in context:**
   - Support both generic `Result<T, E>` (typed domain enums, `thiserror` style) and a default structured `Error` (`Result<T>`, `anyhow`-ergonomics without reflection/stack-walk).
   - Attach `[CallerFilePath]`/`[CallerLineNumber]`/`[CallerMemberName]` (and polyfilled `[CallerArgumentExpression]` for `Ensure`) at compile time; allocate context chains (`.WithContext(...)`) strictly on the failure path.
4. **Ship a UPM-bundled Roslyn Analyzer (`RoslynAnalyzer` label) from day one:**
   - `NOPE001` must-use enforcement on `Result` / `UniTask<Result>` / `Awaitable<Result>` (Rust `#[must_use]` / Swift `SE-0047` / `eslint-plugin-neverthrow` parity), with Elm-inspired actionable diagnostics and `_ =` opt-out.
   - `NOPE003` warning when catching `Exception` without rethrowing `OperationCanceledException`.
5. **Provide explicit, zero-alloc-on-valid applicative validation (`Result.Validate` / `ErrorList<E>`):**
   - Respect Haskell's `Monad` vs. `Applicative` divide and `FsToolkit.ErrorHandling` v5's lesson: keep `Bind` fail-fast and make accumulation explicit, zero-alloc for 0 or 1 error, and ready for C# 14 `ReadOnlySpan<T>` + `extension` blocks in Unity 7.
