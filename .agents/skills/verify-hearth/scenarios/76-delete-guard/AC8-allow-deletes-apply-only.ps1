# Base: same
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
$dotfiles = Initialize-Applied -Hearth $hearth -Sandbox $sandbox -Name 'repo' -Modules ([ordered]@{ a = 2 })
foreach ($verb in @('plan', 'capture', 'import'))
{
    $run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $dotfiles -Arguments @($verb, '--allow-deletes')
    if ($run.ExitCode -ne 1 -or $run.Error -notmatch '--allow-deletes')
    {
        "FAIL: $verb accepted --allow-deletes (exit $($run.ExitCode))"
        exit 1
    }
}
'PASS: plan, capture and import refuse --allow-deletes'
exit 0
