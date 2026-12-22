# Base: red "FAIL: apply did not refuse --force with --skip-conflicts"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-MixedPlan -Hearth $hearth -Out $Out -Conflict
$before = Get-MachineSnapshot -Sandbox $sandbox

$run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply', '--force', '--skip-conflicts')

if ($run.ExitCode -ne 1 -or $run.Error -notmatch 'error: --force and --skip-conflicts cannot be used together\.')
{
    "FAIL: apply did not refuse --force with --skip-conflicts (exit $($run.ExitCode))"
    exit 1
}
if ((Get-MachineSnapshot -Sandbox $sandbox) -ne $before)
{
    'FAIL: apply changed a target or the State after it refused the options'
    exit 1
}
'PASS: apply refused --force with --skip-conflicts and wrote nothing'
exit 0
