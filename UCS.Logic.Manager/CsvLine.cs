using System.Collections.Generic;
using System.Text;

namespace UCS.Logic.Manager;

// Quoted fields are real in the files the Trader reads (offers.csv, resources.csv,
// texts.csv), so none of them can be read with a plain Split(','). A doubled quote
// inside a quoted field is one quote, which is what the client's own reader does.
internal static class CsvLine
{
	internal static string[] Split(string line)
	{
		List<string> fields = new List<string>();
		StringBuilder field = new StringBuilder();
		bool quoted = false;

		for (int i = 0; i < line.Length; i++)
		{
			char c = line[i];
			if (quoted)
			{
				if (c != '"')
				{
					field.Append(c);
				}
				else if (i + 1 < line.Length && line[i + 1] == '"')
				{
					field.Append('"');
					i++;
				}
				else
				{
					quoted = false;
				}
			}
			else if (c == '"')
			{
				quoted = true;
			}
			else if (c == ',')
			{
				fields.Add(field.ToString());
				field.Length = 0;
			}
			else
			{
				field.Append(c);
			}
		}

		fields.Add(field.ToString());
		return fields.ToArray();
	}
}
