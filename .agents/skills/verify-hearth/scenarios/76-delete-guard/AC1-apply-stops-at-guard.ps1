# Base: red "FAIL: apply did not stop at the Delete guard"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
$dotfiles = Initialize-Applied -Hearth $hearth -Sandbox $sandbox -Name 'repo' -Modules ([ordered]@{ a = 10 })
Remove-Source -Repo $dotfiles -Module 'a' -Count 6
$before = Get-StateHash -Sandbox $sandbox

$run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $dotfiles -Arguments @('apply')

$left = Get-TargetCount -Sandbox $sandbox -Module 'a'
"Targets left: $left"
if ($run.ExitCode -ne 4 -or -not (Test-GuardLine -Run $run -Deletes 6 -Targets 10))
{
    "FAIL: apply did not stop at the Delete guard (exit $($run.ExitCode), $left targets left)"
    exit 1
}
if ($left -ne 10 -or (Get-StateHash -Sandbox $sandbox) -ne $before)
{
    "FAIL: apply changed targets or the State when the Delete guard stopped it"
    exit 1
}
'PASS: apply stopped at the Delete guard and changed nothing'
exit 0
