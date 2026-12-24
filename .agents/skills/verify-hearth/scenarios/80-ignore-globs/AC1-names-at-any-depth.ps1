# Base: red "FAIL: apply did not leave out README.md and \*\.log"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out -Files 'README.md', 'debug.log', 'init.lua', 'lua/README.md', 'lua/debug.log', 'lua/keys.lua', 'readme.md.txt'
Write-Manifest -Sandbox $sandbox -IgnoreJson '["README.md", "*.log"]'

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')

$deployed = Get-Deployed -Sandbox $sandbox
"Deployed: $deployed"
if ($apply.ExitCode -ne 0 -or $deployed -cne 'init.lua lua/keys.lua readme.md.txt' -or $apply.Output -cmatch 'README\.md|debug\.log')
{
    "FAIL: apply did not leave out README.md and *.log (exit $($apply.ExitCode))"
    exit 1
}
$plan = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('plan')
if ($plan.ExitCode -ne 0 -or $plan.Output -cmatch 'README\.md|debug\.log')
{
    "FAIL: plan lists an ignored file or a change after apply (exit $($plan.ExitCode))"
    exit 1
}
'PASS: ignored names at any depth are not deployed or listed, and plan shows no change'
exit 0
