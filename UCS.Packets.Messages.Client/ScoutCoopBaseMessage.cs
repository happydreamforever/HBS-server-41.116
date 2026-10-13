using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Clan;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class ScoutCoopBaseMessage : Message
{
	internal int CoopBaseIndex;

	public ScoutCoopBaseMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		CoopBaseIndex = Reader.ReadInt32();
	}

	internal override void Process()
	{
		ClientAvatar avatar = Device.Player.Avatar;
		if (!AllianceManager.TryGetCoopBase(avatar.AllianceId, CoopBaseIndex, out Alliance alliance, out CoopBase coopBase))
		{
			new ScoutCoopBaseFailedMessage(Device) { Reason = 1 }.Send();
			return;
		}
		Logger.Write($"[Alliance] ScoutCoopBase player={avatar.UserID} alliance={alliance.AllianceId} base={CoopBaseIndex}");
		new NpcDataMessage(Device)
		{
			LevelID = Math.Max(1, coopBase.TileIndex),
			CoopBaseTileIndex = coopBase.TileIndex,
			ScoutMode = true,
			LevelFileOverride = string.IsNullOrEmpty(coopBase.LevelFile) ? "level/generate/harbor_empty.json" : coopBase.LevelFile,
			NpcGlobalIdOverride = coopBase.NpcGlobalId
		}.Send();
		new CoopBaseStatusMessage(Device)
		{
			CoopBase = coopBase
		}.Send();
		// The sabotage button lives on this battlefield's HUD; its gate needs
		// the current cost (MessageManager+0x90) fresh for the viewed op.
		SabotageCostMessage.SendCurrent(Device);
	}
}
