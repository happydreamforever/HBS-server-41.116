using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Manager;
using UCS.Packets.Commands.Server;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal class RematchMakePlayerCommand : Command
{
	internal int TileIndex;

	public RematchMakePlayerCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		TileIndex = Reader.ReadInt32();
		base.Decode();
	}

	internal override void Process()
	{
		Console.WriteLine($"RematchMakePlayerCommand TileIndex -> {TileIndex}");
		int num = new Random().Next(0, ObjectManager.MaxPlayerID + 1);
		ClientAvatar clientAvatar = new ClientAvatar();
		if (num == Device.Player.Avatar.UserID)
		{
			clientAvatar = Device.Player.Avatar;
			Device.Player.Avatar.homeBaseManager.ProcessHomeBase();
		}
		else
		{
			clientAvatar.homeBaseManager = new HomeBaseManager(num, "testtesttoken");
			clientAvatar.LoadFromJSONHBSimple(num, "testtesttoken");
		}
		new AvailableServerCommandMessage(Device)
		{
			server_command = new AddMapTileCommand(Device)
			{
				TileIndex = TileIndex,
				PlayerID = clientAvatar.UserID,
				TileName = clientAvatar.AvatarName,
				NodeType = 1,
				Param_17 = -2,
				Param_18 = -1,
				TileLevel = clientAvatar.AvatarLevel,
				Param_22 = -1,
				VictoryPoint = clientAvatar.m_vScore
			}
		}.Send();
	}
}
