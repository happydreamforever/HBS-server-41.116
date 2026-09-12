namespace UCS.Files.CSV_Logic;

internal class ExperienceLevels : Data
{
	public string Name { get; set; }

	public int ExpPoints { get; set; }

	public int MaxOutposts { get; set; }

	public int AttackCost { get; set; }

	public ExperienceLevels(Row Row, DataTable DataTable)
		: base(Row, DataTable)
	{
		Load(Row);
	}
}
