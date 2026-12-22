# Base: same
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-MixedPlan -Hearth $hearth -Out $Out -Conflict
$before = Get-MachineSnapshot -Sandbox $sandbox

$run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')

if ($run.ExitCode -ne 3 -or $run.Output -notmatch 'Apply is blocked by 1 conflict' -or (Get-MachineSnapshot -Sandbox $sandbox) -ne $before)
{
    "FAIL: plain apply did not stop at the Conflict with nothing written (exit $($run.ExitCode))"
    exit 1
}
'PASS: plain apply stopped at the Conflict and wrote nothing'
exit 0
