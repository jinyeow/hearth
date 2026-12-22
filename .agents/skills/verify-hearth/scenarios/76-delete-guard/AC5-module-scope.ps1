# Base: red "FAIL: apply a did not stop at the Delete guard"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
$dotfiles = Initialize-Applied -Hearth $hearth -Sandbox $sandbox -Name 'repo' -Modules ([ordered]@{ a = 8; b = 12 })
Remove-Source -Repo $dotfiles -Module 'a' -Count 6

$scoped = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $dotfiles -Arguments @('apply', 'a')
$afterScoped = Get-TargetCount -Sandbox $sandbox -Module 'a'
if ($scoped.ExitCode -ne 4 -or -not (Test-GuardLine -Run $scoped -Deletes 6 -Targets 8) -or $afterScoped -ne 8)
{
    "FAIL: apply a did not stop at the Delete guard (exit $($scoped.ExitCode), $afterScoped targets left in a)"
    exit 1
}

$whole = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $dotfiles -Arguments @('apply')
$leftA = Get-TargetCount -Sandbox $sandbox -Module 'a'
$leftB = Get-TargetCount -Sandbox $sandbox -Module 'b'
"Targets left: a $leftA, b $leftB"
if ($whole.ExitCode -ne 0 -or $leftA -ne 2 -or $leftB -ne 12)
{
    "FAIL: apply of every Module did not delete 6 of 20 targets (exit $($whole.ExitCode))"
    exit 1
}
'PASS: apply a stopped at 6 of 8, and apply of every Module deleted 6 of 20'
exit 0
