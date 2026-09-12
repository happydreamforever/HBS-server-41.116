# Map Fog Fix Files

This note lists the server files changed for the map fog / explored-region fix.

## Root cause

After commit `b768a6b` ("fix server map"), the avatar encode was emitting **two** map data blocks in the same byte stream:

1. Static `OwnHomeDataMessage_test3` from `Config/test_values.json` — `"BYTE:1"` separators + full 16-item tile data for every region, all marked visible.
2. Dynamic `EnsurePlayerMapState().Encode(this)` — `AddBool(IsRegionExplored)` per region + 16-item node data only for explored regions.

The static block arrives first and uses a different format than what the native `libg.so` expects. Its `"BYTE:1"` markers and full visibility booleans cause the client to render every region as visible, "overruling" the dynamic region-visibility flags that follow. Result: the entire archipelago is shown with no fog.

The dynamic `PlayerMapState.Encode` (finalized in `94530b6` "fix player map state") is the canonical source of map data — it pulls NPC info from `npcs.csv`, marks each region as explored/not, and only sends 16-item node data for explored regions.

## Files changed for the fog fix

1. `UCS.Logic/ClientAvatar.cs`
   - Removed the static `OwnHomeDataMessage_test3` block from the avatar encode (it conflicted with the dynamic map data).
   - Removed the `MapTileHelper.ApplyFogOfWar` hook (obsolete — fog is now driven by `PlayerMapState`).
   - Avatar encode now emits, in order:
     - `17000014`, `m_vScore`, `17000022`, `Commodity_SelectedHero`
     - `EnsurePlayerMapState().Encode(this)` — the sole map data source
     - `ClientAvatar_end`
   - Still persists and reloads `PlayerMap` state in the avatar JSON save.

   Code change around line 306:

   ```csharp
   list.AddInt(Commodity_SelectedHero);
   list.AddRange(EnsurePlayerMapState().Encode(this));   // ← only map source now
   list.AddRange(TestValueManager.ReadJToken(jObject["ClientAvatar_end"]));
   ```

2. `UCS.Logic.Manager/MapTileHelper.cs`
   - **Deleted.** Was a temporary helper that parsed `regions.csv` and rewrote visibility booleans in the static `OwnHomeDataMessage_test3` array. No longer needed once the static block was removed.

3. `UCS.Logic/PlayerMapState.cs`
   - New file added for persistent player map state.
   - Stores explored regions per player.
   - Seeds initial explored regions from `regions.csv` (regions with `ExplorationOrder == 0` are seeded; r0 falls back if the seeded set would be empty).
   - Encodes the `LogicPlayerMap` binary block expected by the client:
     - For each region: `AddBool(IsRegionExplored)`, then if true, 16-item node data per node
     - Then trailing state: `ExploringRegionIndex`, `ExplorationInProgress`, `MutationCounter`, `PlayerFragmentCount`, `OutpostCount`, `DeepseaMissionTileIndex`, `DeepseaMissionIndex`, `DeepseaMissionProgressA/B/C`, `DeepseaUpgrading`
   - Validates map room level and exploration order before unlocking a region in `TryExploreRegion`.
   - Resolves NPC content via `npcs.csv` keyed off the region's `LevelFile` / `RequiredBaseLevelFile`.

4. `UCS.Packets.Commands.Client/ExploreTileCommand.cs`
   - Calls `Device.Player.Avatar.EnsurePlayerMapState().TryExploreRegion(...)` when the client explores a region.
   - Saves the player state.
   - Resends `24101` (`OwnHomeDataMessage`) so the client receives the refreshed fog / map state.

## Related file changed later, but not part of the fog fix itself

1. `UCS.Packets.Messages.Server/OwnHomeDataMessage.cs`
   - Later adjusted to match the client's `24101` tail layout.
   - This was a startup packet compatibility fix, not the actual fog-of-war logic fix.

## Byte stream layout after the fix

```
[avatar header, resources, data slots, test1, necessary buildings, test2A, test2B]
17000014, m_vScore, 17000022, Commodity_SelectedHero
PlayerMapState.Encode(this):
    for each region i in 0..regionCount-1:
        AddBool(IsRegionExplored(i))
        if true:
            for each node j in 0..LevelCount-1:
                [int, int, string, int,         ← header
                 int, int, int, int, int,        ← resources + tile type
                 int, bool, int, int, int, string, int]  ← details (incl. fog flag)
    ExploringRegionIndex, ExplorationInProgress, MutationCounter,
    PlayerFragmentCount, OutpostCount,
    DeepseaMissionTileIndex, DeepseaMissionIndex,
    DeepseaMissionProgressA, B, C, DeepseaUpgrading
ClientAvatar_end
```

This matches what the native `libg.so` parses for progressive fog. Regions the player has not yet explored are skipped (their `IsRegionExplored` is `false`), so the client renders fog for them.