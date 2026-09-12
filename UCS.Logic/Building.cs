using UCS.Files;
using UCS.Files.CSV_Logic;

namespace UCS.Logic;

internal class Building : ConstructionItem
{
	public override int ClassId => 0;

	public Building(Data _Data, Level level)
		: base(_Data, level)
	{
	}

	public Buildings GetBuildingData()
	{
		return (Buildings)Data;
	}
}
