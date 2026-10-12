# Walls on the homebase (branch `fix/homebase-wall`)

Research + `/wall` cheat, 2026-10-11. Question: how can the server/client
show a wall on the homebase?

## TL;DR

Nothing is broken — walls are simply **dormant content** in this data set.
The building exists, the art exists, every generic code path accepts it, but
no stock layout, no save, and no shop ever places it. `/wall x1 y1 x2 y2`
now places them at runtime; the client renders them as barbed wire with no
client-side change.

## The data

- `buildings.csv` named row **"Wall"** = `Datas[19]` → **global id 1000019**
  (gid law: `Data.Id = 1000000 * tableIndex + 0-based named-row index`;
  anchors: HQ=1000000, Artifact Workshop=1000011 (`artifact_prod` in
  BuyBuildingCommand), Boat=1000017 (`boat_index`), Wall=1000019,
  Guard Tower=1000020).
- Client and server `buildings.csv` are row-order identical and the Wall row
  is byte-identical: `BuildingClass=Wall`, `TownHallLevel=3`, `Width=Height=1`,
  `BuildCost=0`, `Hitpoints=0`, `RegenTime=20`, SWF `sc/in-game.sc`,
  `ExportName=barbwire_lvl1_0` (the art exists), `Passable` unset
  (impassable → blocks ground troops).
- **No level rows** (LevelCount 1) → every entry uses `"lvl": 0`, the same
  one-level convention as the statues (`Common Artifact` etc.), which already
  sit on kkk's base and render fine.
- `building_classes.csv` row `Wall`: **`CanBuy=false`** (with
  `ShopCategoryDefense=true`). That is why the shop never offers walls —
  retail Boom Beach home bases have no buildable walls; the row exists for
  scripted bases.
- Zero usages of gid 1000019 anywhere: no `Gamefiles/level/**` layout, no
  save, no NPC base. (The `{"data":1000020}` entries in NPC layouts are Guard
  Towers, not walls — that was an off-by-one in an earlier mapping.)

## Why every server path is safe with lvl-0 wall entries

| Path | Why it holds |
|---|---|
| `BuyBuildingCommand` | writes `lvl:0`; `XpGain[0]` = 0 (empty column loads as 0) |
| `MoveBuildingCommand` | `Width[0]`/`Height[0]` exist (Wall fills both = 1) |
| `HomeBaseManager.UpgradeToMax` | `lvl = LevelCount-1 = 0` for Wall |
| `TickTimers` | only touches timer fields walls never carry |
| `ProcessHomeBase` filter | only special-cases 1000150/1000170-1000180/1000220-29 |
| `SaveLayoutCommand` | writes `l<idx>x/y` for every entry on layout save, so walls gain layout slots automatically |

The home JSON travels verbatim (`OwnHomeDataMessage` Layout string), so the
client's generic building renderer handles the rest from the CSV row.

## What this branch adds

- `UCS.Logic.Manager/WallPlacer` — pure home-JSON helper:
  `PlaceWalls` (inclusive rectangle perimeter; degenerates to a line/dot;
  skips occupied tiles, caps at 300 per call), `ClearWalls`,
  `CollectOccupiedTiles` (footprint-aware occupied set).
- `HB_CheatMessage`:
  - **`/wall <x1> <y1> <x2> <y2>`** — places walls along the rectangle
    perimeter, persists, re-sends `OwnHomeDataMessage` (same refresh pattern
    as `/place`), logs. Occupied tiles (any building footprint via
    `BuildingFootprint`, obstacles/decos/traps 1x1) are skipped.
  - **`/wallclear`** — removes every wall entry.
- Tests: 15 new checks in `tests/LayoutCommands.Tests` (footprint expansion,
  perimeter counts, distinct corners, occupied-skip, degenerate line/dot,
  corner normalization, cap, clear/re-place). Suite: 47 checks.

## How to invoke

The `/wall` cheat rides message **14315 ChatToAllianceStream** — any Task-Force
chat text starting with `/` is forwarded to `HB_CheatMessage` (24315). No
14315 has ever arrived from this modded client (checked every server log), so
the branch also adds **server-console** twins that work regardless of client
UI (ParserThread console cases, like `/op`):

- `/wall <playerId> <x1> <y1> <x2> <y2>` — online players get a live
  `OwnHomeDataMessage` refresh + feedback; offline players get a direct
  save-file edit (visible on next login).
- `/wallclear <playerId>` — same two paths, removes every wall.

Diagnostic notes from the first live test (2026-10-11): `Command 19 has not
been handled.` in the log is **not** chat — it is the client echoing the
server's own 24111/type-19 resource-grant command (the automated
ResourceGrantTest on login) back inside its next ExecuteCommandsMessage; the
server skips it harmlessly. And `Unknown command, type "/help"...` is the
console admin loop (ParserThread) — before this branch it knew no `wall`.

## Alternative paths

- **Shop route — IMPLEMENTED on the client branch** (`fix/homebase-wall` @
  52fc864): three client-CSV edits make the shop offer the wall, no libg
  change. (1) `building_classes.csv` Wall row `CanBuy` false→true (the same
  flip the parked `building_classes(all_buildings).csv` ships); (2) the
  buildings.csv Wall row gets its retail strings, which already sit in
  texts.csv — `TID_BUILDING_WALL` ("Barbed Wire"/铁丝网, texts.csv:5065),
  `TID_WALL_INFO` (full description, texts.csv:2931), `TID_WALL` (texts.csv
  :2930); (3) `townhall_levels.csv` gains a `Wall` build-count column
  (0,0,99,… — unlock HQ3 to match the row's TownHallLevel=3, cap 99 as in the
  all_buildings variant). The shop reads the count column for per-HQ
  availability, which is why the Wall had to be absent from every shop: no
  class CanBuy, no TID, no count column. Server side needs nothing —
  `BuyBuildingCommand` does no limit validation and already writes lvl-0
  wall entries, and `useCustomPatch=false` so the fingerprint mismatch from
  editing client CSVs is never checked. The wall builds instantly
  (BuildTime 0 → clamped to 1s) and is free (BuildCost 0).
- **Offline save edit**: stop the server, append
  `{"data":1000019,"lvl":0,"x":..,"y":..}` to `Saves/level/<id>.json`
  `buildings` (l-keys optional — the next layout save adds them).
- **`/place <x> <y> 1000019`** already worked before this branch (one wall
  per call, no occupied-tile check).

## Manual test recipe

1. Start the server, log in, then in the **server console** type
   `/wall 100026 20 14 30 26` (a perimeter around kkk's HQ at 23,17 —
   adjust to a free rectangle): the console should report `已为在线玩家
   100026 放置 N 面墙`, the base refreshes with barbed wire on the perimeter.
   (Or `/wall 20 14 30 26` in Task-Force chat, if that chat is reachable.)
2. Move a wall in the editor, save a layout (l-keys appear), relogin — walls
   persist. `/wallclear 100026` removes them all.
3. Watch an attack on the walled base (`/visitp`, PvP tile): walls die to a
   single hit (`Hitpoints=0`) and should block ground pathing before that.
