# Base: same
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
$target = Join-Path $sandbox.Home '.ssh/config'
Write-FileWithMode -Path (Join-Path $sandbox.Repo 'ssh/config') -Content 'Host a' -Mode '644'
Write-Manifest -Sandbox $sandbox -Source 'ssh/config' -Target '{home}/.ssh/config' -ModeJson '"0600"'
Invoke-FirstApply -Hearth $hearth -Sandbox $sandbox
Write-FileWithMode -Path $target -Content 'Host edited' -Mode '644'

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')

$content = Get-Content -LiteralPath $target -Raw
$mode = Get-Mode -Path $target
if ($apply.ExitCode -ne 0 -or $apply.Output -notmatch '\* drift\s+~/\.ssh/config' -or $content -cne 'Host edited' -or $mode -ne '0644')
{
    "FAIL: apply did not leave the drifted target alone (exit $($apply.ExitCode), content '$content', mode $mode)"
    exit 1
}
'PASS: apply listed the target as drift and kept its content and its mode 0644'
exit 0
