namespace UCS.Core;

internal class Performances
{
	public static string GetFreeMemory()
	{
		long physicalAvailableMemoryInMiB = PerformanceInfo.GetPhysicalAvailableMemoryInMiB();
		long totalMemoryInMiB = PerformanceInfo.GetTotalMemoryInMiB();
		return ((decimal)physicalAvailableMemoryInMiB / (decimal)totalMemoryInMiB * 100m).ToString("##.##");
	}

	public static string GetFreeMemoryMB()
	{
		return PerformanceInfo.GetPhysicalAvailableMemoryInMiB().ToString();
	}

	public static string GetTotalMemory()
	{
		return PerformanceInfo.GetTotalMemoryInMiB().ToString();
	}

	public static string GetUsedMemory()
	{
		long physicalAvailableMemoryInMiB = PerformanceInfo.GetPhysicalAvailableMemoryInMiB();
		long totalMemoryInMiB = PerformanceInfo.GetTotalMemoryInMiB();
		decimal num = (decimal)physicalAvailableMemoryInMiB / (decimal)totalMemoryInMiB * 100m;
		return (100m - num).ToString("##.##");
	}
}
