# Base: red "FAIL: plan did not list the mode change"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
Write-FileWithMode -Path (Join-Path $sandbox.Repo 'ssh/config') -Content 'Host a' -Mode '644'
Write-Manifest -Sandbox $sandbox -Source 'ssh/config' -Target '{home}/.ssh/config'
Invoke-FirstApply -Hearth $hearth -Sandbox $sandbox
Write-Manifest -Sandbox $sandbox -Source 'ssh/config' -Target '{home}/.ssh/config' -ModeJson '"0600"'

$plan = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('plan')
if ($plan.ExitCode -ne 2 -or $plan.Output -notmatch '~ modify\s+~/\.ssh/config\s+mode 0644 -> 0600')
{
    "FAIL: plan did not list the mode change (exit $($plan.ExitCode))"
    exit 1
}

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')
$mode = Get-Mode -Path (Join-Path $sandbox.Home '.ssh/config')
if ($apply.ExitCode -ne 0 -or $mode -ne '0600')
{
    "FAIL: apply did not change the mode of a deployed target (exit $($apply.ExitCode), mode $mode)"
    exit 1
}
'PASS: plan listed mode 0644 -> 0600, and apply set it'
exit 0
