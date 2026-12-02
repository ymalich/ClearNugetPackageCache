using Xunit;

// The tests change Console, environment variables and Program._hadErrors,
// so they must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
