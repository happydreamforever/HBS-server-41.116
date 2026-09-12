namespace UCS.Files;

internal static class GlobalID
{
	internal const int Reference = 1125899907;

	internal static int CreateGlobalID(int index, int count)
	{
		return count + 1000000 * index;
	}

	internal static int GetType(int GlobalID)
	{
		GlobalID = (int)(1125899907L * (long)GlobalID >> 32);
		return (GlobalID >> 18) + (GlobalID >> 31);
	}

	internal static int GetID(int GlobalID)
	{
		int num = 0;
		num = (int)(1125899907L * (long)GlobalID >> 32);
		return GlobalID - 1000000 * ((num >> 18) + (num >> 31));
	}
}
