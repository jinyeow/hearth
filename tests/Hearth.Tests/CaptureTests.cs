using System.Text.Json;
using Hearth.Tests.Support;

namespace Hearth.Tests;

public class CaptureTests
{
    private const string SharedContent = "*.tmp\n";

    private const string SharedHash = "cd626bd30aa3875cc7c01d50050e4f88e84d4691457209871f27494ffd5f4ab4";

    [Fact]
    [Trait("AC", "Capture-AC8")]
    public void Plan_WhenSourceAndTargetBothChangedToTheSameBytes_ListsItUnchanged()
    {
        using Sandbox sandbox = new();
        (string source, string target) = ChangeBothToSharedContent(sandbox);

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(0, plan.ExitCode);
        Assert.Equal(
            "Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 4 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(SharedContent, File.ReadAllText(source));
        Assert.Equal(SharedContent, File.ReadAllText(target));
    }

    [Theory]
    [Trait("AC", "Capture-AC8")]
    [InlineData("apply")]
    [InlineData("import")]
    public void Verb_WhenSourceAndTargetBothChangedToTheSameBytes_RecordsTheSharedHash(string verb)
    {
        using Sandbox sandbox = new();
        (string source, string target) = ChangeBothToSharedContent(sandbox);

        RunResult run = sandbox.Run(verb, "--repo", sandbox.Repo);

        Assert.Equal(0, run.ExitCode);
        Assert.Equal(SharedHash, RecordedHash(sandbox, target));
        Assert.Equal(SharedContent, File.ReadAllText(source));
        Assert.Equal(SharedContent, File.ReadAllText(target));
    }

    private static (string Source, string Target) ChangeBothToSharedContent(Sandbox sandbox)
    {
        sandbox.ApplyStandardFixture();
        string source = Path.Combine(sandbox.Repo, "git", "gitignore");
        string target = Path.Combine(sandbox.Home, ".gitignore");
        File.WriteAllText(source, SharedContent);
        File.WriteAllText(target, SharedContent);
        return (source, target);
    }

    private static string RecordedHash(Sandbox sandbox, string target)
    {
        using JsonDocument state = JsonDocument.Parse(File.ReadAllText(Path.Combine(sandbox.State, "state.json")));
        return state.RootElement.GetProperty("entries").EnumerateArray()
            .Single(entry => entry.GetProperty("target").GetString() == target)
            .GetProperty("sha256").GetString()!;
    }
}
