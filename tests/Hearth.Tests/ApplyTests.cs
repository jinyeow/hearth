using System.Security.Cryptography;
using Hearth.Tests.Support;

namespace Hearth.Tests;

public class ApplyTests
{
    [Fact]
    [Trait("AC", "AC2")]
    public void Apply_OnEmptyMachine_WritesCopiesAndRecordsState()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);
        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        foreach ((string source, string target) in sandbox.StandardFixtureFiles())
        {
            Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(target));
        }

        sandbox.AssertNoLinks();
        Assert.Equal(4, sandbox.ReadStateEntryCount());
        foreach ((string source, _) in sandbox.StandardFixtureFiles())
        {
            byte[] bytes = File.ReadAllBytes(source);
            string stored = Path.Combine(sandbox.State, "content", Convert.ToHexStringLower(SHA256.HashData(bytes)));
            Assert.Equal(bytes, File.ReadAllBytes(stored));
        }

        Assert.Equal(0, plan.ExitCode);
        Assert.Equal(
            "Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 4 unchanged.",
            plan.Output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')[^1]);
        Assert.DoesNotContain("  + ", plan.Output, StringComparison.Ordinal);
    }
}
