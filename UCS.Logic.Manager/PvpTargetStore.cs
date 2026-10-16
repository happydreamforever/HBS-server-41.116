using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;

namespace UCS.Logic.Manager;

// Per-player PvP placements on the archipelago: every tile whose regions.csv
// node this server re-encodes as a live enemy player base, and the real saved
// avatar that owns it. Persisted in Saves/pvp_targets.json
//   {"players":{"<uid>":{"tile":512,"tiles":{"512":{"opponent":100003,"destroyed":false},
//                                               "4352":{"opponent":100005,"destroyed":false}}}}}
// because the login blob rebuilds the whole map from regions.csv on every login —
// anything not stored here reverts to the csv face (the try_23 rematch replacement
// had exactly that problem mid-session only).
//
// "tile" is the PRIMARY placement — the designated npc_base island seeded on
// first login (see DefaultTile); "tiles" holds every placement, keyed by tile:
// the primary one plus one entry per explored player_base/player_outpost node
// (regions r11/r13/r17… are full of them; the client's own getNpcForPlayer can
// never bind those nodes — their "layout/playerbase.level" family has no
// IsOutpost rows, so the server alone decides who lives there). Saves from the
// single-tile era ({"tile":512,"opponent":…,"destroyed":…}) migrate on load.
//
// Life cycle per tile: seeded (EnsurePlayer for the primary, EnsureTile for
// player-tile nodes when the region is explored or first encoded) → attacked
// (AttackTileMessage resolves the owner and serves their saved base on the NPC
// battle wire; the confirmed 14101 victory destroys the tile) → the login blob
// encodes it with the -2 destroyed marker in LogicMapNode +0x44, which is what
// makes the client offer "Find new opponent" (598) — RematchMakePlayerCommand
// replaces that tile's opponent here, clearing the flag.
internal static class PvpTargetStore
{
	// Region r2 (ExplorationOrder 2) node 0 — the first base island in exploration
	// order, i.e. the nearest island with a base on it after the home region
	// (r0 is the home itself, r1 holds only treasure).
	internal const int DefaultTile = 512;

	// The single face every regions.csv player_base/player_outpost node carries:
	// player 100003 'ccc'. Live testing showed the client reveals these nodes
	// happily with ONE consistent owner (its local fallback even resolved to
	// 'ccc' on its own), while per-tile random owners read as unrelated names
	// on the map. The designated primary target (DefaultTile) keeps its own
	// random opponent.
	internal const long RegionTileOwner = 100003;

	// Makes sure a REGION player tile carries the fixed face and returns it,
	// normalizing earlier random placements (100019/ffff…) back to 100003 so the
	// whole archipelago shows 'ccc' again after one login. The destroyed flag
	// resets with the owner — the fixed face never arms "Find new opponent"
	// off a stale row.
	public static long EnsureRegionTile(long playerId, int tile)
	{
		if (playerId <= 0 || tile < 0)
		{
			return 0;
		}
		lock (Lock)
		{
			EnsurePlayer(playerId);
			JObject tiles = Entry(playerId)["tiles"] as JObject;
			if (tiles?[tile.ToString()] is JObject row)
			{
				if ((row.Value<long?>("opponent") ?? 0) == RegionTileOwner)
				{
					return RegionTileOwner;
				}
				row["opponent"] = RegionTileOwner;
				row["destroyed"] = false;
				Save();
				Logger.Write($"[PvpTarget] player {playerId}: tile {tile} normalized to the fixed region face {RegionTileOwner} '{OpponentName(RegionTileOwner)}'.");
				return RegionTileOwner;
			}
			tiles[tile.ToString()] = TileEntry(RegionTileOwner, false);
			Save();
			Logger.Write($"[PvpTarget] player {playerId}: tile {tile} carries the fixed region face {RegionTileOwner} '{OpponentName(RegionTileOwner)}'.");
			return RegionTileOwner;
		}
	}


	private static readonly object Lock = new object();
	private static JObject _store;

	private static string Path => "Saves/pvp_targets.json";

	private static JObject Store()
	{
		if (_store != null)
		{
			return _store;
		}
		if (File.Exists(Path))
		{
			_store = JObject.Parse(File.ReadAllText(Path));
		}
		else
		{
			_store = new JObject { ["players"] = new JObject() };
		}
		return _store;
	}

	private static void Save()
	{
		Directory.CreateDirectory("Saves");
		File.WriteAllText(Path, _store.ToString());
	}

	private static JObject Entry(long playerId)
	{
		JObject e = Store()["players"][playerId.ToString()] as JObject;
		// Single-tile era migration: fold the old top-level placement into the
		// per-tile map the first time the entry is touched.
		if (e != null && e["tiles"] == null)
		{
			int tile = e.Value<int?>("tile") ?? -1;
			long opponent = e.Value<long?>("opponent") ?? 0;
			bool destroyed = e.Value<bool?>("destroyed") == true;
			e["tiles"] = tile >= 0 && opponent > 0
				? new JObject { [tile.ToString()] = TileEntry(opponent, destroyed) }
				: new JObject();
			e.Remove("opponent");
			e.Remove("destroyed");
		}
		return e;
	}

	private static JObject TileEntry(long opponent, bool destroyed)
	{
		return new JObject
		{
			["opponent"] = opponent,
			["destroyed"] = destroyed
		};
	}

	private static JObject TileRow(long playerId, int tile)
	{
		JObject e = Entry(playerId);
		return e?["tiles"]?[tile.ToString()] as JObject;
	}

	// Makes sure the player has a target row, seeding the primary placement on
	// first login.
	public static void EnsurePlayer(long playerId)
	{
		if (playerId <= 0)
		{
			return;
		}
		lock (Lock)
		{
			JObject players = (JObject)Store()["players"];
			if (players[playerId.ToString()] != null)
			{
				_ = Entry(playerId); // runs the single-tile migration for old saves
				return;
			}
			long opponent = PickOpponent(playerId);
			players[playerId.ToString()] = new JObject
			{
				["tile"] = DefaultTile,
				["tiles"] = new JObject { [DefaultTile.ToString()] = TileEntry(opponent, false) }
			};
			Save();
			Logger.Write($"[PvpTarget] player {playerId}: seeded tile {DefaultTile} with opponent {opponent} " +
				$"(the nearest attackable island; a real saved avatar).");
		}
	}

	// Makes sure the TILE has an owner and returns it: the placement for a
	// player_base/player_outpost node of an explored region, seeded lazily so
	// regions explored before this store existed (or whose seed was skipped)
	// still encode with a real owner on the next OwnHomeData.
	public static long EnsureTile(long playerId, int tile)
	{
		if (playerId <= 0 || tile < 0)
		{
			return 0;
		}
		lock (Lock)
		{
			EnsurePlayer(playerId);
			JObject e = Entry(playerId);
			JObject tiles = e["tiles"] as JObject;
			if (tiles?[tile.ToString()] is JObject row)
			{
				return row.Value<long?>("opponent") ?? 0;
			}
			// Prefer an owner this player does not already have on another
			// tile, so one archipelago never shows the same rival twice.
			HashSet<long> used = new HashSet<long>();
			foreach (JProperty property in tiles.Properties())
			{
				long usedId = ((JObject)property.Value).Value<long?>("opponent") ?? 0;
				if (usedId > 0)
				{
					used.Add(usedId);
				}
			}
			long opponent = PickOpponent(playerId, used);
			tiles[tile.ToString()] = TileEntry(opponent, false);
			Save();
			Logger.Write($"[PvpTarget] player {playerId}: placed opponent {opponent} '{OpponentName(opponent)}' " +
				$"on tile {tile} (region {tile >> 8}, node {tile & 255}).");
			return opponent;
		}
	}

	public static int TileFor(long playerId)
	{
		lock (Lock)
		{
			return Entry(playerId)?.Value<int?>("tile") ?? -1;
		}
	}

	public static long OpponentFor(long playerId, int tile)
	{
		lock (Lock)
		{
			return TileRow(playerId, tile)?.Value<long?>("opponent") ?? 0;
		}
	}

	public static bool IsDestroyed(long playerId, int tile)
	{
		lock (Lock)
		{
			return TileRow(playerId, tile)?.Value<bool?>("destroyed") == true;
		}
	}

	// A confirmed victory over this player's tile destroys the base: the tile
	// keeps its owner but comes back with the -2 marker, which is what arms the
	// client's "Find new opponent" button after a relogin.
	public static void MarkDestroyed(long playerId, int tile)
	{
		lock (Lock)
		{
			JObject row = TileRow(playerId, tile);
			if (row == null)
			{
				return;
			}
			row["destroyed"] = true;
			Save();
			Logger.Write($"[PvpTarget] player {playerId}: base of opponent {row.Value<long?>("opponent")} on tile " +
				$"{tile} destroyed; the tile offers Find-new-opponent from the next login on.");
		}
	}

	// The confirmed 14101 report names the beaten opponent, not the tile —
	// destroy every placement that opponent owned (normally just one).
	public static void MarkDestroyedWhereOpponent(long playerId, long opponentId)
	{
		lock (Lock)
		{
			JObject tiles = Entry(playerId)?["tiles"] as JObject;
			if (tiles == null)
			{
				return;
			}
			foreach (JProperty property in tiles.Properties())
			{
				JObject row = (JObject)property.Value;
				if ((row.Value<long?>("opponent") ?? 0) == opponentId && row.Value<bool?>("destroyed") != true)
				{
					row["destroyed"] = true;
					Logger.Write($"[PvpTarget] player {playerId}: base of opponent {opponentId} on tile " +
						$"{property.Name} destroyed; the tile offers Find-new-opponent from the next login on.");
				}
			}
			Save();
		}
	}

	// The Find-new-opponent loop: swap in another real saved avatar and bring the
	// base back alive, both mid-session (AddMapTileCommand) and on disk. The
	// primary "tile" pointer only rides along for a brand-new entry — replacing
	// a non-primary tile must not move it.
	public static void ReplaceOpponent(long playerId, int tile, long newOpponentId)
	{
		lock (Lock)
		{
			JObject players = (JObject)Store()["players"];
			JObject e = Entry(playerId);
			if (e == null)
			{
				e = new JObject { ["tile"] = tile, ["tiles"] = new JObject() };
				players[playerId.ToString()] = e;
			}
			(e["tiles"] as JObject)[tile.ToString()] = TileEntry(newOpponentId, false);
			Save();
			Logger.Write($"[PvpTarget] player {playerId}: tile {tile} now belongs to opponent {newOpponentId} (alive).");
		}
	}

	// A random REAL saved avatar other than the requester, mirroring
	// RematchMakePlayerCommand's picker. Ids below 100000 are system shells
	// ("Commander"); the requester's own id is the single-account mirror
	// fallback.
	public static long PickOpponent(long excludeId)
	{
		return PickOpponent(excludeId, null);
	}

	// Same picker, but skips ids the player already owns on another tile when
	// that still leaves a choice.
	public static long PickOpponent(long excludeId, HashSet<long> alreadyUsed)
	{
		List<long> candidates = new List<long>();
		List<long> fallback = new List<long>();
		string dir = "Saves/pp";
		if (Directory.Exists(dir))
		{
			foreach (string file in Directory.GetFiles(dir, "*.json"))
			{
				string name = System.IO.Path.GetFileNameWithoutExtension(file);
				if (long.TryParse(name, out long id) && id >= 100000 && id != excludeId)
				{
					fallback.Add(id);
					if (alreadyUsed == null || !alreadyUsed.Contains(id))
					{
						candidates.Add(id);
					}
				}
			}
		}
		if (candidates.Count > 0)
		{
			return candidates[new Random().Next(candidates.Count)];
		}
		if (fallback.Count > 0)
		{
			return fallback[new Random().Next(fallback.Count)];
		}
		return excludeId;
	}

	// The owner's level and victory points straight out of the pp save — the
	// TileLevel/VictoryPoint fields of the reveal's AddMapTileCommand.
	public static void OpponentProfile(long opponentId, out int level, out int victoryPoints)
	{
		level = 1;
		victoryPoints = 0;
		string file = $"Saves/pp/{opponentId}.json";
		if (!File.Exists(file))
		{
			return;
		}
		try
		{
			JObject json = JObject.Parse(File.ReadAllText(file));
			level = json.Value<int?>("Level") ?? 1;
			victoryPoints = json.Value<int?>("VictoryPoint") ?? 0;
		}
		catch
		{
		}
	}

	// The display name straight out of the pp save, without loading a full
	// avatar. The pp saves key the name "PlayerName"; "avatar_name" is the
	// older spelling some saves may still carry.
	public static string OpponentName(long opponentId)
	{
		string file = $"Saves/pp/{opponentId}.json";
		if (!File.Exists(file))
		{
			return "Player " + opponentId;
		}
		try
		{
			JObject json = JObject.Parse(File.ReadAllText(file));
			return json.Value<string>("PlayerName")
				?? json.Value<string>("avatar_name")
				?? ("Player " + opponentId);
		}
		catch
		{
			return "Player " + opponentId;
		}
	}
}
