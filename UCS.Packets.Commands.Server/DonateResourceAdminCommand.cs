using System;
using System.IO;
using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Helpers.List;
using UCS.Logic;

namespace UCS.Packets.Commands.Server;

// LogicDonateResourceAdminCommand, server command type 19 (getCommandType
// 0x2ffa8a in libg 30.125). The client decode (0x2ffab4) reads exactly two
// payload fields — a data reference resolved against the resources table
// (ByteStreamHelper::readDataReference with expected class 2, i.e. a global
// id whose class id is 3: 3000000 + the csv/resources.csv row) and an int
// count — followed by the LogicServerCommand tail (executeSubTick). Note the
// wire therefore carries NO ServerCommandId; writing one would shift the
// whole tail.
//
// Execution (0x2ffa0e) only runs while the player is at home (avatar present
// and level state 1); otherwise the command waits in the available-commands
// queue. donateResource (0x2ffa3e) routes into
// LogicAvatar::commodityCountChangeHelper (0x2a4d00) — the same helper the
// diamonds grant uses — which ADDS the count and clamps the result to
// [0, resource cap], firing the avatar change listener only when the value
// actually moved. That listener is what repaints the resource bars instantly,
// with no OwnHomeData refresh.
internal class DonateResourceAdminCommand : Command
{
	public DonateResourceAdminCommand(Device Device)
		: base(Device)
	{
		Identifier = 19;
	}

	internal override void Encode()
	{
		Data.AddInt(ResourceGlobalId);
		Data.AddInt(ResourceCount);
		base.Encode();
	}

	internal int ResourceGlobalId;

	internal int ResourceCount;

	// The resource global ids the instant path supports: gold, wood, stone,
	// iron (csv/resources.csv rows 1..4). Diamonds have their own command
	// (type 5) and the piece/ability resources have no storage cap here.
	internal static bool IsSupportedGlobalId(int globalId)
	{
		return globalId >= 3000001 && globalId <= 3000004;
	}

	internal static int GlobalIdForName(string name)
	{
		switch (name)
		{
			case "Resource1":
			case "Gold":
				return 3000001;
			case "Resource2":
			case "Wood":
				return 3000002;
			case "Resource3":
			case "Stone":
				return 3000003;
			case "Resource4":
			case "Iron":
				return 3000004;
			default:
				return 0;
		}
	}

	private static int GetCount(ClientAvatar avatar, int globalId)
	{
		switch (globalId)
		{
			case 3000001: return avatar.Resource_Resource1;
			case 3000002: return avatar.Resource_Resource2;
			case 3000003: return avatar.Resource_Resource3;
			case 3000004: return avatar.Resource_Resource4;
			default: return 0;
		}
	}

	private static void SetCount(ClientAvatar avatar, int globalId, int value)
	{
		switch (globalId)
		{
			case 3000001: avatar.Resource_Resource1 = value; break;
			case 3000002: avatar.Resource_Resource2 = value; break;
			case 3000003: avatar.Resource_Resource3 = value; break;
			case 3000004: avatar.Resource_Resource4 = value; break;
		}
	}

	private static int GetCap(ClientAvatar avatar, int globalId)
	{
		switch (globalId)
		{
			case 3000001: return avatar.Cap_Resource1;
			case 3000002: return avatar.Cap_Resource2;
			case 3000003: return avatar.Cap_Resource3;
			case 3000004: return avatar.Cap_Resource4;
			default: return 0;
		}
	}

	// Applies the same clamp the client will apply (commodityCountChangeHelper:
	// max(0, count + amount), then min with the cap) so the authoritative save
	// lands exactly where the client's bars do, persists the avatar, then
	// pushes the command as a force-executed 24111. Returns false with a
	// reason when nothing would change or the state could not be persisted.
	internal static bool GrantAndSend(Device device, int resourceGlobalId, int amount, out int balance, out int applied, out string error)
	{
		balance = 0;
		applied = 0;
		error = null;
		if (device?.Player?.Avatar == null)
		{
			error = "No logged-in player is available.";
			return false;
		}
		if (!IsSupportedGlobalId(resourceGlobalId))
		{
			error = "Resource global id must be 3000001 (gold), 3000002 (wood), 3000003 (stone) or 3000004 (iron).";
			return false;
		}
		if (amount == 0)
		{
			error = "Resource amount must not be zero.";
			return false;
		}

		ClientAvatar avatar = device.Player.Avatar;
		int previousBalance = GetCount(avatar, resourceGlobalId);
		int cap = GetCap(avatar, resourceGlobalId);
		int newBalance = Math.Max(0, Math.Min(previousBalance + amount, cap));
		applied = newBalance - previousBalance;
		if (applied == 0)
		{
			balance = previousBalance;
			error = amount > 0
				? $"Storage is already full ({cap})."
				: "Storage is already empty.";
			return false;
		}

		try
		{
			lock (ResourcesManager.GetPlayerLock(avatar.UserID))
			{
				SetCount(avatar, resourceGlobalId, newBalance);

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
			SetCount(avatar, resourceGlobalId, previousBalance);
			balance = previousBalance;
			applied = 0;
			error = "The server could not persist the resource grant: " + ex.Message;
			Logger.WriteError($"[Resources] grant failed for player {avatar.UserID}: {ex}");
			return false;
		}

		balance = newBalance;
		device.SendServerCommand(new DonateResourceAdminCommand(device)
		{
			ResourceGlobalId = resourceGlobalId,
			// The raw delta is safe to send: the client clamps it to exactly
			// the balance the server just stored (same cap on both sides), and
			// only repaints when the value moves.
			ResourceCount = amount,
			ExecuteSubTick = 0
		}, forceExecute: true);
		Logger.Write($"[Resources] sent 24111/type 19 grant: player={avatar.UserID}, gid={resourceGlobalId}, amount={amount}, balance={balance} (cap={cap})");
		return true;
	}
}
