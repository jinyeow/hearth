# Base: red "FAIL: plan did not list the newly ignored target as a delete"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out -Files 'README.md', 'init.lua'
Write-Manifest -Sandbox $sandbox
Invoke-FirstApply -Hearth $hearth -Sandbox $sandbox
Write-Manifest -Sandbox $sandbox -IgnoreJson '["README.md"]'

$plan = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('plan')
if ($plan.ExitCode -ne 2 -or $plan.Output -notmatch '- delete\s+~/app/README\.md')
{
    "FAIL: plan did not list the newly ignored target as a delete (exit $($plan.ExitCode))"
    exit 1
}

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')
$deployed = Get-Deployed -Sandbox $sandbox
$source = Test-Path -LiteralPath (Join-Path $sandbox.Repo 'app/README.md')
"Deployed: $deployed, source kept: $source"
if ($apply.ExitCode -ne 0 -or $deployed -cne 'init.lua' -or -not $source)
{
    "FAIL: apply did not delete the newly ignored target only (exit $($apply.ExitCode))"
    exit 1
}
'PASS: plan listed the newly ignored target as a delete, and apply deleted it'
exit 0
