using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;

namespace UCS.Logic.Manager;

// Per-player PvP target on the archipelago: the tile whose regions.csv node this
// server re-encodes as a live enemy player base, and the real saved avatar that
// owns it. Persisted in Saves/pvp_targets.json
//   {"players":{"<uid>":{"tile":512,"opponent":100003,"destroyed":false}}}
// because the login blob rebuilds the whole map from regions.csv on every login —
// anything not stored here reverts to the csv face (the try_23 rematch replacement
// had exactly that problem mid-session only).
//
// Life cycle: LoadOrCreate seeds a fresh entry (nearest attackable island, a real
// saved opponent) → the player attacks it (AttackPlayerCommand 14106 arms a PvP
// pending battle; a confirmed 14101 CGT report with Won==1 destroys it) → the
// login blob then encodes the tile with the -2 destroyed marker in LogicMapNode
// +0x44, which is what makes the client offer "Find new opponent" (598) —
// RematchMakePlayerCommand replaces the opponent here, clearing the flag.
internal static class PvpTargetStore
{
	// Region r2 (ExplorationOrder 2) node 0 — the first base island in exploration
	// order, i.e. the nearest island with a base on it after the home region
	// (r0 is the home itself, r1 holds only treasure).
	internal const int DefaultTile = 512;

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
		return Store()["players"][playerId.ToString()] as JObject;
	}

	// Makes sure the player has a target row, seeding one on first login.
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
				return;
			}
			long opponent = PickOpponent(playerId);
			players[playerId.ToString()] = new JObject
			{
				["tile"] = DefaultTile,
				["opponent"] = opponent,
				["destroyed"] = false
			};
			Save();
			Logger.Write($"[PvpTarget] player {playerId}: seeded tile {DefaultTile} with opponent {opponent} " +
				$"(the nearest attackable island; a real saved avatar).");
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
			JObject e = Entry(playerId);
			return e != null && e.Value<int?>("tile") == tile ? e.Value<long?>("opponent") ?? 0 : 0;
		}
	}

	public static bool IsDestroyed(long playerId, int tile)
	{
		lock (Lock)
		{
			JObject e = Entry(playerId);
			return e != null && e.Value<int?>("tile") == tile && e.Value<bool?>("destroyed") == true;
		}
	}

	// A confirmed victory over this player's target destroys the base: the tile
	// keeps its owner but comes back with the -2 marker, which is what arms the
	// client's "Find new opponent" button after a relogin.
	public static void MarkDestroyed(long playerId, int tile)
	{
		lock (Lock)
		{
			JObject e = Entry(playerId);
			if (e == null || e.Value<int?>("tile") != tile)
			{
				return;
			}
			e["destroyed"] = true;
			Save();
			Logger.Write($"[PvpTarget] player {playerId}: base of opponent {e.Value<long?>("opponent")} on tile " +
				$"{tile} destroyed; the tile offers Find-new-opponent from the next login on.");
		}
	}

	// The Find-new-opponent loop: swap in another real saved avatar and bring the
	// base back alive, both mid-session (AddMapTileCommand) and on disk.
	public static void ReplaceOpponent(long playerId, int tile, long newOpponentId)
	{
		lock (Lock)
		{
			JObject players = (JObject)Store()["players"];
			JObject e = Entry(playerId);
			if (e == null)
			{
				e = new JObject { ["tile"] = tile };
				players[playerId.ToString()] = e;
			}
			e["tile"] = tile;
			e["opponent"] = newOpponentId;
			e["destroyed"] = false;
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
		List<long> candidates = new List<long>();
		string dir = "Saves/pp";
		if (Directory.Exists(dir))
		{
			foreach (string file in Directory.GetFiles(dir, "*.json"))
			{
				string name = System.IO.Path.GetFileNameWithoutExtension(file);
				if (long.TryParse(name, out long id) && id >= 100000 && id != excludeId)
				{
					candidates.Add(id);
				}
			}
		}
		if (candidates.Count == 0)
		{
			return excludeId;
		}
		return candidates[new Random().Next(candidates.Count)];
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
