using System.Collections;

namespace UCS.Utilities.LZMA.Common;

public class SwitchResult
{
	public bool ThereIs;

	public bool WithMinus;

	public ArrayList PostStrings = new ArrayList();

	public int PostCharIndex;

	public SwitchResult()
	{
		ThereIs = false;
	}
}
