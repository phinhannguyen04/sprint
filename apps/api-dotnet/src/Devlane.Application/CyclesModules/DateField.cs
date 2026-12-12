namespace Devlane.Application.CyclesModules;

/// <summary>Sets an optionally-updatable date: Set=false leaves the stored value, Set=true replaces it (null clears).</summary>
public readonly record struct DateField(bool Set, DateTime? Value);
