using NUnit.Framework;

// Several fixtures change process-wide state: CFE's Result.Configuration.DefaultConfigureAwait, the current culture,
// the current SynchronizationContext, and the experiment's Session.World. No test of this assembly runs in parallel.
[assembly: Parallelizable(ParallelScope.None)]
