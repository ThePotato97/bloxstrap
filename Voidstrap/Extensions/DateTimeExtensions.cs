using System;
using System.Globalization;

namespace Voidstrap.Extensions;

public static class DateTimeExtensions
{
	public static string ToFriendlyString(this DateTime dateTime, CultureInfo? culture = null)
	{
		CultureInfo cultureInfo = culture ?? CultureInfo.InvariantCulture;
		return dateTime.ToString("dddd, d MMMM yyyy 'at' h:mm:ss tt", cultureInfo);
	}
}
