using System;
using System.Net.Http;

namespace Voidstrap.Exceptions;

internal class HttpResponseException : Exception
{
	public HttpResponseMessage ResponseMessage { get; }

	public HttpResponseException(HttpResponseMessage responseMessage)
		: base($"Could not connect to {responseMessage.RequestMessage.RequestUri} because it returned HTTP {responseMessage.StatusCode} ({responseMessage.ReasonPhrase})")
	{
		ResponseMessage = responseMessage;
	}
}
