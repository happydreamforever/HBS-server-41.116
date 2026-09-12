namespace UCS.Utilities.LZMA;

public interface ICodeProgress
{
	void SetProgress(long inSize, long outSize);
}
