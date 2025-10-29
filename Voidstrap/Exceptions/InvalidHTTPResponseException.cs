using System;

namespace Voidstrap.Exceptions;

internal class InvalidHTTPResponseException : Exception
{
	public InvalidHTTPResponseException(string message)
		: base(message)
	{
	}
}
