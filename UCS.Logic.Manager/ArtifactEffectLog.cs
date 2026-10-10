using System;
using System.Text;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Logic;

namespace UCS.Logic.Manager;

// Login log of every statue ("artifact") the account owns and the effect each one is
// currently giving, printed the way the 30.125 client displays them —
// e.g. "Resource Production +4%", "Gunboat energy +17%".
//
// The client's own law (mirrored by ClientAvatar.refreshArtifactBoosts, which fills the
// ArtifactBoosts DataSlots the battle code reads — try_13):
//
//   placed statue building JSON   "artifact": { "a", "b", "t" }
//     a = bonus type = artifact_bonuses.csv row, 0-based (0=Gold … 10=ArtifactDrop,
//         11=AllResources); the avatar slot the client aggregates into is 30000000+a
//     b = the statue's rolled boost percentage (artifacts.csv BoostPercentage,
//         Common 3/4/5, Rare 6..10, Epic 12..25)
//     t = > 0 while the statue is powder-boosted → the effect counts DOUBLE (b × 2)
//
// The labels are the client's own strings for artifact_bonuses.csv's TID column
// (TID_BOOST_GOLD "Gold production" … TID_BOOST_ALL "Resource Production", texts.csv).
// Statue tier/element comes from the building gid (buildings.csv named rows 1000012..47).
// Nothing here changes any state — the boosts themselves were already computed by
// refreshArtifactBoosts; this is read-only reporting, kkk only (LoadoutCost precedent).
internal static class ArtifactEffectLog
{
	private const long TestPlayerId = ClientAvatar.HammermanTestPlayerId;

	// artifact_bonuses.csv rows 0..11 → the client's English texts (TID_BOOST_* column).
	private static readonly string[] BonusNames =
	{
		"Gold production",     // 0  BoostGold          (Standard/Life statues)
		"Wood production",     // 1  BoostWood
		"Stone production",    // 2  BoostStone
		"Iron production",     // 3  BoostMetal
		"Troop health",        // 4  BoostTroopHP       (Fire statues)
		"Building health",     // 5  BoostBuildingHP    (Ice statues)
		"Troop damage",        // 6  BoostTroopDamage   (Fire statues)
		"Building damage",     // 7  BoostBuildingDamage(Ice statues)
		"Gunboat energy",      // 8  BoostGunshipEnergy (Dark statues)
		"Resource reward",     // 9  BoostLoot          (Dark statues)
		"Power Stone chance",  // 10 BoostArtifactDrop  (Dark statues)
		"Resource Production"  // 11 BoostAllResources  (Standard/Life statues)
	};

	// buildings.csv named rows: the twelve placeable statues (tier × element).
	private static string StatueName(int gid) => gid switch
	{
		1000012 => "Common Artifact (Life)",
		1000013 => "Rare Artifact (Life)",
		1000014 => "Epic Artifact (Life)",
		1000039 => "Common Artifact (Ice)",
		1000040 => "Rare Artifact (Ice)",
		1000041 => "Epic Artifact (Ice)",
		1000042 => "Common Artifact (Fire)",
		1000043 => "Rare Artifact (Fire)",
		1000044 => "Epic Artifact (Fire)",
		1000045 => "Common Artifact (Dark)",
		1000046 => "Rare Artifact (Dark)",
		1000047 => "Epic Artifact (Dark)",
		_ => $"building {gid}"
	};

	private static string BonusLabel(int a) =>
		(a >= 0 && a < BonusNames.Length) ? BonusNames[a] : $"bonus#{a}";

	private static bool IsStatueGid(int gid) =>
		gid == 1000012 || gid == 1000013 || gid == 1000014 ||
		(gid >= 1000039 && gid <= 1000047);

	public static void Log(HomeBaseManager home, ClientAvatar avatar, string when)
	{
		if (avatar == null || home?.jsonObject == null || avatar.UserID != TestPlayerId)
		{
			return;
		}
		try
		{
			JArray buildings = (JArray)home.jsonObject["buildings"];
			if (buildings == null)
			{
				return;
			}

			int[] totals = new int[BonusNames.Length];
			int placed = 0;
			Logger.Write("[ArtifactEffect] kkk (" + when + "): statues and their effects " +
			             "(powder-boosted statues count double)");

			for (int i = 0; i < buildings.Count; i++)
			{
				if (!(buildings[i] is JObject b) || b["artifact"] == null)
				{
					continue;
				}
				JObject art = (JObject)b["artifact"];
				int a = art.Value<int?>("a") ?? -1;
				int boost = art.Value<int?>("b") ?? 0;
				int t = art.Value<int?>("t") ?? 0;
				bool boosted = t > 0;
				int effective = boosted ? boost * 2 : boost;
				int gid = b.Value<int?>("data") ?? 0;
				int x = b.Value<int?>("x") ?? -1;
				int y = b.Value<int?>("y") ?? -1;
				if (a >= 0 && a < totals.Length)
				{
					totals[a] += effective;
				}
				placed++;
				string suffix = boosted ? $"  (powder-boosted, +{boost}% base, t={t})" : "";
				Logger.Write($"[ArtifactEffect]   {StatueName(gid)} at ({x},{y}): " +
				             $"{BonusLabel(a)} +{effective}%" + suffix);
			}

			// The sculptor: the statue being produced (rolled bonus already fixed).
			// "id" is only present while a real production runs — after placing/storing,
			// BuyBuildingCommand leaves a=0/b=0 behind but drops id, so an id-less prod
			// slot is EMPTY (seen once as "building 0 producing Gold production +0%").
			for (int i = 0; i < buildings.Count; i++)
			{
				if (!(buildings[i] is JObject b) || b.Value<int?>("data") != 1000011 ||
				    b["artifact_prod"] == null ||
				    !IsStatueGid(b["artifact_prod"].Value<int?>("id") ?? 0))
				{
					continue;
				}
				JObject prod = (JObject)b["artifact_prod"];
				int a = prod.Value<int>("a");
				int boost = prod.Value<int?>("b") ?? 0;
				int remaining = prod.Value<int?>("t") ?? 0;
				int gid = prod.Value<int?>("id") ?? 0;
				Logger.Write($"[ArtifactEffect]   sculptor: {StatueName(gid)} producing " +
				             $"{BonusLabel(a)} +{boost}% " +
				             (remaining > 0 ? $"({remaining}s left)" : "(ready to store)"));
			}

			// The storage shelf: finished statues kept out of the base (aK/bK/idK triples).
			for (int i = 0; i < buildings.Count; i++)
			{
				if (!(buildings[i] is JObject b) || b.Value<int?>("data") != 1000075 ||
				    b["artifact_storage"] == null)
				{
					continue;
				}
				JObject store = (JObject)b["artifact_storage"];
				int count = store.Count / 3;
				for (int k = 0; k < count; k++)
				{
					if (store[$"a{k}"] == null)
					{
						continue;
					}
					int a = store.Value<int>($"a{k}");
					int boost = store.Value<int?>($"b{k}") ?? 0;
					int gid = store.Value<int?>($"id{k}") ?? 0;
					Logger.Write($"[ArtifactEffect]   storage: {StatueName(gid)} " +
					             $"{BonusLabel(a)} +{boost}% (stored)");
				}
			}

			// Totals = exactly what the client applies (the ArtifactBoosts slots).
			var sb = new StringBuilder();
			for (int a = 0; a < totals.Length; a++)
			{
				if (totals[a] != 0)
				{
					sb.Append(sb.Length == 0 ? "" : ", ").Append($"{BonusLabel(a)} +{totals[a]}%");
				}
			}
			Logger.Write($"[ArtifactEffect] {placed} statue(s) placed; totals applied by the client: " +
			             (sb.Length == 0 ? "none" : sb.ToString()));
		}
		catch (Exception e)
		{
			Logger.Write($"[ArtifactEffect] failed: {e.Message}");
		}
	}
}
