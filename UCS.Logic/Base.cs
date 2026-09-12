using System.Collections.Generic;

namespace UCS.Logic;

internal class Base
{
	public virtual byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			return list.ToArray();
		}
	}

	public virtual void Decode(byte[] baseData)
	{
	}
}
