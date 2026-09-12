using System.IO;

namespace UCS.Utilities.LZMA;

public interface IWriteCoderProperties
{
	void WriteCoderProperties(Stream outStream);
}
