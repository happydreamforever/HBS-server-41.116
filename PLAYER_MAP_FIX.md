# PlayerMap Encoding Fix

## Problem
The Boom Beach private server's `PlayerMap` encoding caused most explored regions to not appear on the client map. Only the home island (region 0) was visible despite the server correctly tracking explored regions internally.

## Root Cause 1: BOOLEAN Protocol Mismatch
The Supercell protocol reads `BOOLEAN` values as **single bits** (packed), but `AddBool` in `Writer.cs` writes **1 byte** per bool.

- Server writes `AddBool(value)` → 1 byte (e.g., `0x01` or `0x00`)
- Client reads each bool as 1 bit → 150 bools = 150 bits = 19 bytes
- For N regions: server writes N bytes, client reads ceil(N/8) bytes
- Bytes N/8 through N-1 are **misaligned**, causing all fields after the first few bools to be garbage

With 150 regions: server writes 150 bytes, client reads 19 bytes. Remaining 131 bytes corrupt trailing fields.

### Solution: Bit-Packed Bools
Bools are now packed sequentially: for 150 regions, 19 bytes are written with bit 0 = LSB first packing:

```
byte[0] = bit7:6:5:4:3:2:1:0 = regions 7..0
byte[1] = regions 15..8
...
byte[18] = regions 149..144
```

## Root Cause 2: Interleaved vs Separated Layout
The original Encode format must interleave bools and node data:

```
bool[0], node_data[0]..., bool[1], node_data[1]..., ..., bool[N-1], node_data[N-1]..., trailing_fields
```

The bool is written as 1 bit. When a region is explored, the remaining bits in the current byte are flushed (padding to byte boundary), and node data follows immediately. After node data, the next bool starts at the next byte boundary.

Consecutive unexplored regions are packed as sequential bits (8 per byte).

A separated format (all bools first, then all node data) misaligns the node data stream.

## Root Cause 3: EncodeNode Field Layout
`EncodeNode` must write the exact field order and types the client expects. From the earliest working codebase (commit `785d3ab`):

| # | Type | Value |
|---|------|-------|
| 1 | VInt | `regionIndex` |
| 2 | VInt | `nodeIndex` |
| 3 | String | `nodeName` |
| 4-8 | 5x VInt | `0` |
| 9 | VInt | `MapNodeType` (Home=0, Npc=3, etc.) |
| 10 | VInt | `nodeIndex` (repeated) |
| 11 | Bool | `false` |
| 12 | VInt | `0` |
| 13 | VInt | `regionIndex` (repeated) |
| 14 | VInt | `0` |
| 15 | String | `null` |
| 16 | VInt | `0` |

## Files Changed

### `UCS.Logic\PlayerMapState.cs`

**`Encode()`** — rewritten:
- Uses local bit buffer (`bitBuf`, `bitPos`) for bit-packing bools
- Iterates regions 0..N-1, writing 1 explored-bit per region
- On explored region: flushes remaining bits to byte boundary, writes node data immediately (interleaved)
- On unexplored region: packs bit and continues
- Final flush of remaining bits before trailing fields

**`EncodeNode()`** — restored to the original field layout from commit `785d3ab` (16 fields matching client expectations)

**`MapNodeTypeFromName()`** — restored from commit `785d3ab`, maps string node names to the `MapNodeType` enum (Home=0, Npc=3, etc.)

**Removed** unused methods: `GetArrayValue`, `ResolveNpc`, `GetNodeType`, `GetNodeName`, `GetResourceAmount`, `GetRegionCount`, `GetRegion`

## Testing
1. Login with client → map should show all previously explored regions unfogged
2. Explore a new region via the map → region appears as explored after refresh
3. Restart server → persisted explored regions still show correctly
