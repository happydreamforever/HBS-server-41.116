namespace UCS.Files.CSV_Logic;

internal class Regions : Data
{
	public string Name { get; set; }

	public string TID { get; set; }

	public int[] RequiredMapRoomLevel { get; set; }

	public int ExplorationOrder { get; set; }

	public int ExplorationCost { get; set; }

	public int ExplorationTimeSeconds { get; set; }

	public string[] Nodes { get; set; }

	public string[] RequiredBaseLevelFile { get; set; }

	public string[] LevelFile { get; set; }

	public string[] AreaExportName { get; set; }

	public string[] TreasureResource { get; set; }

	public int[] TreasureCount { get; set; }

	public int[] ScoreCount { get; set; }

	public int[] ArtifactType { get; set; }

	public string[] BossTeaserExportName { get; set; }

	public int[] DeepseaDepth { get; set; }

	public Regions(Row Row, DataTable DataTable)
		: base(Row, DataTable)
	{
		Load(Row);
	}
}
