namespace UCS.Files.CSV_Logic;

internal class Globals : Data
{
	public string Name { get; set; }

	public int NumberValue { get; set; }

	public bool BooleanValue { get; set; }

	public string TextValue { get; set; }

	public int[] NumberArray { get; set; }

	public string[] StringArray { get; set; }

	public Globals(Row Row, DataTable DataTable)
		: base(Row, DataTable)
	{
		Load(Row);
	}
}
