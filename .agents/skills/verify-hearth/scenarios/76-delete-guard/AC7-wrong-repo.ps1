# Base: red "FAIL: apply on another repo did not stop at the Delete guard"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
$null = Initialize-Applied -Hearth $hearth -Sandbox $sandbox -Name 'repo-a' -Modules ([ordered]@{ a = 8 })
$other = Initialize-DotfilesRepo -Sandbox $sandbox -Name 'repo-b' -Modules ([ordered]@{ z = 1 })

$run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $other -Arguments @('apply')

$left = Get-TargetCount -Sandbox $sandbox -Module 'a'
"Targets of repo-a left: $left"
if ($run.ExitCode -ne 3 -or -not (Test-GuardLine -Run $run -Deletes 8 -Targets 8) -or $left -ne 8)
{
    "FAIL: apply on another repo did not stop at the Delete guard (exit $($run.ExitCode), $left targets left)"
    exit 1
}
'PASS: apply on another repo stopped at the Delete guard and deleted nothing'
exit 0
