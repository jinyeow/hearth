namespace Hearth;

public sealed record Placement(string Module, string SourcePath, string TargetPath, string TargetRoot, bool OnlyIfParentExists = false);
