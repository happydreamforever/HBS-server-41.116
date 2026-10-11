# Member stats: the real logic (what to compute, and what must match the client)

Companion to `TASK_FORCE.md` (server implementation) and to
`boom-sm-client-java/docs/reverse-engineering/ALLIANCE_MEMBER_STATS_AND_INVITE_CLIENT_LOGIC_EXACT.md`
(the client RE). The member-stats screen is currently fed by **fake** data from
`Config/member_stats.json` (`AllianceMemberStatsStore`). This document says where those numbers
would come from once operations are actually simulated, and — because that was asked — exactly
where the client already contains the same logic and where it contains none.

Everything below was re-checked against
`app/src/main/jniLibs/armeabi-v7a/libg.so` (client 30.125, SHA-256
`85f6a4490bafcc63e00eda64c267e36e2a4eac43ee4d8b0c7fc79c8bcbf60101`) with a BL/BLX caller scan
over `.text` plus PLT-stub resolution (`0x17f92c..0x1a4474`), and against the string tables in
`app/app-assets/csv/texts.csv`.

---

## 1. Does libg.so contain any of this logic? No — and here is the proof

This matters because the rule for this project is "match the client where the client has
logic". For the member-stats numbers the client has **no** logic at all: it asks the server and
renders the answer. Verified, function by function:

| function | address | callers | what it means |
|---|---|---|---|
| `AllianceMemberStatEntry::setStat(int,int,int)` | `0x3178a8` | **0** | the only writer of the 4×4 grid besides `decode` — the client never fills a cell itself |
| `AllianceMemberStatsMessage::encode()` | — | **0** | the client never *sends* member stats |
| `AllianceMemberStatEntry::encode(ByteStream*)` | — | **0** | same |
| `AllianceMemberStatsMessage::setMemberStatEntries(...)` | — | **0** | dead setter (decode stores the list by direct offset) |
| `AllianceManager::queryAllianceMemberStats()` | `0x1ad61c` | **0** | and its whole body *is* the ask (below) |
| `AllianceMemberEntry::set/getCollectedIntel` | `0x317542`/`0x31753e` | **0** | dead accessors; the field is filled by `decode` only |
| `AllianceMemberEntry::set/getCoopAttackStatus` | `0x317628`/`0x317624` | **0** | same |
| `AllianceMemberEntry::set/getAttackHistory` | `0x31762c`/`0x317630` | **0** | `+0x48`, never written by `decode` either — dead in this build |

`AllianceManager::queryAllianceMemberStats()` (`0x1ad61c`) in full:

```text
001ad620  movs     r0, #0x30
001ad622  blx      operator new
001ad628  blx      AskForAllianceMemberStatsMessage::AskForAllianceMemberStatsMessage()
001ad636  pop.w    {r4, r6, r7, lr}
001ad63a  b.w      MessageManager::sendMessage(PiranhaMessage*)   ; 0x535eac
```

That is the entire client-side "query": allocate the request and post it. The counterpart is
`AllianceMemberStatEntry::decode` (`0x3177fe`), the only code that ever writes a grid, and
`AllianceScreenMemberStats::refreshStats` (`0x1b7678`), which draws whatever arrived.

**Consequence:** the four columns and four rows are 100% server output. There is nothing in
libg.so to mirror for the *calculation*; the "match the client" requirement applies to the
**semantics, vocabulary and wire fields** it defines, which are listed next.

## 2. What the client does define, and therefore what the real logic must produce

### 2.1 The column meanings (the client's own popover strings — authoritative)

| col | header TID | text | popover TID | popover text (the definition) |
|---|---|---|---|---|
| 0 | `TID_MEMBER_STAT_HEADER_0` | Intel collected | `..._POPOVER_0` | "How much intel the player has collected" |
| 1 | `TID_MEMBER_STAT_HEADER_1` | Attacks done | `..._POPOVER_1` | "How many times the player has attacked in an operation" |
| 2 | `TID_MEMBER_STAT_HEADER_2` | Attacks missed | `..._POPOVER_2` | "How many times the player has **not** attacked in an **unsuccessful** operation" |
| 3 | `TID_MEMBER_STAT_HEADER_3` | Participation | `..._POPOVER_3` | "How often the player has used their opportunity to attack (as a percentage)" |

Two things follow directly from the client's own words and are easy to get wrong:

* **"missed" is not "was lazy"** — it only accrues when the operation *failed*. A member who
  skipped an attack in an operation that was completed anyway has no missed attacks.
* **participation is a ratio of opportunities used**, i.e. `done / (done + missed)` — the
  denominator is the member's attack *opportunities*, not the number of operations.

### 2.2 The rows (time dimensions)

`TID_MEMBER_STAT_TIME_DIMENSION_0..3` = **This Week / Last Week / Weekly Average / Grand Total**,
selected by `[AllianceScreenMemberStats+0x4bc]`. Nothing in the binary defines where a week
starts: the symbol table has **no** `Week` symbol at all (a full symbol sweep for `Week` returns
0 hits), so the boundary is a server policy, not a client contract. Proposed: **ISO week, Monday
00:00 UTC**, the same reset the weekly leaderboard uses.

### 2.3 Per-member fields the client already carries on the wire

`AllianceMemberEntry::decode` (`0x317410`) stores three per-member numbers that the server
currently sends as literal `0` (`AllianceCodec.EncodeMember`):

| wire slot | offset | field | stored by | server today |
|---|---|---|---|---|
| 10 | `+0x34` | `collectedIntel` | `0x31748a` | `d.AddInt(0)` |
| 11 | `+0x40` | `numberOnePosCounter` | `0x317494` | `d.AddInt(0)` |
| 12 | `+0x44` | `coopAttackStatus` | `0x31749e` | `d.AddInt(0)` |

So the game's own member record tracks **exactly the quantities the stats screen aggregates**:
intel per member, the member's status in the running operation, and a "times at #1" counter. The
real ledger (§3) should be the single source that fills both these slots and the 24350 grid, so
the member list and the stats screen can never disagree.

### 2.4 The operation-side vocabulary the server already has (the event source)

| concept | server today | client counterpart |
|---|---|---|
| operation + its bases | `CoopMissionState` (MissionId, StartTime, EndTime, State, Bases), `CoopBase` (AttackCount, SabotageCount, RemainingHp, RemainingDefenses, State) | `CoopBase::decode/encode`, `CoopBaseRealTime`, `CoopBaseRealTimeStatusMessage` |
| an attack on a base | `AllianceManager.TryRegisterCoopAttack(allianceId, baseIndex, …)` from `AttackCoopBaseMessage` | `AttackCoopBaseMessage`, `AttackCoopBaseFailedMessage` |
| a sabotage | `AllianceManager.TryRegisterCoopSabotage(...)` from `SabotageMessage` | `SabotageStreamEntry` (has `setOriginalIntelAmount`) |
| the per-attack news entry | `ResourcesManager.SendAllianceStreamEntryToAllianceMembers` | `CoopAttackStreamEntry` (attackerAvatarID / name / level / score / missionId) |
| intel as a resource | `Authentication.cs` hardcodes `IntelMessage` (250/1000); `CoopMissionState.IntelCost` | `IntelMessage`, `AllianceFullEntry::getIntel` (`+0x1c`), `CoopMapScreen::hasEnoughIntelToStartMission`, `LogicLevel::canDropIntel`, `LogicHitpointComponent::shouldDropIntel` |
| op attack budget | not modelled | `TID_COOP_ALLIANCE_ATTACKS` "Task Force attacks remaining: &lt;number&gt;", `TID_COOP_ATTACKS` "&lt;number&gt; attacks", `TID_COOP_ATTACKS_AND_SABOTAGES` "&lt;number1&gt; attacks and &lt;number2&gt; sabotages", `TID_COOP_ALL_ATTACKS_DONE` "All attacks used!", `TID_COOP_ATTACKS_EXPIRED` |

Intel drops are chance-based on the *attacker's* side, from `globals.csv`:
`INTEL_CHANCE_PVP = 50`, `INTEL_CHANCE_NPC = 25`.

## 3. The ledger: what to record, and where

The current server cannot answer any of the four columns: `CoopBase.AttackCount` counts attacks
per *base*, not per member, and nothing records who attacked. The missing piece is attribution.

Add one record per member per operation, and keep it in the alliance store:

```csharp
public class AllianceMemberOpRecord          // one per member per started operation
{
    public int MissionId;
    public int StartTime;                    // CoopMissionState.StartTime
    public int AttacksUsed;                  // attacks this member launched on op bases
    public int SabotagesUsed;                // separate counter (see §4.2)
    public int AttacksGranted;               // the member's opportunity budget for this op
    public int IntelCollected;               // intel this member contributed while it ran
    public bool Settled;                     // misses booked exactly once
}

public class AllianceMemberWeekBucket       // key: ISO week, e.g. "2026-W38"
{
    public int Intel;
    public int AttacksDone;
    public int AttacksMissed;                // only from failed operations
}
```

Persistence: `Alliance.MemberHistory` — a `Dictionary<long, Dictionary<string, AllianceMemberWeekBucket>>`
plus the per-member current `AllianceMemberOpRecord` — written into the existing
`Config/alliances.json` by `AllianceManager.Save()` (nothing new to deploy, and it survives a
restart with the roster). Open operations stay in the record until settled, so a restart mid-op
loses nothing.

## 4. The hooks (exact call sites to change)

### 4.1 An attack is used
`AttackCoopBaseMessage.cs` already calls
`AllianceManager.TryRegisterCoopAttack(alliance.AllianceId, CoopBaseIndex, …)`. Add the
attacker: `TryRegisterCoopAttack(long allianceId, long attackerId, int baseIndex, …)`, and inside
`Alliance.cs` increment, for that member and that operation,
`AttacksUsed++` (and re-check `AttacksUsed <= AttacksGranted`, rejecting the attack when the
budget is spent — that is the server-side meaning of `TID_COOP_ALL_ATTACKS_DONE`).
`SabotageMessage.cs` does the same through `TryRegisterCoopSabotage`, incrementing
`SabotagesUsed`. Do **not** touch `CoopBase.AttackCount` semantics — the client reads it as
"attacks spent on this base".

### 4.2 Attacks done / missed
* `AttacksDone` for a bucket = Σ `AttacksUsed` over the operations that started in that week.
  **Attacks only, not sabotages** — the popover says "has attacked", and the client keeps the two
  counts apart itself (`TID_COOP_ATTACKS_AND_SABOTAGES` shows them separately), so a sabotage
  does not consume an "attack opportunity" in the stats sense. `SabotagesUsed` is kept in the
  ledger for that separate display.
* `AttacksMissed` is booked **once, when an operation ends without completing** — the client's
  popover_2 wording ("has not attacked in an unsuccessful operation") and its
  `TID_COOP_ATTACKS_EXPIRED` string, i.e. unused attacks expire:
  * settled at the operation's end: `CoopMissionState.EndTime <= now` and not every
    `CoopBase.State == 2` → `AttacksMissed += max(0, AttacksGranted - AttacksUsed)`;
  * settled at a *successful* completion (the existing `Bases.TrueForAll(b => b.State == 2)` path
    that calls `AllianceManager.TryMarkCoopSummaryReported`) → **nothing is booked as missed**;
  * `AttacksGranted` comes from the operation's attack budget (§5), and `Settled` (reuse
    `SummaryReported`'s "exactly once" role) makes both paths idempotent.
* The weekly bucket is chosen by the operation's `StartTime` (not the settle time), so an op that
  spans a week boundary counts entirely in the week it started — the same rule the client's
  "operations started this week" phrasing implies.

### 4.3 Intel collected
Intel is the member's contribution to the force's pool:
* credit `IntelCollected` (ledger) and `AllianceMemberEntry.collectedIntel` (wire slot 10) when
  the member's raid drops intel — the drop decision is `LogicHitpointComponent::shouldDropIntel`
  on the client, so the server must mirror it as the authority (roll
  `INTEL_CHANCE_PVP = 50` / `INTEL_CHANCE_NPC = 25` per destroyed building, cap by
  `LogicLevel::canDropIntel`);
* when an operation is started, the force pays `CoopMissionState.IntelCost` — the members who
  provided it are the ones credited; today the server hardcodes the pool in `Authentication.cs`
  (`IntelMessage` 250/1000), so this needs the per-avatar intel counter that does not exist yet.
  Until it does, `collectedIntel` can only be credited from raid drops.

### 4.4 The operation's attack budget (`AttacksGranted`)
Nothing in the server models this, and nothing in libg.so defines it — the client *displays*
"Task Force attacks remaining" but the number arrives from the server (`CoopMissionData`,
`CoopBaseRealTimeStatusMessage`). Add it to `CoopMissionCatalog` next to `BaseCount` (e.g.
`AttacksPerMember`), grant it to every member of the force in `TryStartCoopMission`, and send the
remaining total so the client's "attacks remaining" line matches the ledger. This is the one
number that is a **design decision**, not a recovered fact: pick a value per operation and keep
the client's display and the ledger on the same counter.

## 5. Computing the 16 cells

Given the ledger, the grid is a pure function — no per-request state:

```text
thisWeek      = buckets where week == currentWeek
lastWeek      = buckets where week == currentWeek - 1
grandTotal    = all buckets
weeklyAverage = grandTotal / weeksOfMembership        (integer division, min 1 week)

for each row:
    intel  = Σ bucket.Intel
    done   = Σ bucket.AttacksDone
    missed = Σ bucket.AttacksMissed
    pct    = (done + missed) == 0 ? 0 : round(100 * done / (done + missed))

grid[row*4 + 0] = intel
grid[row*4 + 1] = done
grid[row*4 + 2] = missed
grid[row*4 + 3] = pct
```

Notes:
* `weeksOfMembership` is per member (from `AllianceMember`'s join time, which the record should
  also start storing) — the average is otherwise meaningless for a member who joined yesterday.
* Participation is **derived**, never stored, so the three columns can never contradict column 3.
* A member with no operations yet gets all zeros, which is exactly what the client draws as an
  empty row — no special case needed, and it is also the honest answer.

## 6. Replacing the fake source without losing the test hook

`AllianceMemberStatsStore.GetGrid(avatarId, name, score, out fromFile)` is the single place the
handler reads numbers from. Change it to:

1. ledger first (`Alliance.MemberHistory` → the computation in §5);
2. `Config/member_stats.json` **overrides**, if the avatar has an entry there — so the file keeps
   working as a test fixture, and the log line already distinguishes `file` from generated;
3. the deterministic generator only as a last resort (dev builds).

Same for `AllianceCodec.EncodeMember` slots 10/12, which should read the same ledger so the
member list and the stats screen agree.

## 7. What stays open (do not overclaim)

* **Week boundary** — no client contract exists (§2.2); ISO weeks are a policy choice.
* **Attacks-per-member budget** — a design decision (§4.4); the real game's exact rule is not
  recoverable from this client build, and the project has no live server to compare against.
* **Whether the client actually draws `collectedIntel` / `coopAttackStatus` /
  `numberOnePosCounter` anywhere** — the accessors are dead and the fields are only written by
  `decode`; if some screen reads them it does so by direct offset loads, which was not traced.
  `numberOnePosCounter`'s meaning ("weeks at rank #1") is a guess from its name.
* **Sabotage accounting** in columns 1–3 — the client separates attacks and sabotages, so §4.2
  counts attacks only; if the real game counts a sabotage as using an opportunity, change one
  line in §4.2 and the derived percentage follows automatically.
* **Per-member intel donations to start an operation** (§4.3) cannot be implemented before the
  server tracks intel per avatar at all — today it is a hardcoded `IntelMessage` payload.

## 8. How to verify once it exists

1. Start an operation with two members and a known budget (log it: `[Coop] op 1 started, budget 5`).
2. Member A attacks a base twice, member B not at all; let the operation time out.
3. Reopen task force → `Stats` → `Members`: A must show `attacks done 2`, B `0`, both
   `missed = budget - used` for the failed op, participation `done/(done+missed)` per row, and
   `This Week` == `Last Week`+`This Week` only if the op started this week.
4. Repeat with an operation that is **completed**: the same two members must show
   `missed = 0` — this is the check that separates the client's definition from the naive one.
