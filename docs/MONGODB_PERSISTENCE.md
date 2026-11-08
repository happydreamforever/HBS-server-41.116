# MongoDB persistence and migration

Branch `feat/mongodb-only-persistence`, created from `main` at `e2b37d2`, makes
MongoDB the authoritative store for accounts and mutable game state. Normal
game requests do not recover players from local JSON saves or switch to MySQL
or Redis when MongoDB fails.

Main now uses **.NET Core 3.1** (`netcoreapp3.1`), including the MongoDB
persistence changes described here. Use [BUILD_NETCORE31.md](BUILD_NETCORE31.md)
for the SDK, VS2019 compiler and deployment requirements.

## Configuration and startup

Set the destination MongoDB connection in `Config/server.properties`:

```properties
MongoConnectionString=mongodb://127.0.0.1:27017/?serverSelectionTimeoutMS=10000
MongoDatabaseName=ubsdb
```

Use the connection URI appropriate to the deployment, including authentication
and replica-set options where applicable. The same configured database serves
game state, web authentication, counters and activity logs. A legacy constructor
parameter named `databaseName` or `connectionString` does not select a second
authority. `CacheServer`, Redis settings and the historical `Save` enum no
longer choose a persistence backend.

Startup pings MongoDB and creates the required indexes before accepting game
traffic. An unavailable database or invalid initialization fails startup with
a nonzero exit. The client uses primary reads and majority write concern.

Run **one HBS server process per game database**. Domain objects are cached in
memory and protected by process-local locks. Atomic MongoDB writes and numeric
counters do not synchronize these object caches between several HBS processes.
Restart the server after an offline import or manual database repair; there is
no live change-stream cache invalidation.

Build and publish the Core 3.1 server from the repository:

```powershell
dotnet restore HBS.csproj
dotnet publish HBS.csproj -c Release --self-contained false -p:UseAppHost=false -o bin/Release/netcoreapp3.1/publish
Set-Location .\bin\Release\netcoreapp3.1\publish
# Configure MongoDB in this directory's Config/server.properties first.
dotnet HBS.dll
```

The build preserves an existing output `Config/server.properties`; update that
deployment copy as well as the source defaults when changing the MongoDB
destination. Existing saves need the import steps below before normal startup.

## Stored data

`UCS.Database/GameStateStore.cs` centralizes durable game-state access. Existing
path-shaped names are logical MongoDB keys, not files the server writes.

| Collection | Purpose |
| --- | --- |
| `Players` | One player record containing the avatar and home components, numeric player ID, revision and timestamps. |
| `Users` | Web credentials, password hashes, game tokens and stable numeric player IDs. |
| `GameState` | Mutable domain records addressed by normalized logical keys. |
| `GameStateChunks` | Immutable payload chunks for large state values. |
| `Counters` | Shared atomic numeric allocators for players, activity entries, alliances and wars. |
| `ActivityLogs` | Acknowledged activity/battle-log entries. `ActivityStreams` and `ActivityMeta` remain part of the activity subsystem. |
| `AdminChatMessages` | Admin-notifier chat messages and their recent-history query; messages commit before broadcast. |

The old `PlayerSaveMysqlMirror`, `PlayerSaveRepository`, `MongoPlayer` and
related compatibility names route to the same MongoDB player store. Their
names do not imply SQL mirroring or a second copy of authoritative player data.

An avatar and its home are written together through `WritePlayer`. A login
loads both from the same player-document read. Component updates preserve the
other component; initial account creation uses set-on-insert semantics and
cannot replace an existing player with a default island.

Representative `GameState` keys include:

```text
Config/alliances.json
Config/member_stats.json
Config/missions_data.json
Config/active_missions.json
Config/npc_base_generation.json
Config/combat_state.json
Config/war_state.json
Config/alliance_stream.json
Saves/pvp_targets.json
Saves/coop_replays.json
Saves/outpost_ownership.json
Saves/outpost/<playerId>_<levelId>.json
Saves/hammerman/<recording>.json
Gamefiles/starting_home.json
Gamefiles/level/save/base1.json ... base5.json
```

`Saves/pp/<id>.json` and `Saves/level/<id>.json` map to components of the
`Players` record. Opponent selection and player enumeration query MongoDB,
including accounts created since startup, instead of enumerating `Saves/pp`.
New game and web accounts share one atomic player counter. Its minimum is
99,999, preserving IDs below 100,000 for the server's system-shell range;
existing higher player IDs are reserved before new allocation.

Small values retain their JSON object/array/scalar shape in BSON. Large values
use chunks and an atomically replaced metadata reference. Both serialized BSON
size and JSON size are checked before inline storage, accounting for BSON array
overhead. Chunk reads validate sequence, length and SHA-256 and retry when a
concurrent replacement makes an old revision unavailable. This avoids a single
16 MiB BSON document containing an entire replay/alliance registry.

Keep player records, state metadata and their chunk collection together in
consistent backups. Old chunks are cleaned up after a new revision commits;
an interrupted operation can leave unreferenced chunks, so a future cleanup
tool must check references rather than delete chunks simply because they are
old. A referenced chunk is part of the durable state.

## What remains on disk

The application still reads deployment configuration, CSV tables and immutable
level/replay inputs. Operational text logs remain files. These are distinct
from player and domain persistence.

`ReadAssetOrState` first checks MongoDB and permits an immutable initial input
from `Config/` or `Gamefiles/` only when the corresponding MongoDB override is
absent. It does not provide a local `Saves/` fallback. A database read error
propagates; it is not treated as an absent override.

After migration, keeping old JSON saves beside the server does not make them
current. Editing or restoring those files does not update live players. Use
the explicit import procedure or an intentional MongoDB administration path.

## Explicit migration

Stop the old server and other writers, retain a backup of their actual data,
and configure the destination MongoDB connection before importing. Run the
commands from the built server directory containing `Config/server.properties`.
The legacy root argument is the old deployment directory containing `Saves/`,
`Config/` and `Gamefiles/`, not necessarily its Git checkout.

For the current framework-dependent Core 3.1 deployment on Windows:

```powershell
Set-Location 'D:\HBS'
dotnet HBS.dll --import-json-to-mongo 'D:\Backups\old-HBS'
dotnet HBS.dll --import-users-to-mongo 'D:\Backups\users-export.json'
```

With a Core 3.1 runtime on Linux, use the same arguments:

```bash
cd /path/to/built-server
dotnet HBS.dll --import-json-to-mongo /path/to/old-HBS
dotnet HBS.dll --import-users-to-mongo /path/to/users-export.json
```

Use the launcher appropriate to the built artifact. Import mode initializes
MongoDB, performs the requested operation, prints its report and exits without
starting the game listener.

### JSON player and domain data

`--import-json-to-mongo` reads legacy files without modifying them:

- Paired `Saves/pp/<id>.json` and `Saves/level/<id>.json` become one player
  document. Missing `PlayerID` is filled from the positive filename ID;
  conflicting IDs are rejected.
- If an avatar has no home file, the explicit importer uses the old deployment's
  starting-home template, or the configured immutable starting-home input.
  Inspect missing homes before importing; this initializes a template and
  cannot recover a lost customized island.
- A home with no matching avatar is reported instead of creating a partial
  player. Malformed input is reported.
- Other JSON documents below `Saves/`, the mutable configuration keys listed
  above, the customized starting home and five saved admin bases are imported
  as state records.
- Existing MongoDB records are skipped; rerunning an older import does not
  replace their newer acknowledged state.

The JSON report contains `playersImported`, `stateDocumentsImported`,
`existingRecordsSkipped`, `failed` and `errors`. A report with errors returns
exit 1; inspect it before starting users on the destination database. Import
is incremental rather than one transaction: earlier successful records remain
committed when a later record fails, and a corrected rerun skips those records.

### Credentials

Player saves alone do not contain the web password database. Export existing
credential records explicitly from their old authority. The users import
expects a JSON array such as:

```json
[
  {
    "id": 100026,
    "username": "kkk",
    "password_hash": "<original supported password hash>",
    "pass_token": "<original game token>"
  }
]
```

Optional `created_at` and `last_login_at` dates are accepted. Preserve numeric
IDs so credentials still identify the correct player islands. The importer
rejects duplicate usernames/IDs and conflicting existing identity mappings.
Existing complete numeric MongoDB credentials are preserved, including their
current hashes and tokens. An explicit ID mapping can upgrade an older
ObjectId-only Mongo credential row. The runtime never queries the old SQL
credential database as a fallback.

Import player data before allowing imported accounts to log in. Existing or
imported credentials without a complete player record return HTTP 503; login
cannot create a blank island that would cause a later save import to be skipped.
Only new registrations receive `PlayerProvisioningPending=true`. This flag
permits retrying a failed first save, and is cleared after the complete pair
is validated. It is never enabled by the credential importer.

No migration command automatically reads SQL tables. If the newest player
avatar/home exists only in an old SQL `player_saves` table, export it into
validated paired migration inputs first; importing an older JSON backup cannot
recover newer SQL-only data. The credential-array command handles password
records, not arbitrary SQL player or message tables.

### Older admin-chat history

The admin notifier now stores and reads `AdminChatMessages` in MongoDB. It no
longer opens the old SQL `admin_chat_messages` table. Existing SQL chat history
is not copied automatically by any of the commands above.

To preserve that history, export it separately and deliberately map
`player_id`, `player_name`, `message`, and `created_at` into MongoDB
`PlayerId`, `PlayerName`, `Message`, and a BSON date `CreatedAtUtc`, with a
unique `_id` for each message. Resolve the original SQL timestamp timezone
before conversion. This requires a separate reviewed migration; the users
import command does not import admin messages.

### Earlier Mongo mirrors

If an older experimental build used `PlayerSaves` with `PlayerId`, `AvatarJson`
and `HomeJson`, import it explicitly:

```powershell
.\HBS.exe --import-legacy-mongo
```

The command reads that collection in the configured database and creates
missing canonical player records. It skips existing authoritative records and
reports malformed entries. Runtime login does not choose between old mirror
collections and the current store.

After import, inspect representative accounts and domain records, then start
the new server. Keep the legacy backup until manual client checks complete.

## Failure behavior and durability boundaries

Missing records and failed reads are distinct. Invalid/incomplete existing
players fail rather than resetting to starting resources or a default home.
Web authentication returns a server error for persistence failure instead of
claiming that a database outage means an incorrect password.

Domain load failures do not cache empty registries. Failed commits invalidate
the converted alliance, member-stat, PvP, outpost, mission, NPC-generation,
combat and war registry caches and propagate the error. Co-op replay
notifications are broadcast after the replay commits. Co-op reward credit and
ship removal share one atomic player update; a rejected persistence attempt
restores the in-memory reward snapshot.

Trader purchases use one acknowledged paired save; persistence failures reach
the caller instead of being logged and treated as success. Alliance/admin chat
and PvP tile replacements persist before broadcast. Hammerman action recordings
must commit before reward mutation and completion of the pending battle.

Failed logout saves remain in a process-local pending-save queue and are
retried. A replacement login first resolves pending/uncommitted in-memory
state instead of loading an older autosave. The queue is not a second durable
backend: if the process terminates before MongoDB acknowledges a save, that
uncommitted work can still be lost. Ordinary gameplay also retains its existing
explicit-save/autosave boundaries; this change does not make every command an
independent database transaction.

## Validation

The original persistence-branch validation completed **702 assertions** against MongoDB
8.0.32: 639 write-stage checks, 23 fresh-process read checks, 31 runtime-outage
checks and 9 cold-start-outage checks. It covers BSON round trips, atomic player
pairs, concurrent allocation/auth, initial-account provisioning, sparse PvP
IDs, outposts, alliances, replays, activity/admin chat, large chunked values,
explicit migrations and actual Trader purchases using the game CSV data.
Successful writes survived process restart. Trader purchase/crate failures
propagated during an outage, and the real server entry point returned failure
before opening its configured game port when MongoDB was absent. Read-only
stale local save fixtures remained unchanged. The `net48` Release build passed
with 13 warnings from existing dependency conflicts and unused code.

The retained test result is
`tests/MongoPersistence.Tests/artifacts/20261027-060520-4dde76cf/result.json`.
Artifacts are ignored by Git; rerunning the test runner creates a new result
directory.

That historical run used a .NET 8 test host. The current test host compiles
production sources for **netcoreapp3.1** and runs on the actual 3.1 runtime.
Use the current runner and prerequisites below to reproduce validation. These checks
do not establish game-listener capacity, replica-set failover behavior or
correctness with several complete HBS server processes sharing cached state.
See [the persistence test guide](../tests/MongoPersistence.Tests/README.md)
for prerequisites, isolated execution and retained result files.

During the Core 3.1 merge on 2026-11-08, the current suite passed **725
assertions** on SDK 3.1.426/runtime 3.1.32: 662 write, 23 fresh-process read,
31 runtime-outage and 9 cold-start-outage checks. The fixture distinguishes the
1,000-avatar storage scan from the production top-100 ranking limit and seeds
a deterministic untouched PvP target before testing retaliation preservation.
No production ranking or matchmaking behavior was changed for these checks.
Result: `tests/MongoPersistence.Tests/artifacts/20261108-194654-9bb45cee/result.json`
(local, ignored by Git). The runner owned its MongoDB process; deployment
databases and read-only legacy save fixtures were unchanged.
