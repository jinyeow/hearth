# Base: red "FAIL: plan did not report the Delete guard"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
$dotfiles = Initialize-Applied -Hearth $hearth -Sandbox $sandbox -Name 'repo' -Modules ([ordered]@{ a = 10 })
Remove-Source -Repo $dotfiles -Module 'a' -Count 6

$run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $dotfiles -Arguments @('plan')

if ($run.ExitCode -ne 4 -or -not (Test-GuardLine -Run $run -Deletes 6 -Targets 10))
{
    "FAIL: plan did not report the Delete guard (exit $($run.ExitCode))"
    exit 1
}
'PASS: plan reported the Delete guard and exited 4'
exit 0
