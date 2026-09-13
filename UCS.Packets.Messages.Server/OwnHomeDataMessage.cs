using System;
using System.Collections.Generic;
using UCS.Helpers.List;
using UCS.Logic.Enums;
using UCS.Logic.Manager;
using UCS.Logic.Trader;

namespace UCS.Packets.Messages.Server;

/// <summary>Current HBS OwnHomeDataMessage with Trader initialization and state delivery.</summary>
internal class OwnHomeDataMessage : Message
{
	public OwnHomeDataMessage(Device client)
		: base(client)
	{
		Identifier = 24101;
	}

	internal override void Encode()
	{
		Device.Player.homeBaseManager.ProcessHomeBase();
		TraderService.PrepareForHome(Device);
		CoopRewardShipService.RebuildSessionIndex(
			Device,
			Device.Player.homeBaseManager.jsonObject);
		Data.AddInt(0);
		Device.Player.Avatar.CalculateAvatarExp();
		Device.Player.Avatar.refreshBoatUnitDisplay();
		Device.Player.Avatar.refreshResourceCapacity();
		Device.Player.Avatar.refreshTrapLevel();
		List<byte> list = new List<byte>();
		list.AddLong(DateTime.UtcNow.Ticks);
		list.AddString(Device.Player.Avatar.Layout);
		list.AddCompressed(Device.Player.homeBaseManager.jsonObject.ToString());
		Data.AddRange(list);
		Data.AddRange(Device.Player.Avatar.Encode);
		Data.AddInt(-1);
		Data.AddInt(0);
		Data.AddInt(0);
		Data.AddInt(0);
		Data.AddInt(0);
		Data.AddString(null);
		Data.AddString(null);
		Device.PlayerState = State.LOGGED;
	}

	internal override void Process()
	{
		TraderService.SendState(Device);
	}
}
