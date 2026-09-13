# Co-op and Trader rewards

This branch implements the Boom Beach 30.125 client behavior for operation/co-op
reward ships and the Trader submarine.

## Co-op reward ships

`ClientCoopRewardCalculator` reproduces the client calculation for resource ships
with `rewardtype = 2`, including the signed xorshift RNG, forced first Diamond card,
duplicate retry behavior, integer formulas, resource unlocks, and the 67% operation
multiplier.

`CoopRewardShipService` gives each serialized ship the same load-order object ID the
client uses. Command 534 validates that ID and the selected card, regenerates the
three client-visible cards, grants the chosen resource, removes the exact ship, and
persists the home and avatar.

The operation-completion layer creates a reward ship with:

```csharp
CoopRewardShipService.AddAndPersist(
	recipientLevel,
	new CoopRewardShipSpec(
		Score: rewardDepth,
		Seed: CoopRewardShipService.CreatePersistedSeed(),
		XpLevel: recipientLevel.Avatar.AvatarLevel,
		CoopMultiplierPercent: participationPercent,
		AllianceId: recipientLevel.Avatar.AllianceId,
		MissionId: completedMissionId));
```

The seed must be generated once when the ship is created and retained in its `cap`
field. Generating it again during collection changes the three cards.

The pinned `npcs.csv` has zero loot for every real row, so the current closest-NPC
loot contribution is zero. Update `ResolveClosestNpcLoot` if that data changes.

## Trader

The server implements client commands 529 and 587 and server commands 17 and 18.
It also fixes the 24111 wrapper trailer and encodes the counted Trader commodity
slots `17000023..17000051` in the avatar.

Shop purchases resolve directly from `Gamefiles/csv/offers.csv`. The resolver scans
the chosen set backward and selects the highest row whose one-based HQ requirement
fits the visit's zero-based HQ snapshot and whose two resources are unlocked. The
server persists the cost, one configured reward, and purchase counter atomically.

Crates use command 17 to send every awarded `(resourceGlobalId, amount)` pair. The
client contains no original crate loot table or selection function, so
`TraderCrateRewardGenerator` is an explicit private-server policy. Its weights and
amounts can be replaced later without changing the protocol implementation.

The visit schedule is also server-owned. This implementation uses 72 hours present,
24 hours away, one free crate per visit, three Tickets for later openings, and a
deterministic offer set based on player ID and visit start.

## Validation

Run:

```bash
dotnet build HBS.csproj
dotnet test tests/HBS.IntegrationTests/HBS.IntegrationTests.csproj
```

`TraderServerTests` locks down the exact command 17/18 payloads, the single Boolean
24111 trailer, the counted commodity block, and offer-row resolution.
`ClientCoopRewardCalculatorTests` contains the known native/capture vectors and the
locked-resource case.
