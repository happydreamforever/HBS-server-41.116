using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal class ExploreTileCommand : Command
{
	internal int RegionId;

	internal int EndCommandValue;

	public ExploreTileCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		RegionId = Reader.ReadInt32();
		EndCommandValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"RegionId -> {RegionId}");
		Console.WriteLine($"EndCommandValue -> {EndCommandValue}");
		PlayerMapState playerMapState = Device.Player.Avatar.EnsurePlayerMapState();
		if (!playerMapState.TryExploreRegion(RegionId, Device.Player.homeBaseManager))
		{
			Console.WriteLine($"ExploreTileCommand: region {RegionId} rejected by server map state");
			return;
		}
		PlayerSaveMysqlMirror.Save(Device.Player);
	}
}
