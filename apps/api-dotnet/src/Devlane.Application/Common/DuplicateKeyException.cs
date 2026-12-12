namespace Devlane.Application.Common;

/// <summary>A unique constraint was violated while writing to the database.</summary>
public sealed class DuplicateKeyException(Exception inner) : Exception("duplicate key", inner);
