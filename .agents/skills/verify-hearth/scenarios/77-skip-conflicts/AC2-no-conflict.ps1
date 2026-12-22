# Base: red "FAIL: apply --skip-conflicts without a Conflict did not exit 0"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-MixedPlan -Hearth $hearth -Out $Out

$run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply', '--skip-conflicts')

$written = Test-MixedPlanWritten -Sandbox $sandbox
if ($run.ExitCode -ne 0 -or -not $written -or $run.Output -match 'Apply skipped')
{
    "FAIL: apply --skip-conflicts without a Conflict did not exit 0 with every change written (exit $($run.ExitCode), written: $written)"
    exit 1
}
'PASS: apply --skip-conflicts without a Conflict wrote every change and exited 0'
exit 0
