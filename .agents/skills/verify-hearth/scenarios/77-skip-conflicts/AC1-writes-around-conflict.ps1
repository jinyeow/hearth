# Base: red "FAIL: apply --skip-conflicts did not write around the Conflict"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-MixedPlan -Hearth $hearth -Out $Out -Conflict
$entryBefore = Read-StateEntry -Sandbox $sandbox -Index 1

$run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply', '--skip-conflicts')

$written = Test-MixedPlanWritten -Sandbox $sandbox
if ($run.ExitCode -ne 3 -or -not $written -or -not (Test-SkippedLine -Run $run -Conflicts 1) -or $run.Output -match 'Apply is blocked')
{
    "FAIL: apply --skip-conflicts did not write around the Conflict (exit $($run.ExitCode), others written: $written)"
    exit 1
}
$target = Read-Target -Sandbox $sandbox -Index 1
$entryAfter = Read-StateEntry -Sandbox $sandbox -Index 1
"f01 holds '$target', State entry $entryBefore -> $entryAfter"
if ($target -cne 'edited' -or $entryBefore -eq '<absent>' -or $entryAfter -ne $entryBefore)
{
    'FAIL: apply --skip-conflicts changed the target or the State entry of the Conflict'
    exit 1
}
'PASS: apply --skip-conflicts wrote the add, modify and delete, and left the Conflict as it was'
exit 0
