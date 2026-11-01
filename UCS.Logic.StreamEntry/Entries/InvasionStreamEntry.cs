using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.StreamEntry;

// The client's InvasionStreamEntry (libg 0x325b01, decode 0x325b49): the stock
// "your village was attacked at tile X" notification. Decode = base + two ints:
// TileIndex lands in the entry's +0x10 — the field
// BattleLogSideBarItem::getTileIndexForStreamEntry (0x22e565) reads for type 10,
// and the tile the retaliate flow sends as AttackTileMessage. The second int is
// read with a 900000 clamp client-side, so 0 is fine.
internal class InvasionStreamEntry : AvatarStreamEntry
{
	public int TileIndex;

	public int UnknownInt;

	public InvasionStreamEntry()
	{
		StreamEntryType = 10;
	}

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			EncodeBase(list);
			list.AddInt(TileIndex);
			list.AddInt(UnknownInt);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["TileIndex"] = TileIndex;
			saveToJObject["UnknownInt"] = UnknownInt;
			return saveToJObject;
		}
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		TileIndex = jobj.Value<int?>("TileIndex") ?? 0;
		UnknownInt = jobj.Value<int?>("UnknownInt") ?? 0;
	}
}
