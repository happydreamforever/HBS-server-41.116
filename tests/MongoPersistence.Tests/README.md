# MongoDB persistence integration checks

This executable compiles the production server sources into a .NET Core 3.1 test host and calls the actual persistence, credentials, outpost, alliance and coop replay classes. It does not start the game TCP listener. The fixture and production application use the same target framework; major-version runtime roll-forward is disabled.

Run from the repository root:

```bash
python3 tests/MongoPersistence.Tests/run.py \
  --dotnet /path/to/dotnet31/dotnet \
  --packages /tmp/coop-nuget
```

Prerequisites are Python 3.6 or newer, .NET Core SDK 3.1.426 with its 3.1 runtime and `mongod` on `PATH` (or pass `--mongod /path/to/mongod`). See [the runtime build guide](../../docs/BUILD_NETCORE31.md) for native runtime dependencies. The first restore needs the referenced packages available in the NuGet cache or online, including the build-only compiler toolset selected by `Directory.Build.props`. Use `--no-build` only when the production sources have not changed since the preceding build. The runner defaults to `dotnet` on `PATH`; `--dotnet` can select a specific installation.

The runner creates its own MongoDB process bound to `127.0.0.1` on an available port, a unique `hbs_test_*` database, a private data directory and an isolated working directory. It stops only that known child process. It does not read the server's connection configuration or connect to its configured database. The write stage refuses nonempty test databases.

The checks exercise:

- Pool/deadline URI precedence, acknowledged counter-floor reuse, and command-count regressions: twenty player saves use twenty commands; a cursor returns all thousand benchmark avatars while the leaderboard returns their correctly ordered top 100, both with bounded query counts.
- Projected old-image chunk cleanup for paired/component writes, account snapshot hydration, autosave failure isolation, stale/logout snapshot rejection, indexed reconnect lookup, and the compound recent-activity index. These use an isolated persistence fixture, not a full map/gameplay simulation or a production-capacity load test.
- BSON objects, arrays, scalar roots, Unicode and exact signed 64-bit integers; immutable asset seeds and Mongo overrides.
- Atomic avatar/home pairs, concurrent reads and writes, first creation without overwriting existing data, component updates and rejection of corrupt or incomplete existing players.
- Shared atomic game/web player IDs, concurrent case-insensitive registration, password and token checks, explicit stable credential IDs and protection of current credentials against an older import.
- Fresh-database player IDs respect the reserved system range. Sparse PvP opponents created during a running process are discovered from current Mongo records and replacements survive restart.
- New registrations can recover a pending initial save; completed or imported accounts with missing player data are rejected without creating a replacement island.
- A Trader purchase resolved from the actual offers/resources CSVs persists its resource cost and counter with the paired home; purchase/crate database failures propagate rather than returning success.
- Actual outpost capture, customized layouts, alliance creation/join and completed coop replay persistence with offline replay notifications.
- Activity index initialization, synchronous and asynchronous acknowledged event writes, concurrent unique event IDs, preserved embedded replay IDs and rejection of duplicate event replacements.
- Mongo admin chat history, its latest fifty messages in display order, retained older messages and fresh-process readback.
- A root JSON array exceeding 16 MiB, chunk readback and obsolete chunk cleanup.
- Explicit read-only legacy JSON and old Mongo mirror imports: complete paired players, template homes, malformed records, orphan homes, idempotency and preservation of preexisting Mongo data.
- Fresh-process readback of the acknowledged player, credentials, counters, domain records and large blob.
- Database loss after successful initialization: state/auth/ID/replay writes fail explicitly, mutable domain caches are invalidated after a failed commit, and an uncommitted replay is retained.
- Unavailable Mongo at cold startup: the actual server entry point returns failure before opening its configured game port; state and activity initialization remain failed.
- Read-only stale local `Saves` fixtures remain unchanged and are never used as a runtime fallback. Source migration fixtures are also read-only and fingerprinted. On a root account, Unix permission bits cannot enforce read-only access; content fingerprints still detect changes.

Each run keeps `result.json`, stage logs, build/restore logs and the disposable Mongo data under the ignored `artifacts/<timestamp>/` directory. A failure exits nonzero and prints the relevant log tail.

For an existing **disposable loopback** Mongo instance, set both variables before running:

```bash
export HBS_TEST_MONGO_URI='mongodb://127.0.0.1:PORT/?serverSelectionTimeoutMS=600&connectTimeoutMS=300&socketTimeoutMS=1000&retryWrites=false'
export HBS_TEST_MONGO_DATABASE="hbs_test_manual_$(date +%s)"
python3 tests/MongoPersistence.Tests/run.py
```

Non-loopback endpoints and database names without the `hbs_test_` prefix are refused. With an external instance the runner executes write/read checks and explicitly skips the outage phases, because it never stops a Mongo process it did not create. Remove these variables to run all four phases. The test database is disposable; retained data can be removed manually after examining the results.

These are storage and domain integration checks. They do not measure game socket capacity, a Mongo replica set failover, production deployment security, or simultaneous operation of several complete game-server processes.
