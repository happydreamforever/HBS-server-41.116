using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;
using UCS.Logic.StreamEntry;

namespace UCS.Logic.Clan.StreamEntry.Entries;

// Coop stream entries belong to the AvatarStreamEntry family and must ride
// message 24412 (AvatarStreamEntryMessage), never 24312. libg
// AllianceStreamEntryMessage::decode (24312, 0x323398) feeds the wire type to
// StreamEntryFactory::createStreamEntryByType, which only constructs types
// 2..6 and returns null for everything else - the decode then loads the
// vtable from that null without a check, so a coop type in 24312 is an
// instant SIGSEGV (the coop attack crash). AvatarStreamEntryMessage::decode
// (24412, 0x324b74) reads [int entry type][int stream type], builds the entry
// through AvatarStreamEntryFactory (which covers types 3..30, 60 and 99 -
// type 30 allocates the 0x44-byte CoopAttackStreamEntry, type 99 the summary)
// and skips unknown types instead of dereferencing them.
internal class CoopMissionSummaryStreamEntry : AvatarStreamEntry
{
	public int MissionId;

	public int Difficulty;

	public int VpsGained;

	public int TotalVps;

	public int AttackCount;

	public int SabotageCount;

	public int ReportCount;

	public int NewItemsCount;

	public CoopMissionSummaryStreamEntry()
	{
		StreamEntryType = 99;
	}

	// libg CoopMissionSummaryStreamEntry::decode (0x325501) reads the
	// AvatarStreamEntry base and then EXACTLY six int32s - MissionId,
	// Difficulty, VpsGained, TotalVps, AttackCount, SabotageCount (getters
	// 0x32554b..0x325577). ReportCount/NewItemsCount are alliance-log state
	// only; the client never reads a seventh int.
	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			EncodeBase(list);
			list.AddInt(MissionId);
			list.AddInt(Difficulty);
			list.AddInt(VpsGained);
			list.AddInt(TotalVps);
			list.AddInt(AttackCount);
			list.AddInt(SabotageCount);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["MissionId"] = MissionId;
			saveToJObject["Difficulty"] = Difficulty;
			saveToJObject["VpsGained"] = VpsGained;
			saveToJObject["TotalVps"] = TotalVps;
			saveToJObject["AttackCount"] = AttackCount;
			saveToJObject["SabotageCount"] = SabotageCount;
			saveToJObject["ReportCount"] = ReportCount;
			saveToJObject["NewItemsCount"] = NewItemsCount;
			return saveToJObject;
		}
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		MissionId = jobj.Value<int>("MissionId");
		Difficulty = jobj.Value<int>("Difficulty");
		VpsGained = jobj.Value<int>("VpsGained");
		TotalVps = jobj.Value<int>("TotalVps");
		AttackCount = jobj.Value<int>("AttackCount");
		SabotageCount = jobj.Value<int>("SabotageCount");
		ReportCount = jobj.Value<int>("ReportCount");
		NewItemsCount = jobj.Value<int>("NewItemsCount");
	}
}

internal class CoopAttackStreamEntry : AvatarStreamEntry
{
	public int BaseId;

	public int MissionId;

	public long AttackerAvatarID;

	public string AttackerName = "";

	public int AttackerLevel;

	public int AttackerScore;

	public int AttackerNumberOnePosCounter;

	public BattleReportData BattleReport = new BattleReportData();

	public CoopAttackStreamEntry()
	{
		StreamEntryType = 30;
		// BattleReportData defaults HasReplay to true; an entry that carries
		// no replay must say so explicitly or the encoder would write a
		// gated-long ReplayId of 0. CoopReplayManager.BuildLogEntry flips
		// this back on with the stored replay id.
		BattleReport.HasReplay = false;
	}

	// BattleLogSideBarItem::getTileIndexForStreamEntry reads the battle
	// report's first int for type 30 to group the attack under its base
	// tile, so the report key IS the coop tile number.
	public int TileIndex
	{
		get
		{
			return BattleReport.ReportKey;
		}
		set
		{
			BattleReport.ReportKey = value;
		}
	}

	// libg CoopAttackStreamEntry::decode (0x3253ad) reads the
	// BattleReportStreamEntry fields first - int tile index (+0x24), battle
	// log JSON string (+0x10), AttackReplayId (+0x14, a pointer filled only
	// when the wire's [bool hasReplay] gate is true), major/build/content
	// version ints (+0x18/+0x1c/+0x20) - and then the coop tail:
	// int (+0x28, consumed by the battle-log popover alongside MissionId),
	// int MissionId (+0x2c), int AttackerLevel (+0x30), int AttackerScore
	// (+0x34), int NumberOnePosCounter (+0x38), string AttackerName (+0x3c),
	// long AttackerAvatarID (+0x40, ungated).
	//
	// Battle-log sidebar law (the log-list SIGSEGV): the sidebar groups each
	// entry by BattleLogSideBarItem::getTileIndexForStreamEntry (0x22e565),
	// which for this type answers the tile ONLY while
	// MessageManager::isCurrentMission(entry.MissionId) holds - an active
	// CoopState with getSecondsLeft() >= 1 and a matching mission id at
	// MM+0x94 - and answers -1 otherwise; the sidebar then uses that value
	// as a list index with no check ("LogicArrayList.get out of bounds -1"
	// then fault 0x8). So this entry must never carry a mission id other
	// than the current one, and the op timer must never read expired - see
	// CoopMissionState.EffectiveEndTime and the broadcast guard in
	// AttackCoopBaseMessage.
	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			EncodeBase(list);
			list.AddRange(BattleReport.Encode);
			list.AddInt(BaseId);
			list.AddInt(MissionId);
			list.AddInt(AttackerLevel);
			list.AddInt(AttackerScore);
			list.AddInt(AttackerNumberOnePosCounter);
			list.AddString(AttackerName ?? "");
			list.AddLong(AttackerAvatarID);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["BaseId"] = BaseId;
			saveToJObject["TileIndex"] = TileIndex;
			saveToJObject["MissionId"] = MissionId;
			saveToJObject["AttackerAvatarID"] = AttackerAvatarID;
			saveToJObject["AttackerName"] = AttackerName;
			saveToJObject["AttackerLevel"] = AttackerLevel;
			saveToJObject["AttackerScore"] = AttackerScore;
			saveToJObject["AttackerNumberOnePosCounter"] = AttackerNumberOnePosCounter;
			saveToJObject["BattleReport"] = BattleReport.SaveToJObject;
			return saveToJObject;
		}
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		BaseId = jobj.Value<int>("BaseId");
		TileIndex = jobj.Value<int>("TileIndex");
		MissionId = jobj.Value<int>("MissionId");
		AttackerAvatarID = jobj.Value<long>("AttackerAvatarID");
		AttackerName = jobj.Value<string>("AttackerName") ?? "";
		AttackerLevel = jobj.Value<int>("AttackerLevel");
		AttackerScore = jobj.Value<int>("AttackerScore");
		AttackerNumberOnePosCounter = jobj.Value<int>("AttackerNumberOnePosCounter");
		BattleReport = new BattleReportData();
		BattleReport.LoadFromJObject(jobj.Value<JObject>("BattleReport") ?? new JObject());
		// The stored HasReplay/ReplayId pair is kept as saved: the offline
		// queue round-trips the SAME entry CoopReplayManager broadcast, and
		// wiping the replay flag here would hand rejoining members a dead
		// "View battle not available" button.
	}
}
