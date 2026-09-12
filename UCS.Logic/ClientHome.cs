using System.Collections.Generic;
using UCS.Helpers;
using UCS.Helpers.List;

namespace UCS.Logic;

internal class ClientHome : Base
{
	internal string Village;

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddString(ConfigurationManager.AppSettings["startingHomeLayout"]);
			list.AddCompressed(Village);
			return list.ToArray();
		}
	}
}
