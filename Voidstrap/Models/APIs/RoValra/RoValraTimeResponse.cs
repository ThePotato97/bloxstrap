using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Voidstrap.Models.APIs.RoValra;

public class RoValraTimeResponse
{
	[JsonPropertyName("status")]
	public string? Status { get; set; }

	[JsonPropertyName("message")]
	public string? Message { get; set; }

	[JsonPropertyName("servers")]
	public List<RoValraServer> Servers { get; set; } = new List<RoValraServer>();
}
