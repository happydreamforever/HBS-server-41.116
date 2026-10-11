using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SaveLayoutCommand : Command
{
	internal int CommandEndValue;

	internal int LayoutIndex;

	internal string LayoutName;

	public SaveLayoutCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		LayoutIndex = Reader.ReadInt32();
		LayoutName = Reader.ReadString();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"LayoutIndex -> {LayoutIndex}");
		Logger.WriteDebug("LayoutName -> " + LayoutName);
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");

		// The client has already applied the name and the position snapshot to
		// its own state (LogicSaveLayoutCommand::execute -> setLayoutName +
		// LogicLayoutComponent::setPositionLayout); the server has to mirror
		// both into the home JSON or the layout list comes back empty after a
		// relogin. The 30.125 client reads them back as:
		//   - LogicLevel::setHome: root "layout_names" string array, grown with
		//     empty strings by setLayoutName itself, indexed by layout slot;
		//   - LogicLayoutComponent::load: per-object "l<idx>x"/"l<idx>y"
		//     integers (format strings "l%dx"/"l%dy" @0x58f8d6), absent for a
		//     slot that was never saved. Every original capture carries them on
		//     buildings, traps and decos alike — obstacles and resource ships
		//     never have them.
		if (LayoutIndex < 0 || LayoutIndex > 5 || Device.Player?.homeBaseManager == null)
		{
			return;
		}

		JObject home = Device.Player.homeBaseManager.jsonObject;
		JArray names = home["layout_names"] as JArray ?? new JArray();
		while (names.Count <= LayoutIndex)
		{
			names.Add("");
		}
		names[LayoutIndex] = LayoutName;
		home["layout_names"] = names;

		string xKey = "l" + LayoutIndex + "x";
		string yKey = "l" + LayoutIndex + "y";
		foreach (string section in new[] { "buildings", "traps", "decos" })
		{
			if (home[section] is not JArray items)
			{
				continue;
			}
			foreach (JObject item in items)
			{
				item[xKey] = item.Value<int>("x");
				item[yKey] = item.Value<int>("y");
			}
		}
		Device.Player.homeBaseManager.SaveHomeBase();
	}
}
