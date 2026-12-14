# Async with UniTask

An async pipeline with UniTask, in `ProfileExamples.cs`, written to stay cheap:

- **The fast path:** the synchronous steps (`Ensure`, `Map`) take synchronous callbacks on the task. When the task
  before them has already succeeded, they run at once without an await, and the pipeline allocates nothing.
  `ProfileService.LoadAsync` returns such a task for a cached profile.
- **A `CancellationToken` through the state:**
  `.Bind((service, ct), static (player, s) => s.service.LoadAsync(player.LeaderId, s.ct))`. The service and the token
  go in as one tuple, so the lambda captures nothing.
- **A cancellation stays a cancellation:** `Result.Of` turns every exception into a failure, including
  `OperationCanceledException`. `ProfileService.LoadAsync` passes `CatchPolicy.PropagateCancellation`, so a canceled
  download cancels the task instead, and the error handler does not run for it. Destroying the object then cancels the
  pipeline instead of producing a failure.

To run it, add `AsyncSample` to a GameObject and enter Play Mode. The first lookup downloads two profiles, with a
simulated delay. The second lookup finds both in the cache and finishes in the frame it started.

## What it needs

- UniTask, and the scripting define `NOPE_UNITASK` (*Project Settings > Player > Scripting Define Symbols*), as for
  NOPE's own UniTask operators.
- The state-passing overloads of async pipelines, new in NOPE 1.8.0, and `CatchPolicy`, new in the release after it.
  Import the sample from the NOPE version you use.

The assembly definition compiles only when `NOPE_UNITASK` is set and NOPE is installed (*Define Constraints*;
`NOPE_INSTALLED` comes from *Version Defines* and accepts any version). Without them, the sample compiles to nothing
and gives no error.
