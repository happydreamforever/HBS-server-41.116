using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UCS.Database;

namespace UCS.Logic;

// Byte-exact C# mirror of the client's megabase ("super crab") reward
// pipeline from libg.so (armeabi-v7a):
//   LogicRewardUtil::getMegabaseReward        0x2fc501  (whole pipeline)
//   getMegabaseArtifactType                   0x2fcced  Random(31*level+seed).nextInt(4)+1
//   getRewardAmount / getArtifactRewardAmount 0x2fcd3d / 0x2fd37b
//   getBasicResourceRewardAmount              0x2fd39d  700*trunc(100x^3/(x^3+5000)) + 1000x + 3000
//   mergeArtifactsRewards                     0x2fd031  7 pieces -> 1 of the next tier
//   reduceRewardsAccuracy                     0x2fd1c3  floor to 10*1000^m granularity
//   Random::next / nextInt                    0x3a3a38 / 0x3a3af2  (xorshift32, |s| % bound)
// The client runs this in LogicLevel::lootMegabase (0x2edd0f) the moment the
// megabase falls, with level = the level json's "rewardsLevel" and seed = its
// "generation_seed" (LogicLevel[0x154]/[0x14c], filled by setHome 0x2e85cc).
// Live-verified: octobase.json (rewardsLevel 20, generation_seed 62401) gives
// Gold 740000, Wood 340000, Stone 170000, Iron 220000, Intel 2,
// Ice Shard 1, Field Capacitor 1 — the exact win screen the player saw.
internal static class MegabaseRewards
{
    internal enum Kind
    {
        Basic,
        Piece,
        PowerStone,
        ProtoPart,
        Diamonds,
        Intel
    }

    internal sealed class Slot
    {
        internal readonly Kind Kind;
        internal readonly string Name;
        internal readonly int ArtifactType; // pieces: 1 life, 2 ice, 3 fire, 4 dark
        internal readonly int ArtifactTier; // pieces: 1 fragment, 2 shard, 3 crystal
        internal int Amount;

        internal Slot(Kind kind, string name, int amount, int artifactType = 0, int artifactTier = 0)
        {
            Kind = kind;
            Name = name;
            Amount = amount;
            ArtifactType = artifactType;
            ArtifactTier = artifactTier;
        }
    }

    // Display names mirror texts.csv: TID_PROTOPART1..4 and the artifact
    // piece names (set 2 tier 2 = "Ice Shard", part 4 = "Field Capacitor").
    private static readonly string[] ArtifactSets = { "Life", "Ice", "Fire", "Dark" };
    private static readonly string[] PieceTiers = { "Fragment", "Shard", "Crystal" };
    private static readonly string[] ProtoPartNames = { "Critical Fuse", "Complex Gear", "Power Rod", "Field Capacitor" };

    // Random::next — xorshift32, all mod 2^32 (int wraps unchecked).
    private static int Next(ref int state)
    {
        unchecked
        {
            if (state == 0)
            {
                state = -1;
            }
            state ^= state << 13;
            state ^= state >> 17; // arithmetic shift, int is signed
            state ^= state << 5;
            return state;
        }
    }

    // Random::nextInt(bound): bound < 1 returns 0 WITHOUT consuming; else
    // consume one step and take |state| % bound.
    private static int NextInt(ref int state, int bound)
    {
        if (bound < 1)
        {
            return 0;
        }
        int s = Next(ref state);
        unchecked
        {
            return (s < 0 ? -s : s) % bound;
        }
    }

    private static int SqrtFloor(int x)
    {
        return (int)Math.Floor(Math.Sqrt(x));
    }

    private static int BasicRewardAmount(int x)
    {
        unchecked
        {
            int x3 = x * x * x;
            return 700 * ((100 * x3) / (x3 + 5000)) + 1000 * x + 3000;
        }
    }

    private static void AddReward(List<Slot> reward, Slot add)
    {
        foreach (Slot s in reward)
        {
            if (s.Kind == add.Kind && s.Name == add.Name)
            {
                s.Amount += add.Amount;
                return;
            }
        }
        reward.Add(add);
    }

    private static Slot PieceSlot(int artifactSet, int tier, int amount)
    {
        return new Slot(Kind.Piece, ArtifactSets[artifactSet - 1] + " " + PieceTiers[tier - 1],
            amount, artifactSet, tier);
    }

    private static void MergeArtifacts(List<Slot> reward)
    {
        // 7 pieces of a tier become 1 of the next tier; appended slots are
        // revisited in the same pass, so a cascade still merges upward.
        int i = 0;
        while (i < reward.Count)
        {
            Slot s = reward[i];
            if (s.Kind == Kind.Piece && s.ArtifactTier <= 2 && s.Amount >= 7)
            {
                int upgraded = s.Amount / 7;
                s.Amount %= 7;
                AddReward(reward, PieceSlot(s.ArtifactType, s.ArtifactTier + 1, upgraded));
            }
            i++;
        }
    }

    private static int ReduceAccuracy(int amount)
    {
        int magnitude = Math.Abs(amount);
        if (magnitude < 100)
        {
            return amount;
        }
        long unit = 1;
        while (magnitude >= unit * 1000)
        {
            unit *= 1000;
        }
        int granularity = (int)(unit * 10);
        return amount >= 0 ? amount - magnitude % granularity : amount + magnitude % granularity;
    }

    internal static List<Slot> Compute(int level, int seed)
    {
        // Artifact family for the whole stage: its own Random, drawn first.
        int setState = unchecked(31 * level + seed);
        int artifactSet = NextInt(ref setState, 4) + 1;

        int state = unchecked(31 * (level - 1) + seed);
        int sb = Math.Min(level - 1, 100);

        // Basics: gold is fixed at 12x the base amount; wood, stone and iron
        // each draw a multiplier from the shrinking pool [14, 9, 7].
        List<Slot> reward = new List<Slot>(16);
        int basis = BasicRewardAmount(sb);
        reward.Add(new Slot(Kind.Basic, "Gold", unchecked(12 * basis)));
        List<int> multipliers = new List<int> { 14, 9, 7 };
        string[] basicNames = { "Wood", "Stone", "Iron" };
        for (int i = 0; i < basicNames.Length; i++)
        {
            int idx = NextInt(ref state, multipliers.Count);
            int multiplier = multipliers[idx];
            multipliers.RemoveAt(idx); // LogicArrayList::remove shifts, order preserved
            reward.Add(new Slot(Kind.Basic, basicNames[i], unchecked((4 * basis * multiplier) / 10)));
        }

        // Special picks: types and per-slot budgets are built as interleaved
        // push pairs (0x2fc6be..0x2fc7bc); budgets 3F/10, 3F/10, 3F/10, 3F/10,
        // 8F/10 x4 and F/5 with F = isqrt(sb) + 1. T+1 iterations, stopping
        // early if every template slot is used up.
        int t = SqrtFloor(sb);
        int f = t + 1;
        int x = 3 * sb + 3;
        int q3 = (3 * f) / 10;
        int q8 = (8 * f) / 10;
        List<int> types = new List<int> { 5, 5, 6, 2, 4, 1, 1, 1, 0 };
        List<int> budgets = new List<int> { q3, q3, q3, q3, q8, q8, q8, q8, f / 5 };
        for (int pick = 0; pick < t + 1 && types.Count > 0; pick++)
        {
            int idx = NextInt(ref state, types.Count);
            int type = types[idx];
            int budget = budgets[idx] - 1;
            if (budget > 0)
            {
                budgets[idx] = budget;
            }
            else
            {
                types.RemoveAt(idx);
                budgets.RemoveAt(idx);
            }

            Slot slot;
            switch (type)
            {
                case 1:
                    slot = PieceSlot(artifactSet, 1, Math.Max(SqrtFloor(x), 1));
                    break;
                case 2:
                    slot = new Slot(Kind.ProtoPart, ProtoPartNames[NextInt(ref state, ProtoPartNames.Length)], 1);
                    break;
                case 4:
                    slot = new Slot(Kind.Diamonds, "Diamonds", Math.Max(SqrtFloor(x) / 2, 1));
                    break;
                case 5:
                    slot = new Slot(Kind.Intel, "Intel", 1);
                    break;
                case 6:
                    slot = new Slot(Kind.PowerStone, "Power Stone", 1);
                    break;
                default:
                    // Types 0 and 3 drop nothing — and draw no lucky roll.
                    continue;
            }

            int lucky = NextInt(ref state, 50);
            if (lucky == 0)
            {
                slot.Amount <<= 1;
            }
            AddReward(reward, slot);
        }

        // Tail pipeline, order verified at 0x2fc8f4: merge, round, drop zeros.
        MergeArtifacts(reward);
        for (int i = 0; i < reward.Count; i++)
        {
            reward[i].Amount = ReduceAccuracy(reward[i].Amount);
        }
        reward.RemoveAll(s => s.Amount == 0);
        return reward;
    }

    internal static string Describe(List<Slot> reward)
    {
        StringBuilder text = new StringBuilder();
        foreach (Slot s in reward)
        {
            if (text.Length > 0)
            {
                text.Append(", ");
            }
            text.Append(s.Name).Append(' ').Append(s.Amount);
        }
        return text.ToString();
    }

    // Battle-end hook: reads rewardsLevel / generation_seed from the exact
    // level json the server served for this battle — the same two fields the
    // client's setHome copies into LogicLevel and feeds lootMegabase — then
    // prints the reward the client grants itself when the megabase falls.
    // The wire carries no win flag for this battle type (the megabase GoHome
    // has no CGT bonus block), so this runs at battle end; the list is the
    // full stage reward either way.
    internal static void LogBattleEndReward(long userId, string levelFile)
    {
        try
        {
            string path = Path.Combine("Gamefiles", levelFile);
            if (!GameStateStore.Exists(path) && !File.Exists(path))
            {
                Console.WriteLine($"[Megabase] uid {userId} battle ended, but level file {levelFile} is missing — cannot mirror the reward");
                return;
            }
            JObject json = JObject.Parse(GameStateStore.ReadAssetOrState(path));
            int? level = json.Value<int?>("rewardsLevel");
            int? seed = json.Value<int?>("generation_seed");
            if (level == null || seed == null)
            {
                Console.WriteLine($"[Megabase] uid {userId} battle ended, but {levelFile} has no rewardsLevel/generation_seed — cannot mirror the reward");
                return;
            }
            List<Slot> reward = Compute(level.Value, seed.Value);
            Console.WriteLine($"[Megabase] uid {userId} megabase battle ended — stage {level} reward ({levelFile}, rewardsLevel={level}, generation_seed={seed}): {Describe(reward)}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Megabase] reward mirror failed for {levelFile}: {ex.Message}");
        }
    }
}
