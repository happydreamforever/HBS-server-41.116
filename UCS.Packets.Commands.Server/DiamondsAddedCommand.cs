using System;
using System.IO;
using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Helpers.List;
using UCS.Logic;

namespace UCS.Packets.Commands.Server;

// LogicDiamondsAddedCommand, server command type 5. The 30.125 client decodes
// Free, Amount and GlobalPackageId before the LogicServerCommand base fields.
internal class DiamondsAddedCommand : Command
{
	internal bool Free = true;

	internal int Amount;

	internal int GlobalPackageId = -1;

	internal int ServerCommandId = 123;

	public DiamondsAddedCommand(Device Device)
		: base(Device)
	{
		Identifier = 5;
	}

	public DiamondsAddedCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 5;
	}

	internal override void Decode()
	{
		Free = Reader.ReadBoolean();
		Amount = Reader.ReadInt32();
		GlobalPackageId = Reader.ReadInt32();
		ServerCommandId = Reader.ReadInt32();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddBool(Free);
		Data.AddInt(Amount);
		Data.AddInt(GlobalPackageId);
		Data.AddInt(ServerCommandId);
		base.Encode();
	}

	internal static bool GrantFreeAndSend(Device device, int amount, out int balance, out string error)
	{
		balance = 0;
		error = null;
		if (device?.Player?.Avatar == null)
		{
			error = "No logged-in player is available.";
			return false;
		}
		if (amount <= 0)
		{
			error = "Diamond amount must be greater than zero.";
			return false;
		}

		ClientAvatar avatar = device.Player.Avatar;
		int previousBalance = avatar.Resource_Diamonds;
		try
		{
			lock (ResourcesManager.GetPlayerLock(avatar.UserID))
			{
				balance = checked(previousBalance + amount);
				avatar.Resource_Diamonds = balance;

				string avatarPath = string.IsNullOrEmpty(avatar.PPFilePath)
					? $"Saves/pp/{avatar.UserID}.json"
					: avatar.PPFilePath;
				string directory = Path.GetDirectoryName(avatarPath);
				if (!string.IsNullOrEmpty(directory))
				{
					Directory.CreateDirectory(directory);
				}
				File.WriteAllText(avatarPath, avatar.SaveTOJSONHBVer);
				PlayerSaveMysqlMirror.Save(device.Player);
			}
		}
		catch (Exception ex)
		{
			avatar.Resource_Diamonds = previousBalance;
			balance = previousBalance;
			error = ex is OverflowException
				? "The resulting diamond balance is too large."
				: "The server could not persist the diamond grant: " + ex.Message;
			Logger.WriteError($"[Diamonds] grant failed for player {avatar.UserID}: {ex}");
			return false;
		}

		device.SendServerCommand(new DiamondsAddedCommand(device)
		{
			Free = true,
			Amount = amount,
			GlobalPackageId = -1,
			ServerCommandId = 123,
			ExecuteSubTick = 0
		}, forceExecute: true);
		Logger.Write($"[Diamonds] sent 24111/type 5 free grant: player={avatar.UserID}, amount={amount}, balance={balance}");
		return true;
	}

	internal override void Process()
	{
		Console.WriteLine($"DiamondsAddedCommand.Free            -> {Free}");
		Console.WriteLine($"DiamondsAddedCommand.Amount          -> {Amount}");
		Console.WriteLine($"DiamondsAddedCommand.GlobalPackageId -> {GlobalPackageId}");
	}
}
