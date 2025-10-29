using System.Collections.Generic;
using Voidstrap.Enums;

namespace Voidstrap.Extensions;

internal static class CleanerOptionsEx
{
	public static IReadOnlyCollection<CleanerOptions> Selections => (IReadOnlyCollection<CleanerOptions>)(object)new CleanerOptions[5]
	{
		CleanerOptions.Never,
		CleanerOptions.OneDay,
		CleanerOptions.OneWeek,
		CleanerOptions.OneMonth,
		CleanerOptions.TwoMonths
	};
}
