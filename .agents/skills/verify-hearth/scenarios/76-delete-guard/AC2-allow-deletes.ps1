# Base: red "FAIL: apply --allow-deletes did not delete the targets"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
$dotfiles = Initialize-Applied -Hearth $hearth -Sandbox $sandbox -Name 'repo' -Modules ([ordered]@{ a = 10 })
Remove-Source -Repo $dotfiles -Module 'a' -Count 6

$run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $dotfiles -Arguments @('apply', '--allow-deletes')

$left = Get-TargetCount -Sandbox $sandbox -Module 'a'
"Targets left: $left"
if ($run.ExitCode -ne 0 -or $left -ne 4)
{
    "FAIL: apply --allow-deletes did not delete the targets (exit $($run.ExitCode), $left targets left)"
    exit 1
}
'PASS: apply --allow-deletes deleted the 6 targets'
exit 0
