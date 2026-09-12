# PlayerMap Encode Fix

## Problem

The server's `PlayerMapState.Encode()` produced a byte stream that the client's
`LogicPlayerMap::decode()` (at `0x002f11f0` in `libg.so`) could not parse
correctly when regions were explored non-sequentially (e.g., regions 0,1,5,6
visible, 2,3,4,7,8 invisible). The format only accidentally worked for
sequential exploration (0,1,2,3,4...).

## Root Cause

Three structural mismatches between the server's encoding and the client's
expected `LogicPlayerMap`/`LogicMapRegion`/`LogicMapNode` binary format:

### 1. Missing structural prefixes

The client expects a structured hierarchy with VInt-prefixed counts and
indices:

| What | Server (old) | Client expects |
|---|---|---|
| Region count | Not sent | `AddVInt(regionCount)` at start |
| Region index | Not sent (implicit by position) | `AddVInt(regionIndex)` per region |
| Node count | Not sent (implicit from CSV) | `AddVInt(nodeCount)` per explored region |
| Region trailing metadata | Not sent | 2× `AddVInt(0)` per region |

Without these prefixes, the client's `ByteStream::readVInt()` consumed raw
boolean bytes or node-data bytes as VInt counts, causing the parser to lose
sync with the stream.

### 2. Wrong integer encoding

The server used `AddInt()` (fixed 4-byte big-endian) for all integer fields.
The client's `ByteStream::readVInt()` reads variable-length integers:

| Value | `AddInt` (old) | `AddVInt` (fixed) |
|---|---|---|
| 0 | `00 00 00 00` (4 bytes) | `00` (1 byte) |
| -1 | `FF FF FF FF` (4 bytes) | `3F` (1 byte) |
| 127 | `00 00 00 7F` (4 bytes) | `7F` (1 byte) |
| 150 | `00 00 00 96` (4 bytes) | `96 01` (2 bytes) |

Fixed ints padded with leading zero bytes leaked surplus zeros into
subsequent VInt reads, causing a desync that only aligned by coincidence with
sequential exploration.

### 3. Node-level field ordering

`EncodeNode` wrote 16 fields per node. The field order and encoding
(`AddInt` vs `AddVInt`) did not match the client's `LogicMapNode::decode()`
(at `0x002eea8a`). The corrected encoding now writes the node index and type
first, matching the client's read order.

## Changes Made

**File:** `UCS.Logic/PlayerMapState.cs`

### `Encode()` method (line 99)

Old format:
```
for each region i in 0..regionCount-1:
    AddBool(isExplored)
    if explored:
        for each node j:
            node data (fixed ints)
trailing metadata (fixed ints)
```

New format:
```
AddVInt(regionCount)
for each region i in 0..regionCount-1:
    AddVInt(i)              // region index
    AddBool(isExplored)
    if !isExplored:
        AddVInt(0)          // region VP placeholder
        AddVInt(0)          // region customData placeholder
        continue
    AddVInt(nodeCount)
    for each node j:
        EncodeNode (VInts)
    AddVInt(0)              // region VP placeholder
    AddVInt(0)              // region customData placeholder
trailing metadata (VInts)
```

### `EncodeNode()` method (line 249)

Old (16 fields, `AddInt`):
```
AddInt(0)                     // unknown
AddInt(npcGlobalId)
AddString(name)
AddInt(resource0..4) ×5
AddInt(nodeType)
AddInt(-1)
AddBool(false)
AddInt(0)
AddInt(-1)
AddInt(0)
AddString("")
AddInt(0)
```

New (14 fields, `AddVInt` where appropriate):
```
AddVInt(nodeIndex)            // node index (0..LevelCount-1)
AddVInt(nodeType)             // 0=home, 3=npc_base, 4=outpost, 6=treasure, etc.
AddVInt(npcGlobalId)          // NPC data reference
AddString(name)               // NPC name (or empty)
AddVInt(0)                    // level placeholder
AddVInt(resource0..4) ×5      // resource bundle amounts
AddVInt(-1)                   // unknown
AddBool(false)                // node fog flag
AddVInt(0)                    // custom data 1
AddVInt(-1)                   // custom data 2
AddVInt(0)                    // VP
AddString("")                 // name field (duplicate?)
AddVInt(0)                    // loot state
```

### Trailing metadata (lines 126-136)

All `AddInt` calls changed to `AddVInt`:

| Field | Old | New |
|---|---|---|
| ExploringRegionIndex | `AddInt` | `AddVInt` |
| ExplorationInProgress | `AddBool` | `AddBool` (unchanged) |
| MutationCounter | `AddInt` | `AddVInt` |
| PlayerFragmentCount | `AddInt` | `AddVInt` |
| OutpostCount | `AddInt` | `AddVInt` |
| DeepseaMissionTileIndex | `AddInt` | `AddVInt` |
| DeepseaMissionIndex | `AddInt` | `AddVInt` |
| DeepseaMissionProgressA | `AddInt` | `AddVInt` |
| DeepseaMissionProgressB | `AddInt` | `AddVInt` |
| DeepseaMissionProgressC | `AddInt` | `AddVInt` |
| DeepseaUpgrading | `AddBool` | `AddBool` (unchanged) |

## Client-Side Verification

The expected wire format matches the function sizes in `libg.so`:

| Client function | Size | What it reads |
|---|---|---|
| `LogicPlayerMap::decode` | 260 bytes | VInt regionCount, loop over `LogicMapRegion::decode`, trailing metadata VInts |
| `LogicMapRegion::decode` | 240 bytes | VInt regionIndex, Bool explored, VInt nodeCount, loop over `LogicMapNode::decode`, VInt VP, VInt customData |
| `LogicMapNode::decode` | 226 bytes | VInt nodeIndex, VInt nodeType, data reference, string name, VInt level, position VInts, VInt loot state, VInts customData1/2, VInt VP, string name2, loot bundle ref, Bool flags |

## Testing

Verify both scenarios after the fix:

1. **Sequential exploration:** Explore regions 0,1,2,3,... in order. Each
   explore clears fog and shows the node correctly.

2. **Non-sequential / skip exploration:** Explore regions 0,1,5,6 (skipping
   2,3,4). The visible regions should display correctly with fog remaining
   on 2,3,4,7,8.
