using System.Collections.Generic;
using UCS.Logic.Clan;
using UCS.Logic.Manager;
using UCS.Logic.Clan.StreamEntry.Entries;
using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class CoopMissionConfigurationMessage : Message
{
	public CoopMissionConfigurationMessage(Device client)
		: base(client)
	{
		Identifier = 24353;
	}

	internal override void Encode()
	{
		List<CoopMissionConfiguration> configurations = AllianceManager.GetCoopMissionConfigurations();
		Data.AddInt(configurations.Count);
		foreach (CoopMissionConfiguration configuration in configurations)
		{
			Data.AddRange(configuration.Encode);
		}
	}
}

internal class CoopMissionStartFailedMessage : Message
{
	internal int Reason;

	public CoopMissionStartFailedMessage(Device client)
		: base(client)
	{
		Identifier = 24169;
	}

	internal override void Encode()
	{
		Data.AddInt(Reason);
	}
}

internal class CoopBaseStatusMessage : Message
{
	internal CoopBase CoopBase;

	public CoopBaseStatusMessage(Device client)
		: base(client)
	{
		Identifier = 24165;
	}

	internal override void Encode()
	{
		if (CoopBase != null)
		{
			Data.AddRange(CoopBase.Encode);
		}
	}
}

internal class CoopBaseRealTimeStatusMessage : Message
{
	internal CoopBaseRealTime CoopBase;

	public CoopBaseRealTimeStatusMessage(Device client)
		: base(client)
	{
		Identifier = 24178;
	}

	internal override void Encode()
	{
		if (CoopBase != null)
		{
			Data.AddRange(CoopBase.Encode);
		}
	}
}

internal class AttackCoopBaseFailedMessage : Message
{
	internal int Reason;

	public AttackCoopBaseFailedMessage(Device client)
		: base(client)
	{
		Identifier = 24168;
	}

	internal override void Encode()
	{
		Data.AddInt(Reason);
	}
}

internal class ScoutCoopBaseFailedMessage : Message
{
	internal int Reason;

	public ScoutCoopBaseFailedMessage(Device client)
		: base(client)
	{
		Identifier = 24173;
	}

	internal override void Encode()
	{
		Data.AddInt(Reason);
	}
}

internal class NoteEditedMessage : Message
{
	internal CoopBaseNote CoopBaseNote;

	public NoteEditedMessage(Device client)
		: base(client)
	{
		Identifier = 24177;
	}

	internal override void Encode()
	{
		if (CoopBaseNote != null)
		{
			Data.AddRange(CoopBaseNote.Encode);
		}
	}
}
