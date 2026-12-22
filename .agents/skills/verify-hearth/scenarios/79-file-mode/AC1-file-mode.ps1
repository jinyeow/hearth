# Base: red "FAIL: apply did not set the mode of the Placement"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
Write-FileWithMode -Path (Join-Path $sandbox.Repo 'ssh/config') -Content 'Host a' -Mode '644'
Write-Manifest -Sandbox $sandbox -Source 'ssh/config' -Target '{home}/.ssh/config' -ModeJson '"0600"'

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')
$plan = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('plan')

$mode = Get-Mode -Path (Join-Path $sandbox.Home '.ssh/config')
if ($apply.ExitCode -ne 0 -or $mode -ne '0600' -or $plan.ExitCode -ne 0)
{
    "FAIL: apply did not set the mode of the Placement (apply exit $($apply.ExitCode), mode $mode, plan exit $($plan.ExitCode))"
    exit 1
}
'PASS: the target of a 0644 source has mode 0600, and plan shows no change'
exit 0
