namespace Devlane.Application.Projects;

public sealed class ProjectException(ProjectError code) : Exception(code.ToString()) { public ProjectError Code { get; } = code; }
