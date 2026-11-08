# Task Force (Alliance) — server implementation

In Boom Beach the UI calls a clan a **"Task Force"**; the protocol and engine call it
an **Alliance**. This document describes the Task Force logic implemented in this
server (`HBS_src`), how the wire protocol was recovered, and the non-obvious bugs that
were fixed while validating it against the genuine ARM client.

## Design: the server owns the logic, the client owns the UI

Boom Beach is **server-authoritative**. The genuine client (`libg.so`) already contains
the *entire* Task Force feature — every screen, button, and the code to **send** request
messages and **parse/render** response messages. It decides nothing; it sends an intent
and renders whatever the server sends back.

So **all Task Force logic lives here on the server**, and the **client needs no changes**
(alliance handling is entirely native in `libg.so`; the `boom-sm-client-java` Java layer
is untouched). Each feature is: validate the request → mutate authoritative state →
persist → send the correct response(s) → notify other online members.

## How the wire formats were recovered

The message structures are not in smali (they're native). They were recovered from the
genuine ARM `libg.so` via Ghidra (`libg-original-reconstruction/analysis/decomp_full/`):
- Message / command IDs from each class's `getMessageType()` / `getCommandType()`.
- Field order/types from each `encode()`/`decode()` and the `get*` accessor offsets.

Primitive mapping (verified against the genuine decoders, byte for byte):
- **Int** = `AddInt` — 4-byte big-endian (`ByteStream` vtable read slot `+0x54`).
- **String** = `AddString` — `int32` length + UTF-8 (`-1` = null) (read slot `+0x48`).
- **Bool/Byte** = `AddBool` — 1 byte (read slot `+0x50`).
- **LogicLong** = **two `int32` (high, low) big-endian = 8 bytes** (read slot `+0x6c`).
  This was confirmed by decompiling the client's `writeLogicLong`/`readLogicLong`, which
  call `writeInt`/`readInt` **twice** — it is **NOT** an 8-byte long written twice
  (16 bytes). `AddLogicLong(d, v)` = `d.AddInt((int)(v>>32)); d.AddInt((int)v);`.
  Note: for any value `< 2^32` (all real ids), `AddLong(v)` produces the *same* bytes as
  `AddLogicLong(v)` because the high 4 bytes are zero — that is why some legacy code uses
  `AddLong` for alliance ids and still interops correctly.

The server's `Device.Process` also hex-dumps any **unhandled** message so new
client→server formats can be captured live.

## Client-side state: how the client's own avatar is updated

There are **two** distinct kinds of "where the client gets its truth":

1. **Display data** for a screen (the alliance profile, member list, search results) comes
   from the dedicated messages (`AllianceData`, `AllianceList`, …). Getting these right
   makes the *screens* render.
2. **The client's own `LogicClientAvatar`** (its `allianceId` / `allianceName` /
   `allianceBadge` / `allianceRole`) is what the UI uses to decide "am I in a force?",
   "show Join vs Leave/Edit", and "block joining because I'm already in one". This is
   **only mutated when a `LogicServerCommand` actually executes on the client.**

The reliable, proven path to execute a command on the client is
**`AvailableServerCommandMessage` (24111 = `0x5e2f`)**, whose wire body is
`Int commandType + <command body> + Bool forceExecute`. The client runs the body through
`LogicCommandManager::decodeCommand`, creates the matching command, and **executes** it
(this is the same mechanism `ChangeName` uses). The bare `Alliance*Ok` messages drive
their UI screens but do **not** reliably execute their embedded command, which is why
client-side avatar state (e.g. clearing the alliance on Leave) must be pushed via 24111.

Each command's `execute`/`applyTo` only takes effect when
`avatar.allianceId == command.allianceId` — so the avatar's id (sent in `OwnHomeData` and
set by the join command) must be correct.

### Alliance `LogicServerCommand`s (in `UCS.Packets.Commands.Server/`)

Command body layout = `LogicLong allianceId` + `<fields>` + `Int id (must be ≠ -1)` +
`Int executeSubTick` (the `Command` base writes the sub-tick). Types from `getCommandType()`:

| Command | Type | Body fields (after `LogicLong allianceId`) | Client effect (`avatar.allianceId == id`) |
|---|---|---|---|
| `JoinAllianceCommand` | 1 | `String name, Int badge, Bool isLeader` | sets avatar alliance id/name/badge/role |
| `LeaveAllianceCommand` | 2 | — | **clears** avatar alliance |
| `AllianceSettingsChangedCommand` | 4 | `Int badge` | updates avatar badge + refreshes screen |
| `ChangeAllianceRoleCommand` | 6 | `Int role` | updates avatar role |

## Message map (Boom Beach IDs)

| Feature | Client → Server | Server → Client | Status |
|---|---|---|---|
| Can-create gate | `CanCreateAllianceRequest` 14358 | `CanCreateAllianceResponse` | ✅ |
| Create | `CreateAlliance` 14301 | `AllianceData` 24301 + Join cmd (24111) | ✅ |
| Fetch data (any force) | `AskForAllianceData` 14302 | `AllianceData` 24301 / `AllianceDataFailed` 24328 | ✅ |
| Join (open) | `RequestJoinAlliance` 14317 | `AllianceJoinOk` 24303 + Join cmd, `AllianceMember` 24308 | ✅ |
| Request join (closed/invite) | `RequestJoinAlliance` 14317 | `AllianceJoinRequestOk` 24319 + join-request stream entry | ✅ |
| Respond to request | `RespondToAllianceJoinRequest` 14321 | (accept → join the requester) | ✅ |
| Leave | `LeaveAlliance` 14308 | `AllianceLeaveOk` 24305 + Leave cmd, `AllianceMemberRemoved` 24309 | ✅ |
| Kick | `KickAllianceMember` 14307 | `KickAllianceMemberOk` 24307 + Leave cmd (to kicked), `AllianceMemberRemoved` 24309 | ✅ |
| Change role | `ChangeAllianceMemberRole` 14306 | `ChangeAllianceMemberRoleOk` 24306 + Role cmd (to target) | ✅ |
| Change settings | `ChangeAllianceSettings` 14316 | `ChangeAllianceSettingsOk` 24313 + Settings cmd (to members) | ✅ |
| Search | `SearchAlliances` 14324 | `AllianceList` 24310 | ✅ |
| Joinable list | `AskForJoinableAlliancesList` 14303 | `JoinableAllianceList` 24304 | ✅ |
| Member stats | `AskForAllianceMemberStats` 14320 | `AllianceMemberStats` 24350 (real members; grid except cell (0,0) is 0) | ✅ |
| Ranking list | `AskForAllianceRankingList` 14401 | `AllianceRankingList` 24401 (empty placeholder) | ⚠️ stub |
| Invitations | `SendAllianceInvitation` 14322 / `JoinAllianceUsingInvitation` 14323 | `AllianceInvitationSentOk` 24322 / join | ⚠️ no delivery — and **the client cannot send 14322 from the task force screen at all**: `TID_INVITE_BUTTON` exists only in the friends-list popover, whose list comes from Facebook / Game Center (client RE: `docs/reverse-engineering/ALLIANCE_MEMBER_STATS_AND_INVITE_CLIENT_LOGIC_EXACT.md` §4) |
| Mail | `SendAllianceMail` 14330 | (logged) | ⚠️ no delivery |
| Scoped chat | `ChatToAllianceStream` 14315 | member-scoped stream broadcast | ✅ |

### Key wire layouts
- **CreateAlliance (14301):** `String name, String desc, Int badge, Int type, Int requiredScore, Bool chatFilter`
  — **note the order: `badge` is read before `type`** (badge at `+0x38`, type at `+0x3c`);
  getting this backwards produced garbage type values like `2496270`.
- **AskForAllianceData (14302):** `LogicLong allianceId` — this identifies **which** force's
  profile to return (sent when you tap any search/joinable entry), so the handler must serve
  the **requested** id, not the player's own.
- **Every id the client sends in this family is a `LogicLong` (8 bytes).** `JoinAlliance`
  (client `0x318b14`), `ChangeAllianceMemberRole` (`0x318164`), `KickAllianceMember` (`0x318f40`),
  `RequestJoinAlliance` (`0x319520`), `RespondToAllianceJoinRequest` (`0x3241bc`),
  `SendAllianceInvitation` (`0x3198f4`), `JoinAllianceUsingInvitation` (`0x318c2c`) and
  `AskForAllianceData` (`0x317bc8`) all begin with `writeLogicLong`. A `Reader.ReadInt32()` there
  returns the id's **high half** — 0 for every real id — and the action becomes a silent no-op
  with no error on either side. Read these with `AllianceCodec.ReadLogicLong(Reader)`.
- **AllianceMemberStats (24350)** = `Int count` + count×`AllianceMemberStatEntry` (the client
  ignores lists of 10001 or more)
  - **`AllianceMemberStatEntry`** = `LogicLong avatarId, String name, LogicLong homeId, 16×Int`.
    The 16 ints are a **4×4 grid read row-major** (index `row*4 + col`; the client's
    `setStat`/`getStat` address it as `entry + row*0x10 + col*4 + 0xc`, and the entry is `0x4c`
    bytes = 3 pointers + 16 ints). Both ids **must** be 8 bytes — see fix history #7.
  - **The grid's meaning** (row = the time dimension the screen is showing, taken from
    `[AllianceScreenMemberStats+0x4bc]`; col = the stat column, whose headers are static in the
    `alliance_member_stat_item` clip and cannot be set by the server — the client's `texts.csv`
    names them in this order):

    | | 0 | 1 | 2 | 3 |
    |---|---|---|---|---|
    | **header** | Intel collected | Attacks done | Attacks missed | Participation (%) |
    | **0** This Week | | | | |
    | **1** Last Week | | | | |
    | **2** Weekly Average | | | | |
    | **3** Grand Total | | | | |

  - **The values come from `Config/member_stats.json`** (test data — the server simulates no
    operations). `AllianceMemberStatsStore` reads that file per request, and any member of the
    force who has no entry gets a deterministic pseudo-history generated from the avatar id and
    written back into the file, so the screen is never blank and every number is editable by
    hand. The handler's log line names the source per member (`stats: kkk#100026 file`).
    **Where the real numbers would come from is specified in `MEMBER_STATS_REAL_LOGIC.md`**
    (per-member operation ledger → the 16 cells), including the proof that the client contains no
    stats calculation of its own and the client-side fields (`collectedIntel +0x34`,
    `coopAttackStatus +0x44`) that the same ledger must also fill.
- **The force type is the client's numbering:** 1 = Open, 2 = Invite only, 3 = Closed
  (`AllianceScreen::allianceTypeToText`, client `0x1b3914`). `allianceType 1` in
  `Config/alliances.json` is what the client draws as "Open", and it is the value
  `RequestJoinAllianceMessage` treats as "join immediately".
- **AllianceData (24301)** = **`AllianceFullEntry`** = `AllianceHeaderEntry` + `String desc` + 11×`Int` + `Bool chatFilter` + `Int memberCount` + N×`AllianceMemberEntry`
  - **`AllianceHeaderEntry`** = `LogicLong id, String name, Int badge, Int type, Int numMembers, Int score, Int(0), String code, Int maxMembers, Int(0), Int(0), Int listCount=0, Int listCount=0`
  - **`AllianceMemberEntry`** = `LogicLong avatarId, String name, String(""), Int role, Int level, Int score, Int(0), Int(0), Byte(0), Int(0), Int(0), Int(0), Bool hasSecondLong=0, Int(0), Int(0)`
  - All three encoders are **byte-verified** against the genuine `decode()` functions.
- **AllianceDataFailed (24328 = `0x5f08`):** `Int reason`
- **AllianceJoinOk (24303)** = embedded `LogicJoinAllianceCommand` = `LogicLong id, String name, Int badge, Byte isLeader, Int cmdId(≠-1), Int subTick`
- **AllianceLeaveOk (24305)** = embedded `LogicLeaveAllianceCommand` = `LogicLong id, Int cmdId(≠-1), Int subTick`
- **ChangeAllianceSettingsOk (24313)** = `AllianceFullEntry` (same as 24301)
- **ChangeRoleOk (24306) / KickOk (24307):** `LogicLong memberId, Int`
- **AllianceMemberRemoved (24309):** `LogicLong avatarId`
- **AllianceList (24310):** `String searchTerm, Int count, count×AllianceHeaderEntry`
- **JoinableAllianceList (24304):** `Int count, count×AllianceHeaderEntry`
- **AvailableServerCommand (24111):** `Int commandType, <command body>, Bool forceExecute`

## Avatar membership persistence & reconciliation

`Config/alliances.json` (managed by `AllianceManager`) is the **authoritative roster**.
The per-account `ClientAvatar` also caches `AllianceId/Name/Badge/Role/EnableAlliance`:
- These fields are **persisted** in the avatar JSON (`SaveTOJSONHBVer` / `LoadFromJSONHBSimple`).
  `AllianceId` was historically missing from save/load, so it reset to `0` on every login —
  which made member actions (`Leave`/`Edit`/`Kick`/`ChangeRole`) silent no-ops because they
  resolve the force via `Get(av.AllianceId)`.
- On load, the avatar is **reconciled** against the roster via
  `AllianceManager.FindByMember(UserID)`: it restores the cached fields from
  `alliances.json`, or clears them if the player is no longer a member. The roster is the
  source of truth because membership can change while the player is **offline** (kicked,
  promoted, disbanded). A player must **reconnect** for reconciliation to run.
- `OwnHomeData` sends the avatar's real `AllianceId` (a prior bug hardcoded it to `1`,
  which broke the `avatar.allianceId == command.allianceId` match for any force ≠ 1).

## Code layout

- `UCS.Logic.Clan/Alliance.cs` — `Alliance` + `AllianceMember` entities and `AllianceManager`
  (in-memory registry + JSON persistence to `Config/alliances.json`; Create/Get/All/Search/
  Join/RemoveMember/SetRole/UpdateSettings/AddRequest/TakeRequest/**FindByMember**;
  auto-promote/disband on leave; `PendingRequests` for closed-join).
- `UCS.Logic.Clan/AllianceCodec.cs` — wire encoders (`EncodeHeader/EncodeMember/EncodeFullEntry`,
  `AddLogicLong`, `ReadLogicLong`).
- `UCS.Logic.Clan/AllianceMemberStatsStore.cs` — the member-stats numbers, read from
  `Config/member_stats.json`; deterministic pseudo-history for members with no entry there.
- `UCS.Packets.Commands.Server/` — the `LogicServerCommand` subclasses pushed via 24111:
  `JoinAllianceCommand` (1), `LeaveAllianceCommand` (2), `AllianceSettingsChangedCommand` (4),
  `ChangeAllianceRoleCommand` (6).
- `UCS.Packets.Messages.Client/` — request handlers: `CreateAllianceMessage`,
  `AskForAllianceDataMessage`, `CanCreateAllianceRequestMessage`,
  `AllianceMembershipClientMessages.cs` (RequestJoin/Leave/Kick/ChangeRole),
  `AllianceSettingsMailRankingClientMessages.cs` (ChangeSettings/Mail/RankingList),
  `AllianceRequestInviteClientMessages.cs` (`AllianceJoinHelper` + RespondToJoinRequest /
  MemberStats / SendInvitation / JoinUsingInvitation), `SearchAlliance`,
  `AskForJoinableAlliancesListMessage`, `ChatToAllianceStream`.
- `UCS.Packets.Messages.Server/` — response encoders: `AllianceDataMessage` (+ `AllianceDataFailedMessage`),
  `AllianceMembershipServerMessages.cs`, `AllianceSettingsRankingServerMessages.cs`,
  `AllianceRequestInviteServerMessages.cs`, and the reused `AvailableServerCommandMessage.cs`.
- `UCS.Logic/ClientAvatar.cs` — alliance field persistence + login reconciliation; `OwnHomeData` encode.
- `UCS.Core/ResourcesManager.cs` — `GetOnlineAllianceMembers` / `SendAllianceStreamEntryToAllianceMembers`.
- `UCS.Packets/MessageFactory.cs` — routes 14301/14302/14303/14306/14307/14308/14316/14317/14320/14321/14322/14323/14324/14330/14358/14401.

## Testing

The genuine **ARM** client is the oracle (x86 uses the reconstruction `libg` which renders
fallback rectangles and has only draft alliance code). Build + run:

```
dotnet publish HBS.csproj -c Release --self-contained false -p:UseAppHost=false -o bin/Release/netcoreapp3.1/publish
cd bin/Release/netcoreapp3.1/publish
dotnet HBS.dll </dev/null
```

Then on the ARM client: open Task Force → Create / Search / Join / Leave / Kick / change
role / Edit settings. Every handler logs `[Alliance] ...` so the server log shows the
decoded request and confirms the round-trip; client-state mutations go out as
`AvailableServerCommandMessage (24111)` right after the matching `...OkMessage`. Created
Task Forces persist in `Config/alliances.json`. Creating requires HQ level ≥
`REQUIRED_TOWN_HALL_LEVEL_FOR_ALLIANCES` (5) — set the player's HQ building
(`data=1000000`) level in `Saves/level/<id>.json`. **Reconnect** after a membership change
so avatar reconciliation runs.

The member-stats screen reads its numbers from `Config/member_stats.json`: edit a member's four
rows there, reopen the screen (task force → `Stats` → the `Members` row), and the new numbers
appear — no restart needed (the file is re-read per request, and the startup log line
`[Alliance] member stats store: <path>` says which copy is live).

## Fix history (non-obvious bugs)

1. **LogicLong = 8 bytes, not 16.** Was encoded as `AddLong`×2 (16 bytes); the client reads
   two `int32`. Crashed the client on `AllianceData` containing a member.
2. **CreateAlliance badge/type order.** Badge is read before type; the swap produced garbage
   type ids and a crash on create.
3. **AskForAllianceData served the player's own force.** It ignored the requested id, so a
   non-member saw a blank screen for every other force. Now serves the requested id (+ 24328).
4. **`AllianceId` not persisted / not reconciled.** Reset to `0` on login, so `Leave`/`Edit`/
   `Kick`/`ChangeRole` were no-ops. Fixed via avatar save/load + `FindByMember` reconciliation.
5. **Client avatar state not mutated.** The bare `Alliance*Ok` messages don't execute their
   command, so after Leave the client still thought it was in a force ("already in one") and
   Edit didn't apply. Fixed by pushing `LogicServerCommand`s via `AvailableServerCommandMessage`
   (24111) on create/join/leave/kick/role/settings.
6. **`OwnHomeData` hardcoded the avatar alliance id to `1`.** Broke the id-match for any force
   ≠ 1. Now sends the real `AllianceId`.
7. **`AllianceMemberStats` (24350) wrote its two ids as 4 bytes** while the client reads them as
   `LogicLong`s. The client then read the name's length field as the low half of `avatarId` and
   the first characters of the name as the *name's* length (`"kkk"` = `0x6b6b6b` = 7039851), so
   `readString` asked for a 7 MB buffer and `std::bad_alloc` killed the APK before the screen
   drew. Now writes both ids as 8 bytes and logs the members it encoded, so the wire and the log
   cannot drift apart again.
8. **Seven more 4-byte reads of what the client sends as a `LogicLong`** — `JoinAlliance` (14305),
   `ChangeAllianceMemberRole` (14306), `KickAllianceMember` (14307), `RequestJoinAlliance`
   (14317), `RespondToAllianceJoinRequest` (14321), `SendAllianceInvitation` (14322),
   `JoinAllianceUsingInvitation` (14323). Each read the id's **high half** (0 for every real id),
   so the lookup found nothing and the action was a silent no-op — join, kick, role change and
   accepting a request all did nothing at all. All seven now use
   `AllianceCodec.ReadLogicLong(Reader)`. `allianceType == 0` meaning "open" was wrong too: the
   client's own numbering is 1 = Open, so `RequestJoinAllianceMessage` now tests `== 1`.

## Known limitations / TODO

- **Member stats (24350)** returns the real roster with numbers out of
  `Config/member_stats.json`. Those numbers are **test data**: nothing in the server records
  operations, so the file (or the generated entry for a member missing from it) is the whole
  truth. Making them real means recording per-member operation intel/attacks — the same gap as
  Co-op Operations below. **Alliance rankings (24401)** still returns an empty placeholder — the
  screen loads but shows no data.
- **There is no `Invite` button to enable.** It is not a task force screen element in this client
  build and no server field can make it appear: the friends-list popover is the only place
  `TID_INVITE_BUTTON` is created, and that list is fed by Facebook / Game Center, not by any
  message class in the client. Adding a player has to go through the join paths instead
  (`JoinAlliance` 14305 / `RequestJoinAlliance` 14317 → accept via 14321), which work now that the
  id width is right (fix history #8). Making invitations real would need a client patch *and*
  server-side `AllianceInvitationAvatarStreamEntry` delivery.
- **Invitations (14322/14323)** and **mail (14330)** are acknowledged/logged but not delivered
  to recipients.
- **Role / permission enforcement** is not enforced server-side — any member can currently
  kick / change roles / edit settings (the UI restricts this, but the server should too).
- **Per-alliance stream persistence** — chat/events are broadcast live to members but not
  stored per-alliance (no history on reopen).
- **Co-op Operations** — the actual Task Force *gameplay* (shared Operation base, per-member
  attack tracking, `CoopMissionData` 24166, rewards) is **not built**. This is the large
  remaining piece.
