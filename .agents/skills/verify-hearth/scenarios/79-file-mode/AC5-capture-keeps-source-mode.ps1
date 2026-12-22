# Base: red "FAIL: capture changed the mode of the source"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
$source = Join-Path $sandbox.Repo 'ssh/config'
Write-FileWithMode -Path $source -Content 'Host a' -Mode '644'
Write-Manifest -Sandbox $sandbox -Source 'ssh/config' -Target '{home}/.ssh/config' -ModeJson '"0600"'
Invoke-FirstApply -Hearth $hearth -Sandbox $sandbox
Write-FileWithMode -Path (Join-Path $sandbox.Home '.ssh/config') -Content 'Host edited' -Mode '600'

$capture = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('capture')

$content = Get-Content -LiteralPath $source -Raw
$mode = Get-Mode -Path $source
"The source holds '$content' with mode $mode"
if ($capture.ExitCode -ne 0 -or $content -cne 'Host edited')
{
    "FAIL: capture did not copy the edit to the source (exit $($capture.ExitCode))"
    exit 1
}
if ($mode -ne '0644')
{
    "FAIL: capture changed the mode of the source from 0644 to $mode"
    exit 1
}
$plan = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('plan')
if ($plan.ExitCode -ne 0)
{
    "FAIL: plan shows a change after capture (exit $($plan.ExitCode))"
    exit 1
}
'PASS: capture copied the content, kept the source at 0644, and plan shows no change'
exit 0
