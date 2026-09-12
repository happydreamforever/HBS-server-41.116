# Alliance (Task Force) Logic — Complete Reference

> **Note:** This server implements most of the **social/roster** layer (create, join, leave, kick, roles, chat) but **not** the Operations gameplay. See the "Server status" column in each section.

---

## 1. What is a Task Force?

A Task Force (called "Alliance" internally in the protocol) is a group of up to **50 players** who cooperate together. The game calls it "Task Force" in the UI; the engine/protocol calls it "Alliance."

### Requirements
- **Unlock**: Headquarters level 6.
- **Create cost**: 10,000 Gold (one-time).
- **Max members**: choose at creation: **5, 10, 25, or 50**.
- Size can be **upgraded** later (cost increases), but **never downgraded**.
- Leaderboard placement depends on your chosen size cap, not your current member count.

**Server status:** ✅ All implemented. Size stored on creation; cannot be downgraded (not enforced server-side but client enforces it). Cost deducted from avatar.

---

## 2. Joining

| Method | Description |
|--------|-------------|
| **Open** | Anyone joins instantly, no approval needed |
| **Closed (Invite-only)** | Send join request; Officer+ approves/denies |
| **Invitation** | Member sends invitation link; recipient joins directly |
| **Friends list invite** | If you are below HQ 6, you can still be invited via Friends List (bypasses HQ gate) |

### Restrictions
- You cannot join if below the **Required Score** (Victory Points) threshold set by the force.
- If you leave a force, you **cannot send a new join request for 24 hours** (if you were kicked, same applies).
- If you join a force **after** an Operation has started, you **cannot** participate in that running Operation.
- Only **one Task Force creation per week** per player.

### How your base appears to applicants
Search results show: name, description, badge, member count, required score, language, location, minimum XP/HQ level, and a difficulty indicator (relative to your level).

**Server status:** ✅ Open join, closed join with requests, search, joinable list all implemented. Invitations acknowledged but not delivered. HQ6 gate enforced.

---

## 3. Roles & Permissions

### The four ranks

| Rank | Internal value | Permissions |
|------|---------------|-------------|
| **Member** | 1 | Chat, attack in Operations, view shared replays |
| **Officer** | 3 | All Member + invite, accept/decline join requests, post/edit notes on Power Bases, sabotage in Operations |
| **Co-Leader** | 4 | All Officer + kick members, change roles (promote/demote), edit force settings, start Operations |
| **Leader** | 2 | All Co-Leader + disband force, transfer leadership, cannot be demoted or kicked |

### Notes
- Founder becomes Leader on creation.
- Only the Leader can promote/demote to/from Co-Leader and Leader.
- Officer+ can promote/demote Members to/from Officer.
- **Co-Leader** was added in the June 2015 update (originally only Member/Officer/Leader existed).

### Auto-promotion on Leader departure
If the Leader leaves without transferring leadership:
1. The Officer with the **longest tenure** in the force is auto-promoted to Leader.
2. If no Officer exists, the Member with the longest tenure is auto-promoted.

### Permissions matrix

| Action | Member | Officer | Co-Leader | Leader |
|--------|--------|---------|-----------|--------|
| Chat | ✅ | ✅ | ✅ | ✅ |
| Attack in Operations | ✅ | ✅ | ✅ | ✅ |
| View shared replays | ✅ | ✅ | ✅ | ✅ |
| Invite players | ❌ | ✅ | ✅ | ✅ |
| Accept/decline join requests | ❌ | ✅ | ✅ | ✅ |
| Post notes on Power Bases | ❌ | ✅ | ✅ | ✅ |
| Sabotage (in Operations) | ❌ | ✅ | ✅ | ✅ |
| Start Operations | ❌ | ✅ | ✅ | ✅ |
| Kick members | ❌ | ❌ | ✅ | ✅ |
| Change roles (non-Leader) | ❌ | ❌ | ✅ | ✅ |
| Edit force settings | ❌ | ❌ | ✅ | ✅ |
| Transfer leadership | ❌ | ❌ | ❌ | ✅ |
| Disband force | ❌ | ❌ | ❌ | ✅ |

**Server status:** ✅ Roles stored and enforced. Role change commands push `ChangeAllianceRoleCommand` via 24111 to the target. Permission **enforcement** on the server is incomplete — currently any member can kick/change roles/edit settings (the client UI restricts it, but the server does not validate role). See TASK_FORCE.md fix history.

---

## 4. Intel System

### What is Intel?
Intel is the resource used to **start Operations** and to **sabotage** enemy bases during an Operation. It belongs to the Task Force, not to individual players.

### How to earn Intel

| Method | Chance / Amount |
|--------|----------------|
| Destroy a **Mercenary (PvP) base** | 50% chance for 1 Intel |
| Destroy a **Blackguard (NPC) base** | 25% chance for 1 Intel |
| Destroy a **Dr. Terror stage** | 25% chance for 1 Intel |
| **Defense reward** | 1 Intel per ~10 troops killed (max 5 per attack, weekly claim) |
| **Supply Chest** | 1–5 Intel per chest |
| **Daily Reward** | Intel included (amount varies by rank) |
| **Hammerman Strikes Back** | Intel per stage cleared |
| **Warships** | Intel via season rewards |
| **Boom Pass / Seasonal Missions** | Intel as mission rewards |

### Intel capacity
- The Task Force has a maximum Intel capacity determined by its size.
- **5-player**: 250 cap
- **10-player**: 500 cap
- **25-player**: 1000 cap
- **50-player**: 1500 cap

### Individual vs. Task Force Intel
- Intel earned by a member is added to **both** the member's individual count and the force's collective count.
- **Individual counts reset every Sunday at midnight GMT** (a weekly leaderboard within the force).
- **Force Intel does NOT reset** — it accumulates until spent.
- If a player leaves, their contributed Intel stays with the force.

### Sabotage (spending Intel in Operations)
- Cost: 3 Intel for the **first** sabotage, then **+2 Intel each subsequent** sabotage (5, 7, 9, …).
- Sabotage destroys a **random defensive building** (not Power Core, Power Cells, or Mines).
- The cost increase applies **globally** across all Power Bases in the current Operation (not per base).
- Only Officer+ can sabotage.

**Server status:** ❌ Intel not tracked. No Intel earned from battles. Default values hardcoded (250 intel, 1000 cap) in `Alliance.cs`.

---

## 5. Operations

### Overview
Operations are co-op missions where the entire Task Force works together to destroy Blackguard factories (called "Power Bases").

### Starting an Operation
- Only **Leader, Co-Leader, or Officer** can start.
- Cost: Intel (amount depends on the Operation difficulty and the force's **size cap**).

### Operation lifecycle
1. **Start**: Intel is deducted, Operation begins immediately.
2. **Duration**: **23 hours and 55 minutes** — never ends early, even if all bases are destroyed.
3. **Power Bases**: Each Operation has **2–8** Power Bases to attack.
4. **One attack per player** per Operation — you get exactly one shot.
5. **Persistent damage**: Destroyed buildings stay destroyed for all subsequent attackers.
6. **Spectator mode**: Watch other force members attack in real-time.
7. **End**: When the timer expires, rewards are calculated and distributed.

### Complete Operation list

| # | Name | Intel cost (5/10/25/50) | Max Force Points | Bases |
|---|------|------------------------|------------------|-------|
| 1 | Milk Run | 8 / 13 / 20 / 28 | 40 | 2 |
| 2 | Early Bird | 11 / 18 / 28 / 39 | 60 | 2 |
| 3 | Venus Flytrap | 14 / 23 / 36 / 50 | 85 | 2 |
| 4 | Full Monty | 18 / 30 / 48 / 66 | 115 | 2 |
| 5 | Pencilneck | 23 / 38 / 60 / 83 | 150 | 3 |
| 6 | Charleston | 27 / 45 / 72 / 99 | 185 | 3 |
| 7 | Ticker Tape | 32 / 53 / 84 / 116 | 225 | 3 |
| 8 | Tank Tango | 36 / 60 / 96 / 132 | 265 | 3 |
| 9 | Hacksaw | 41 / 68 / 108 / 149 | 310 | 4 |
| 10 | Upper Lip | 47 / 78 / 124 / 171 | 360 | 4 |
| 11 | Powder Keg | 53 / 88 / 140 / 193 | 415 | 4 |
| 12 | Mambo | 60 / 100 / 160 / 220 | 475 | 4 |
| 13 | Sour Grapes | 68 / 113 / 180 / 248 | 540 | 5 |
| 14 | Bottleneck | 75 / 125 / 200 / 275 | 610 | 5 |
| 15 | Tinderbox | 84 / 140 / 224 / 308 | 690 | 5 |
| 16 | Foxtrot | 93 / 155 / 248 / 341 | 780 | 5 |
| 17 | Stronghold | 102 / 170 / 272 / 374 | 880 | 6 |
| 18 | Choke Point | 114 / 190 / 304 / 418 | 990 | 6 |
| 19 | Curtain Call | 126 / 210 / 336 / 462 | 1,110 | 6 |
| 20 | Dead End | 138 / 230 / 368 / 506 | 1,250 | 6 |
| 21 | Deep Cut | 153 / 255 / 408 / 561 | 1,410 | 7 |
| 22 | Massive Attack | 171 / 285 / 456 / 627 | 1,600 | 7 |
| 23 | Forlorn Hope | 186 / 310 / 496 / 682 | 1,820 | 8 |
| 24 | Duplexity | 195 / 325 / 520 / 715 | 2,160 | 7* |

### Power Bases & Force Points
- Each Power Base has a **Power Core** — destroying it triggers a chain reaction that destroys all remaining buildings on that base.
- **1 Force Point per building destroyed** — you don't need to destroy the whole base to earn points.
- Each base has a maximum possible Force Points (the building count on that base).
- The Operation's max Force Points = sum of all its Power Bases' building counts.

### How rewards work
At the end of the 23h55m period, each **eligible** player receives an Operation Reward (brought by boat):

1. **Eligibility**: Must have been in the force when the Operation **started** AND still be in it when it **ends**.
2. **Reward choice**: Three options from: Gold, Wood, Stone, Iron, Diamonds, or Time Savers.
3. **Factors that increase reward quantity**:
   - Higher Force Points earned (more destruction = better reward).
   - Higher HQ level (scales reward up).
   - Smaller force size cap (50-person force splits reward among more players → smaller individual share).

### Notes
- The difficulty indicator shown on the Operation selection screen is customized for your Task Force based on members' XP levels.
- Intel cost is determined by the force's **maximum size** (not current member count).
- Destroying every Power Base does **not** end the Operation early — you always wait the full timer.
- If you leave the force during an active Operation, you forfeit the reward even if you re-join before it ends.

**Server status:** ❌ Not implemented. No Operation logic, no Power Base generation, no Force Point tracking, no reward distribution. `CoopMissionData` message (24166) exists as a stub.

---

## 6. Force Points & Leaderboard

### Force Points
- **Earned** by destroying buildings in Operations (1 FP per building destroyed).
- **Added** to the force's total when the Operation timer expires.
- **Decay**: Force total decreases by **5% every day at midnight GMT**.
  - Example: 200 FP → lose 10 FP at midnight. Rounding applies.
- The Force Point total is the primary factor in the **Leaderboard**.

### Leaderboard
- Separate leaderboard for each force size tier (5, 10, 25, 50).
- Also separate by **language** and **country** filters.
- Top forces receive ... nothing tangible — purely prestige.

### Achievements
- "Co-Operator" achievements are awarded to each member based on single-Operation performance:
  - 100 FP from one Operation → 10 Diamonds (Full Monty)
  - 400 FP from one Operation → 20 Diamonds (Powder Keg)
  - 800 FP from one Operation → 30 Diamonds (Stronghold)

**Server status:** ❌ Not implemented. Force Points stored as `Score` in the force data but never modified. Leaderboard returns empty placeholder.

---

## 7. Chat & Stream

### How chat works
- Each Task Force has a shared chat window (access by the chat button below the Diamond counter).
- Messages are sent to all **online** members in real-time.
- Shared replays can also be posted to the stream.

### Stream events
The stream automatically shows certain events alongside chat messages:
- Member joins/leaves
- Member role changes
- Operation started / ended
- New reward available

### Reporting
- Chat messages from other players can be reported (tapping a message shows a report option).

**Server status:** ✅ Chat messages are broadcast to online members. Stream events for join/leave/role change are sent. Messages are **not** persisted per-alliance (no history on reconnect — only live broadcast). Replays not implemented.

---

## 8. Friendly Challenges

### What are they?
A feature allowing Task Force members to **attack each other's bases** for practice, without consequences.

### Rules
- No cost to challenge.
- No loot gained or lost.
- No troop losses (troops return after the battle).
- Usable to test base layouts and attack strategies.
- Any member can initiate a Friendly Challenge with another member.

**Server status:** ❌ Not implemented.

---

## 9. Leaving, Kicking & Cooldowns

### Leave
- Member leaves freely at any time.
- If the **last member** leaves, the force **auto-disbands**.
- If the **Leader** leaves without transferring, auto-promotion triggers (see Section 3).

### Kick
- Co-Leader+ can kick a member.
- Kicked player **cannot send a join request** to any force for **24 hours**.

### Cooldown after leaving/kicked
- **24-hour cooldown** before you can send a new join request.
- This applies to both voluntary leave and being kicked.

### Effect on active Operation
- If you leave/kicked **during** an active Operation, you **forfeit** the reward (even if you re-join).

### Intel on leave
- Intel you contributed **stays with the force** — you take none with you.

**Server status:** ✅ Leave and kick implemented. Auto-disband on last member departure. Auto-promote on Leader leave (if no Leader, promotes highest-tenure Officer then Member). 24h cooldown not enforced server-side. Operation forfeit not applicable (no Operations).

---

## 10. Settings

Leader/Co-Leader can edit:

| Setting | Description |
|---------|-------------|
| **Description** | Free text shown in search results |
| **Badge** | Custom emblem (choose shape + icon + color combo) |
| **Join type** | Open / Closed (invite-only) / Anyone can join |
| **Required Score** | Minimum Victory Points to join |
| **Chat filter** | Profanity filter toggle |
| **Language** | For leaderboard filtering |
| **Location** | For country-based leaderboard filtering |

**Server status:** ✅ All settings implemented and persisted.

---

## 11. Summary Table

| Mechanic | Real Boom Beach | This Server |
|----------|----------------|-------------|
| **Create force** | HQ6+, 10k gold, choose size 5/10/25/50 | ✅ Done |
| **Join (open)** | Instant approval | ✅ Done |
| **Join (closed)** | Request/approve flow | ✅ Done |
| **Invitations** | Send link to friends | ⚠️ Acknowledged, not delivered |
| **Roles** | Member/Officer/Co-Leader/Leader | ✅ Done |
| **Role enforcement** | Server checks permissions | ❌ Not enforced |
| **Chat** | Real-time member broadcast | ✅ Done (no history persistence) |
| **Stream events** | Join/leave/role/op events | ✅ Join/leave/role only |
| **Intel earning** | 50% PvP, 25% NPC, defense rewards | ❌ Not tracked |
| **Intel spending (ops)** | Cost per Operation by size | ❌ Not implemented |
| **Intel sabotage** | 3 +2n Intel per use | ❌ Not implemented |
| **Operations** | 24 types, 2–8 bases, persistent damage | ❌ Not implemented |
| **Force Points** | 1 FP per building, 5% daily decay | ❌ Not implemented |
| **Leaderboard** | Per size tier, language, country | ❌ Empty placeholder |
| **Operation rewards** | Resources/diamonds by performance | ❌ Not implemented |
| **Friendly challenges** | Practice attacks between members | ❌ Not implemented |
| **24h join cooldown** | After leave or kick | ❌ Not enforced |
| **Auto-promote** | On Leader departure | ✅ Done |
| **Auto-disband** | Last member leaves | ✅ Done |
