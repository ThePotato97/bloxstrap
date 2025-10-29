using System;
using System.Collections.Concurrent;

namespace Voidstrap.AppData;

public static class GlobalCache
{
	public static readonly ConcurrentDictionary<string, string?> ServerLocation = new ConcurrentDictionary<string, string>();

	public static readonly ConcurrentDictionary<string, DateTime> ServerTime = new ConcurrentDictionary<string, DateTime>();
}
