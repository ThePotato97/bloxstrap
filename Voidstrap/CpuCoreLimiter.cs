using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Voidstrap;

public static class CpuCoreLimiter
{
	public static void SetCpuCoreLimit(int coreCount)
	{
		if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
		{
			Console.WriteLine("CPU affinity setting is only supported on Windows.");
			return;
		}
		int processorCount = Environment.ProcessorCount;
		if (coreCount < 1)
		{
			coreCount = 1;
		}
		else if (coreCount > processorCount)
		{
			coreCount = processorCount;
		}
		try
		{
			long num = 0L;
			for (int i = 0; i < coreCount; i++)
			{
				num |= 1L << i;
			}
			Process.GetCurrentProcess().ProcessorAffinity = (nint)num;
			Console.WriteLine($"CPU affinity successfully set to {coreCount} core(s).");
		}
		catch (Exception ex)
		{
			Console.WriteLine("Failed to set CPU affinity.");
			Console.WriteLine("Error: " + ex.Message);
		}
	}
}
