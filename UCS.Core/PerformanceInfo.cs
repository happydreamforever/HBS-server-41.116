using System;
using System.Runtime.InteropServices;

namespace UCS.Core;

public static class PerformanceInfo
{
	public struct PerformanceInformation
	{
		public int Size;

		public IntPtr CommitTotal;

		public IntPtr CommitLimit;

		public IntPtr CommitPeak;

		public IntPtr PhysicalTotal;

		public IntPtr PhysicalAvailable;

		public IntPtr SystemCache;

		public IntPtr KernelTotal;

		public IntPtr KernelPaged;

		public IntPtr KernelNonPaged;

		public IntPtr PageSize;

		public int HandlesCount;

		public int ProcessCount;

		public int ThreadCount;
	}

	[DllImport("psapi.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetPerformanceInfo(out PerformanceInformation PerformanceInformation, [In] int Size);

	public static long GetPhysicalAvailableMemoryInMiB()
	{
		PerformanceInformation PerformanceInformation = default(PerformanceInformation);
		if (GetPerformanceInfo(out PerformanceInformation, Marshal.SizeOf(PerformanceInformation)))
		{
			return Convert.ToInt64(PerformanceInformation.PhysicalAvailable.ToInt64() * PerformanceInformation.PageSize.ToInt64() / 1048576);
		}
		return -1L;
	}

	public static long GetTotalMemoryInMiB()
	{
		PerformanceInformation PerformanceInformation = default(PerformanceInformation);
		if (GetPerformanceInfo(out PerformanceInformation, Marshal.SizeOf(PerformanceInformation)))
		{
			return Convert.ToInt64(PerformanceInformation.PhysicalTotal.ToInt64() * PerformanceInformation.PageSize.ToInt64() / 1048576);
		}
		return -1L;
	}
}
