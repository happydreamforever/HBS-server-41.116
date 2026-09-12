namespace UCS.Utilities.LZMA.Common;

public class CommandForm
{
	public string IDString = "";

	public bool PostStringMode = false;

	public CommandForm(string idString, bool postStringMode)
	{
		IDString = idString;
		PostStringMode = postStringMode;
	}
}
