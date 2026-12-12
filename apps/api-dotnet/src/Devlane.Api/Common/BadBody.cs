namespace Devlane.Api.Common;

public sealed class BadBody(string error, string? detail = null) : Exception(error) { public string? Detail { get; } = detail; }
