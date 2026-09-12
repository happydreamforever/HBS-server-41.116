using System.IO;

namespace UCS.Utilities.LZMA;

public interface ICoder
{
	void Code(Stream inStream, Stream outStream, long inSize, long outSize, ICodeProgress progress);
}
