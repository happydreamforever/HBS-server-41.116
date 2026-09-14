using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;
using UCS.Logic.Manager;

namespace UCS.Logic.StreamEntry;

internal class AvatarStreamEntry
{
	public int StreamEntryType = -1;

	public bool IsHighlighted = true;

	public bool HasEntryId = true;

	public bool IsRemoved;

	public long SecondaryId;

	public long EntryID = DateTime.UtcNow.Ticks;

	public long CreationTimeStamp = TimeManager.getLocalTimeStamp();

	public bool IsNew;

	public int AgeSeconds => (int)(TimeManager.getLocalTimeStamp() - CreationTimeStamp);

	public virtual byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			EncodeBase(list);
			return list.ToArray();
		}
	}

	public virtual JObject SaveToJObject => new JObject
	{
		{ "StreamEntryType", StreamEntryType },
		{ "IsHighlighted", IsHighlighted },
		{ "HasEntryId", HasEntryId },
		{ "IsRemoved", IsRemoved },
		{ "SecondaryId", SecondaryId },
		{ "EntryID", EntryID },
		{ "CreationTimeStamp", CreationTimeStamp },
		{ "IsNew", IsNew }
	};

	public virtual void LoadFromJObject(JObject jobj)
	{
		StreamEntryType = jobj.Value<int>("StreamEntryType");
		IsHighlighted = jobj.Value<bool?>("IsHighlighted") ?? true;
		HasEntryId = jobj.Value<bool?>("HasEntryId") ?? true;
		IsRemoved = jobj.Value<bool?>("IsRemoved") ?? false;
		SecondaryId = jobj.Value<long?>("SecondaryId") ?? 0L;
		EntryID = jobj.Value<long>("EntryID");
		CreationTimeStamp = jobj.Value<long>("CreationTimeStamp");
		IsNew = jobj.Value<bool>("IsNew");
	}

	protected void EncodeBase(List<byte> list)
	{
		list.AddBool(HasEntryId);
		if (HasEntryId)
		{
			list.AddLong(EntryID);
		}
		list.AddInt(AgeSeconds);
		// These consecutive ByteStream booleans share one byte: bit 0 is
		// isRemoved and bit 1 is isNew.
		list.AddByte((IsRemoved ? 1 : 0) | (IsNew ? 2 : 0));
	}
}
