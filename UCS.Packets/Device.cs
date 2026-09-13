using System;
using System.Net.Sockets;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Clan.StreamEntry;
using UCS.Logic.StreamEntry;
using UCS.Logic.Enums;
using UCS.Packets.Messages.Server;

namespace UCS.Packets;

internal class Device
{
	private readonly object _preLoginSyncRoot = new object();

	internal string AdvertiseID;

	internal string AndroidID;

	internal uint ClientSeed;

	internal string Interface;

	internal string IPAddress;

	internal Crypto Keys;

	internal string MACAddress;

	internal string Model;

	internal string OpenUDID;

	internal string OSVersion;

	internal OutboundSocketQueue Outbound;

	internal Level Player;

	internal State PlayerState = State.DISCONNECTED;

	internal Socket Socket;

	internal IntPtr SocketHandle;

	internal Token Token;

	internal string VendorID;

	// Outpost battle tracking: set in NpcDataMessage when attacking an outpost tile,
	// consumed in EndCombatCommand to capture it.
	internal int    PendingOutpostLevelId    = 0;
	internal string PendingOutpostNpcName    = null;
	internal string PendingOutpostLevelFile  = null;
	internal int    PendingOutpostRes        = 0;
	internal int    PendingOutpostProduction = 0;

	// PvP battle tracking (P1/P2): set in VisitedHomeDataMessage when the player visits
	// another player, consumed in HomeBattleReplayDataMessage to record a real replay.
	// For NPC attacks, this holds the NPC level id (negative to distinguish).
	internal long   PendingBattleTargetId    = 0L;
	internal bool   PendingBattleIsNpc       = false;

	// A world-map Scout response and its corresponding Attack must use the
	// same immutable published-map assignment even when an administrator hot
	// publishes in between. The explicit boolean also snapshots "no active
	// assignment"; a null assignment alone cannot distinguish that from no
	// prior Scout. This is deliberately bounded to one snapshot per connection.
	private bool _hasPublishedMapScoutSnapshot;
	private int _publishedMapScoutLevelId;
	private PublishedMapAssignment _publishedMapScoutAssignment;

	// Set true after the first ExecuteCommandsMessage (14102) is processed.
	// Used to notify the client app that gameplay has started and loading is done.
	internal bool FirstExecuteCommandsProcessed = false;

	public byte _AddBool_BoolCounter;

	internal bool Connected => Socket.Connected && (!Socket.Poll(1000, SelectMode.SelectRead) || Socket.Available != 0);

	public Device(Socket so)
	{
		Socket = so;
		Keys = new Crypto();
		Outbound = new OutboundSocketQueue(this);
		SocketHandle = so.Handle;
	}

	public Device(Socket so, Token token)
	{
		Socket = so;
		Keys = new Crypto();
		Outbound = new OutboundSocketQueue(this);
		Token = token;
		SocketHandle = so.Handle;
	}

	internal void PinPublishedMapScoutResolution(
		int levelId,
		PublishedMapAssignment assignment)
	{
		_hasPublishedMapScoutSnapshot = true;
		_publishedMapScoutLevelId = levelId;
		_publishedMapScoutAssignment = assignment;
	}

	internal bool TryGetPublishedMapScoutResolution(
		int levelId,
		out PublishedMapAssignment assignment)
	{
		if (!_hasPublishedMapScoutSnapshot)
		{
			assignment = null;
			return false;
		}

		if (_publishedMapScoutLevelId != levelId)
		{
			assignment = null;
			ClearPublishedMapScoutResolution();
			return false;
		}

		assignment = _publishedMapScoutAssignment;
		return true;
	}

	internal void ClearPublishedMapScoutResolution()
	{
		_hasPublishedMapScoutSnapshot = false;
		_publishedMapScoutLevelId = 0;
		_publishedMapScoutAssignment = null;
	}

	public bool IsClientSocketConnected()
	{
		try
		{
			return (!Socket.Poll(1000, SelectMode.SelectRead) || Socket.Available != 0) && Socket.Connected;
		}
		catch
		{
			return false;
		}
	}

	private object GetProcessingLock()
	{
		if (Player != null && Player.Avatar != null && Player.Avatar.UserID > 0)
		{
			return ResourcesManager.GetPlayerLock(Player.Avatar.UserID);
		}
		return _preLoginSyncRoot;
	}

	internal void Process(byte[] Buffer)
	{
		lock (GetProcessingLock())
		{
			if (Buffer.Length < 7)
			{
				return;
			}
			int[] array = new int[3];
			using Reader reader = new Reader(Buffer);
			array[0] = reader.ReadUInt16();
			array[1] = reader.ReadInt24();
			array[2] = reader.ReadUInt16();
			if (Buffer.Length - 7 < array[1])
			{
				return;
			}
			if (MessageFactory.Messages.ContainsKey(array[0]))
			{
				Message message = Activator.CreateInstance(MessageFactory.Messages[array[0]], this, reader) as Message;
				message.Identifier = (ushort)array[0];
				message.Length = array[1];
				message.Version = (ushort)array[2];
				message.Reader = reader;
				try
				{
					Logger.Write($"Message {message.GetType().Name} ({array[0]}) is handled");
					message.Decrypt();
					message.Decode();
					message.Process();
				}
				catch (Exception ex)
				{
					Logger.WriteDebug("接收来自客户端的消息时发生异常！");
					Logger.WriteDebug("【异常类型】 " + ex.ToString());
					Logger.WriteDebug("【异常来源】 " + ex.Message);
					Logger.WriteDebug("【错误源】 " + ex.Source);
					Logger.WriteDebug("【堆栈信息】 " + ex.StackTrace);
				}
			}
			else
			{
				byte[] unhandledPayload = reader.ReadBytes(array[1]);
				Logger.Write($"Message {array[0]} is unhandled (len={array[1]}, hex={BitConverter.ToString(unhandledPayload).Replace("-", "")})");
				Keys.SNonce.Increment();
			}
			if (Buffer.Length - 7 - array[1] >= 7)
			{
				Process(reader.ReadBytes(Buffer.Length - 7 - array[1]));
			}
			else
			{
				Token.Reset();
			}
		}
	}

	internal void SendAllianceStreamEntry(AllianceStreamEntry entry)
	{
		new AllianceStreamEntryMessage(this)
		{
			Entry = entry
		}.Send();
	}

	internal void SendAvatarStreamEntry(AvatarStreamEntry entry)
	{
		new AvatarStreamEntryMessage(this)
		{
			Entry = entry
		}.Send();
	}

	internal void SendRemoveAvatarStreamEntry(long entryId)
	{
		new RemoveAvatarStreamEntryMessage(this)
		{
			EntryID = entryId
		}.Send();
	}

	internal void SendAvatarStreamUnreadCount(int count)
	{
		new AvatarStreamUnreadCountMessage(this)
		{
			UnreadCount = count
		}.Send();
	}

	internal void SendServerCommand(Command server_command)
	{
		new AvailableServerCommandMessage(this)
		{
			server_command = server_command
		}.Send();
	}

	internal void SendServerErrorMessage(int Reason)
	{
		new ServerErrorMessage(this, 404).Send();
	}

	internal void SendCommandFeedback(string message)
	{
		new CommandFeedback(this)
		{
			FeedbackMessage = message
		}.Send();
	}

	internal void CommandFailedNoPermission(int PunishmentBanSeconds)
	{
		if (PunishmentBanSeconds > 0)
		{
			SendCommandFeedback($"你没有权限这么做！奖励封禁{PunishmentBanSeconds}秒 O(∩_∩)O哈哈~");
			Player.Avatar.BanPlayer(180);
			new ServerErrorMessage(this, 403).Send();
		}
		else
		{
			SendCommandFeedback("你没有权限这么做！");
		}
	}
}
