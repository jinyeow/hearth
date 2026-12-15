# Base: same
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$fixture = Initialize-Fixture -Out $Out
Initialize-PendingWrite -Hearth $hearth -Fixture $fixture

$apply = Invoke-Hearth -Hearth $hearth -Fixture $fixture -Arguments @('apply')
$plan = Invoke-Hearth -Hearth $hearth -Fixture $fixture -Arguments @('plan')

$pending = Test-Path -LiteralPath (Join-Path $fixture.State 'pending.json')
"pending.json after apply: $pending"
if ($apply.ExitCode -ne 0 -or $pending -or $plan.ExitCode -ne 0)
{
    "FAIL: apply did not settle the pending write (apply exit $($apply.ExitCode), plan exit $($plan.ExitCode))"
    exit 1
}
'PASS: apply settled the pending write, and the next plan shows no change'
exit 0
