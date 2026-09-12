# PvP Battle Logic — Complete Reference

> **Note:** This server is incomplete. These are the real Boom Beach mechanics. This server implements almost none of the PvP logic — see the "Server status" column in each section.

---

## 1. Matchmaking & Invasion System

### How opponents appear on your map
You do **not** manually search for opponents. The **invasion system** automatically places bases on your map:

- **Every ~19 minutes**, the game rolls for a new invasion.
- Failed rolls increase the chance of the next roll succeeding (cumulative).
- Successful rolls decrease the chance of the next invasion.
- If you are at the **invasion cap**, new invasions stop until you clear bases.

### Invasion Cap (by Radar level)
The cap includes both PvP and NPC bases (but NOT Resource Bases, Dr. Terror, Hammerman, or War Factory):

| Radar | Cap | Radar | Cap | Radar | Cap |
|-------|-----|-------|-----|-------|-----|
| 1 | 2 | 8 | 17 | 15 | 28 |
| 2 | 5 | 9 | 19 | 16 | 30 |
| 3 | 7 | 10 | 21 | 17 | 31 |
| 4 | 9 | 11 | 23 | 18 | 32 |
| 5 | 11 | 12 | 24 | 19 | 33 |
| 6 | 13 | 13 | 26 | 20 | 34 |
| 7 | 15 | 14 | 27 | | |

### Base type balancing
- If you have mostly NPC bases → game favors spawning PvP bases (and vice versa).
- Clearing bases keeps your invasion chance high.
- After **14 hours of inactivity**, invasions pause. After **48 hours**, you are removed from the matchmaking pool (but existing bases on other players' maps remain).

### Radar Info Screen
From Radar level 6+, the info screen shows:
- Time until next invasion
- Invasion chance percentage
- Current base count vs cap

### 2024 Radar Rework
- NPC and PvP invasions now have **separate timers** (no longer random).
- Timer duration depends on how many islands you have liberated.
- Minimum islands must be liberated for the timer to start.
- Base timer increases with player level (capped at 2h at level 60).
- Timers pause after 14h inactivity.

### How your base appears on other players' maps
- Your base enters the matchmaking pool once you explore a region containing a Mercenary (PvP) base.
- Your **Radar level** is the biggest factor in how many players' maps you appear on.
- **Victory Points** play a smaller role, but at 600+ VP they begin to matter more.
- Higher VP = you appear on more players' maps.

**Server status:** ❌ Not implemented.

---

## 2. Attacking — Costs & Limits

### Cost to attack
Each attack costs **Gold**, scaling with your **Experience level**. Higher level = higher gold cost.

### How often can you attack?
- **No limit on initiating attacks.** Attack as many bases on your map as you have, as fast as you want.
- Higher-rank players (General+) have a **5-attack limit** per PvP base before forced refresh.

### Battle duration
- **40-second deployment phase** (prep time before first troop lands or weapon fires).
- **4-minute battle timer** once you deploy. If timer reaches zero, you lose and surviving troops are safe.

### Retreat
- You can retreat at any time. Surviving troops return to landing craft and live to fight another day.
- Gold cost is still lost.

**Server status:** ⚠️ Gold cost sent? Yes (from avatar data). Limits enforced? ❌ No.

---

## 3. Loot System

### How loot is calculated (attacker's perspective)
1. When you scout a base for the **first time**, the available loot is **locked in** and never changes.
2. Loot = the defender's **unprotected resources** at that moment (total stored minus Vault protection).
3. There is a **minimum loot floor** — you always get at least some resources, even if Vault covers everything.
4. This prevents "scouting and waiting" abuse.

### How loot is calculated (defender's perspective)
- Resources lost are calculated **at the moment the attacker's battle ends**, not at scout time.
- This means **attacker gains and defender losses may differ** due to timing.
- **Vault** protects resources:
  - Resources stored **inside** the Vault are 100% safe.
  - Vault protects a **percentage** of resources in other storages and production buildings.
  - Resources in **Resource Boat** are safe (not collected).
- Upgrading the Vault increases both its storage capacity and its protection percentage.

### What can be stolen
- Gold, Wood, Stone, Iron from storages and production buildings.
- **Uncollected production** from Resource Bases (if the base is captured).
- Resources in the **Resource Boat** are safe.

### What CANNOT be stolen
- Diamonds
- Power Stones
- Intel
- Prototype Modules
- Troops
- Upgrade progress

**Server status:** ❌ Not implemented. No loot calculation at all.

---

## 4. Victory Points (VP)

### How to gain VP

| Action | VP gained |
|--------|-----------|
| Destroy NPC Blackguard base | 1 (occasionally 2) |
| Destroy PvP Mercenary base | 2 |
| Chest found via exploring (first time) | 1 |
| Destroy Boss Base | 5 |
| Dr. Terror / War Factory / Events | 0 |
| Mega Crab / Mega Turtle | 0 |

### How to lose VP

| Action | VP lost |
|--------|---------|
| New Blackguard or Mercenary invades your map | 1 |
| Your home base is destroyed | 1 |
| Resource base lost | 0 (was 1 in older versions) |

### VP effects
- **Matchmaking** — higher VP = harder opponents.
- **Rank** — VP thresholds determine your rank title (e.g., Private, General, etc.).
- **Daily Reward** — higher rank = better daily rewards.
- **Supply Chest** — every 5 VP earned = 1 Supply Chest (Intel + Trader Ticket + resource choice).
- **Leaderboard** — ranked by VP.
- **Appearance on others' maps** — more VP = you appear on more players' maps (especially above 600 VP).

### VP notes
- Unbeaten bases on your map count toward your displayed VP (they increase it), encouraging you to clear them.
- VP from Dr. Terror, War Factory, and events is 0 — these are purely for loot.
- The rank system also gates certain features (e.g., General+ rank limits attacks per PvP base to 5).

**Server status:** ❌ Not implemented. VP stored but never modified by battles.

---

## 5. Defending

### When can you be attacked?
- After **4 cumulative hours online** in a day (timer resets at 0:00 GMT). A red warning appears.
- **Offline** — always vulnerable.
- **No shields** unlike Clash of Clans.

### Can you be attacked while online?
- Yes, after the 4-hour timer expires.
- During the first 4 hours online each day, you are immune.
- If you are **in battle**, your base is locked and cannot be attacked.

### What happens when you are attacked?
- Your base is loaded from a **snapshot** — your live game is not interrupted.
- You are **not notified** during the attack.
- When you next log in, you see the battle result in your **Activity Log**.
- A **replay** of the attack is available.

### What do you lose if the attacker wins?
- **Unprotected resources** (calculated at attack end time, not scout time).
- **1 Victory Point**.
- **Resource Base** — if the attacker captured one of your Resource Bases, you lose its production.
- Nothing else — Power Stones, Intel, Diamonds, troops, upgrade progress are safe.

### What do you gain if the attacker loses?
- Nothing directly. You just don't lose resources or VP.
- No notification or reward for successful defense.

### Hammerman Strikes Back event (Monday)
- Lt. Hammerman attacks your base in 7 stages of increasing difficulty.
- You **defend** your base (not attack).
- Rewards for successful defense.
- This is PvE, not PvP.

**Server status:** ❌ Not implemented.

---

## 6. Resource Bases

### What are they?
Special islands that produce a resource (Wood/Stone/Iron) and ship it to your home base via the Resource Boat. They are separate from the invasion cap.

### Capturing
1. Find a Resource Base on your map (appears as you upgrade Radar and explore).
2. Attack and destroy the **Outpost** (its main building) to capture it.
3. The base's resource production starts sending resources to your Resource Boat.

### Losing
- Another player can attack YOUR Resource Base and take it from you.
- When captured, you lose the accumulated uncollected production (attacker gets it).
- You lose production income until you recapture it.

### Auto-upgrade system
Every time a Resource Base changes owners:
- Existing defensive buildings **upgrade**.
- New defensive buildings may **appear** (up to a cap).
- You **cannot** manually upgrade buildings on Resource Bases.
- Resource production rate **never changes** — only defenses improve.

### Fighting over a base
- The same base can go back and forth between two players multiple times.
- Eventually a **"Find New Opponent"** option appears.
- Resource Bases **never drop** Power Stones, Intel, or Prototype Modules.
- Gold cost is always lost even if you win (no gold reward from Resource Bases).

**Server status:** ⚠️ Partial. Outpost capture is implemented (`CaptureOutpost()`). Auto-upgrade and full cycle? ❌ Not implemented.

---

## 7. Events (Cycle of Evil)

The weekly 7-day event cycle (starts 8:00 AM GMT each day):

| Day | Event | Description |
|-----|-------|-------------|
| Monday | Hammerman Strikes Back | Defend your base from 7 waves |
| Tuesday | Dr. Terror — Tropical | 7 attack stages (easier) |
| Wednesday | Dr. Terror — Volcano | 7 attack stages (harder) |
| Thursday | Colonel Gearheart's War Factory | 5 attacks on a shared-damage base |
| Friday | Imitation Game | Puzzle-like base with persistent damage |
| Saturday | Dr. Terror — Tropical | Same as Tuesday |
| Sunday | Dr. Terror — Volcano | Same as Wednesday |

### Dr. Terror
- 7 stages per event, increasing difficulty.
- Tropical: starts at stage 9, easier.
- Volcano: starts at stage 21, harder, more Dark Power Stones.
- Guaranteed Power Stones per stage.
- No VP awarded.

### War Factory (Thursday)
- Colonel Gearheart's facility.
- Persistent damage across up to **5 attacks** (like Operations).
- Partial rewards for partial destruction.
- High concentration of Prototype Defenses.
- Rewards Prototype Modules.

### Imitation Game (Friday)
- Persistent damage across multiple attacks.
- Puzzle-style base layouts.

### Mega Crab / Mega Turtle
- Monthly special event (usually last Friday, 54 hours).
- Many stages (100+), persistent damage across attacks.
- Various themes (Gunboat Crab, Proto Crab, etc.).
- Leaderboard.
- Requires HQ 7+.

### Warships
- Separate competitive mode (not on the main map).
- Players build a separate base with Engine Rooms as the target.
- Seasons with unique modifiers.
- Ranked matchmaking.
- Unlocks at HQ 10 (or via Boom Pass).

**Server status:** ❌ Not implemented (except basic handlers for some event messages).

---

## 8. Power Stones & Statues

### Power Stone types

| Element | Source | Statue bonuses |
|---------|--------|----------------|
| Life (Green) | PvP, NPC, some Boss Bases | Resource production (Gold/Wood/Stone/Iron) |
| Ice (Blue) | PvP, NPC | Building health, building damage |
| Magma (Red) | PvP, NPC | Troop damage, troop health |
| Dark (Purple) | Dr. Terror only | Gunboat energy, Power Stone chance, resource reward |

### Power Stone sizes

| Size | Used to create | Salvage returns |
|------|---------------|-----------------|
| Fragment | Idol (weakest) | — |
| Shard | Guardian (medium) | 1 Shard (from Idol) |
| Crystal | Masterpiece (strongest) | 1 Crystal (from Guardian), 7 Power Powder (from Masterpiece) |

### Drop rates
- **Headquarters destroyed**: 25% base chance to drop a Power Stone.
- **Every other building**: 2% base chance per building.
- If a drop occurs: 85% Fragment, 12% Shard, 3% Crystal.
- Dark Statues can boost these chances (multiplicative, e.g., +100% → 50% HQ, 4% other).
- Resource Bases and War Factory drop **no** Power Stones.
- Dr. Terror stages have **guaranteed** Power Stones + additional random drops.

### Statues
- Created at the **Sculptor** (unlocks at HQ 5).
- **7 of a given size** creates the next tier (7 Fragments → Idol, 7 Shards → Guardian, 7 Crystals → Masterpiece).
- **Masterpiece limit**: only one Masterpiece of the same bonus type can be active.
- Same bonus types **stack additively** across Guardian/Idol slots.
- **Power Powder** doubles a statue's effect for a limited duration.

**Server status:** ✅ Basic avatar encoding includes statue data. Drop logic? ❌ Not implemented.

---

## 9. Daily Rewards & Supply Chests

### Daily Reward
- Starts once you reach 25 VP.
- Awarded daily based on your **highest rank** in the last 24 hours.
- Contains resources, Power Stones, Intel, etc.

### Supply Chest
- Every **5 VP earned** = 1 Supply Chest.
- Up to 8 chests can be stored.
- Each chest regenerates in **6 hours**.
- Contains Intel + Trader Ticket + choice of 3 rewards.
- Rewards scale with your rank.

**Server status:** ❌ Not implemented.

---

## 10. Activity Log

The Activity Log (top-left corner of map) records:
- Attacks you made (win/lose).
- Attacks on your base (defense results).
- Resource Base captures/losses.
- New Dive Locations.
- Invasions.

Each entry has an arrow pointing to the relevant island on the map. White arrow = you can interact with it.

**Server status:** ❌ Not implemented (no battle history stored).

---

## 11. Replays

- After a battle, a **replay** is available.
- Replays can be watched from the Activity Log.
- Only the most recent attack on your base is stored? (Limited storage.)

**Server status:** ❌ Not implemented. `HomeBattleReplayDataMessage` serves a static file.

---

## 12. Base Visibility & Online Protection

| State | Can be attacked? |
|-------|-----------------|
| Offline | ✅ Yes |
| Online, <4h cumulative today | ❌ No (immune) |
| Online, >4h cumulative today | ✅ Yes (red timer warning shown) |
| Currently in battle | ❌ No (base locked) |
| 48h+ inactive | ⚠️ Removed from matchmaking pool (but existing map appearances remain) |

The 4-hour timer resets daily at **0:00 GMT**.

**Server status:** ❌ Not implemented.

---

## 13. Complete Battle Sequence (Real Game)

```
ATTACKER                          SERVER                    DEFENDER
--------                          ------                    --------
1. Clear fog / wait for invasion
2. See base on map
3. Scout (optional) ──────────→   Lock loot amount
4. Spend gold, start attack
5.                         ←───  Load defender base snapshot
   [40s deployment phase]
6. Deploy troops, use weapons
   [4-minute battle timer]
   All simulation on client
7. Destroy HQ ──────────────→    Calculate: resources stolen,
   OR time runs out                VP change, Power Stones,
                                   Intel, Supply Chest progress
8.                         ←───  Send battle result to attacker
                                                      │
                                                      ▼
                                              Store replay
                                              Update defender's Activity Log
9. Return home (see results)        (next login) ──→  See battle in log
                                                      Watch replay if desired
```

---

## Summary Table

| Mechanic | Real Boom Beach | This Server |
|----------|----------------|-------------|
| **Matchmaking** | VP-based invasion system (~19min, cap by Radar) | ❌ None |
| **Attack limit** | Unlimited attacks, 5/limit per base at high rank | ❌ None |
| **Attack cost** | Gold (scales with XP level) | ❌ Not deducted |
| **Loot calculation** | Resources = unprotected amount locked at scout | ❌ None (client decides) |
| **VP change** | +2 PvP win, +1 NPC win, -1 defense loss, -1 invasion | ❌ None |
| **Online protection** | 4h immune/day, then vulnerable | ❌ None (always vulnerable) |
| **Defender notification** | Battle log + replay on next login | ❌ None |
| **Defender resource loss** | Unprotected resources + 1 VP | ❌ None (save untouched) |
| **Power Stones** | 25% HQ, 2% other buildings, random | ❌ Not calculated |
| **Supply Chests** | Every 5 VP earned | ❌ None |
| **Resource Bases** | Capture/lose with auto-upgrade defenses | ⚠️ Partial (capture only) |
| **Event cycle** | Weekly: Dr. Terror, War Factory, Hammerman, etc. | ❌ None |
| **Warships** | Separate competitive mode with seasons | ❌ None |
| **Invasions** | Automatic spawns via timer/cap system | ❌ None (static map) |
| **Replays** | Stored battle recordings with UI | ❌ Static file only |
| **Activity Log** | Full attack/defense history on map | ❌ None |
