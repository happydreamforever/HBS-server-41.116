using Xunit;

// PublishedMapManager, CSVManager, PlayerMapState, and the HBS protocol encoder
// hold process-wide state. Keeping this assembly serial also makes it safe for
// future redirected-console and working-directory regression tests.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
