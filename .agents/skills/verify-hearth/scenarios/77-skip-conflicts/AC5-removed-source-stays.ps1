# Base: red "FAIL: apply --skip-conflicts did not skip the Conflict of a removed source"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out -Count 2
Invoke-FirstApply -Hearth $hearth -Sandbox $sandbox
Write-Target -Sandbox $sandbox -Index 1 -Content 'edited'
Remove-Item -LiteralPath (Get-SourcePath -Sandbox $sandbox -Index 1)
$entryBefore = Read-StateEntry -Sandbox $sandbox -Index 1

$run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply', '--skip-conflicts')

if ($run.ExitCode -ne 3 -or -not (Test-SkippedLine -Run $run -Conflicts 1))
{
    "FAIL: apply --skip-conflicts did not skip the Conflict of a removed source (exit $($run.ExitCode))"
    exit 1
}
$target = Read-Target -Sandbox $sandbox -Index 1
$entryAfter = Read-StateEntry -Sandbox $sandbox -Index 1
"f01 holds '$target', State entry $entryBefore -> $entryAfter"
$plan = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('plan')
if ($target -cne 'edited' -or $entryBefore -eq '<absent>' -or $entryAfter -ne $entryBefore -or $plan.ExitCode -ne 3 -or $plan.Output -notmatch 'Apply is blocked by 1 conflict')
{
    "FAIL: the skipped Conflict did not stay on disk, in the State and in the next plan (plan exit $($plan.ExitCode))"
    exit 1
}
'PASS: the edited target of a removed source stayed on disk and in the State, and plan still lists the Conflict'
exit 0
