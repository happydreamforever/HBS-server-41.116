namespace UCS.Logic.Manager;

public enum NpcBaseType
{
	ResourceBase = 1,
	GearheartBase = 2,
	HammerManBase = 3,
	DrTBase = 4
}

public enum ResourceType
{
	Wood = 1,
	Stone = 2,
	Metal = 3
}

public class NpcBaseGeneratorConfig
{
	public NpcBaseType NpcType { get; set; }
	public int HQLevel { get; set; } = 1;
	public int ExpLevel { get; set; } = 1;
	public ResourceType? ResourceBaseType { get; set; }
	public int? ResourceBaseLevel { get; set; }
	public string LevelLayout { get; set; } = "";
	public int GridWidth { get; set; } = 44;
	public int GridHeight { get; set; } = 44;
	public bool ProceduralIsland { get; set; } = false;
	public double MineDensity { get; set; } = 0.02;
	public double ShockMineDensity { get; set; } = 0.01;
	public double BoomMineDensity { get; set; } = 0.005;
	public int Seed { get; set; } = -1;
	/// <summary>
	/// Optional partial home JSON (buildings/traps/obstacles/decos). Existing objects keep
	/// their coordinates; the generator fills the remaining empty cells.
	/// </summary>
	public string PreloadedBaseJson { get; set; } = "";
}
