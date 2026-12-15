using Hearth.Tests.Support;

namespace Hearth.Tests;

public class ManifestValidationTests
{
    [Theory]
    [InlineData("{ \"version\": 1, ", "invalid JSON")]
    [InlineData("[]", "the top level must be an object.")]
    [InlineData("{ \"modules\": {} }", "'version' must be 1.")]
    [InlineData("{ \"version\": 2, \"modules\": {} }", "'version' must be 1.")]
    [InlineData("{ \"version\": \"1\", \"modules\": {} }", "'version' must be 1.")]
    [InlineData("{ \"version\": 1 }", "'modules' must be an object")]
    [InlineData("{ \"version\": 1, \"modules\": { \"git\": {} } }", "modules.git must be a list of placements.")]
    [InlineData("{ \"version\": 1, \"modules\": { \"git\": [ \"git/gitignore\" ] } }", "modules.git[0] must be an object with a 'source' string.")]
    [InlineData("{ \"version\": 1, \"modules\": { \"git\": [ { \"target\": \"{home}/.gitignore\" } ] } }", "modules.git[0] must be an object with a 'source' string.")]
    [InlineData("{ \"version\": 1, \"modules\": { \"git\": [ { \"source\": \"git/gitignore\" } ] } }", "modules.git[0] (source 'git/gitignore') has no 'target'.")]
    [InlineData("{ \"version\": 1, \"modules\": { \"git\": [ { \"source\": \"git/gitignore\", \"target\": 1 } ] } }", "'target' must be a path or an object")]
    [InlineData("{ \"version\": 1, \"modules\": { \"git\": [ { \"source\": \"git/gitignore\", \"target\": { \"linux\": 1 } } ] } }", "'target.linux' must be a path.")]
    [InlineData("{ \"version\": 1, \"modules\": { \"git\": [ { \"source\": \"git/gitignore\", \"target\": \"{home}/.gitignore\", \"onlyIfParentExists\": \"yes\" } ] } }", "modules.git[0] (source 'git/gitignore'): 'onlyIfParentExists' must be true or false.")]
    [InlineData("{ \"version\": 1, \"modules\": { \"git\": [ { \"source\": \"git/gitignore\", \"target\": \".gitignore\" } ] } }", "modules.git[0] (source 'git/gitignore'): the target '.gitignore' is not an absolute path.")]
    [InlineData("{ \"version\": 1, \"modules\": { \"git\": [ { \"source\": \"git/gitignore\", \"target\": \"\" } ] } }", "modules.git[0] (source 'git/gitignore'): the target '' is not an absolute path.")]
    public void Plan_WithInvalidManifest_FailsNamingTheManifestAndTheProblem(string manifest, string expectedError)
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        sandbox.WriteManifest(manifest);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.StartsWith($"error: {Path.Combine(sandbox.Repo, "hearth.jsonc")}: ", result.Error, StringComparison.Ordinal);
        Assert.Contains(expectedError, result.Error, StringComparison.Ordinal);
    }
}
