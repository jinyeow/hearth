# Base: same
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
Write-FileWithMode -Path (Join-Path $sandbox.Repo 'ssh/config') -Content 'Host a' -Mode '640'
Write-FileWithMode -Path (Join-Path $sandbox.Repo 'ssh/rotate.sh') -Content 'echo rotate' -Mode '755'
Write-Manifest -Sandbox $sandbox -Source 'ssh' -Target '{home}/.ssh'

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')

$modes = ('config', 'rotate.sh' | ForEach-Object { Get-Mode -Path (Join-Path $sandbox.Home ".ssh/$_") }) -join ','
if ($apply.ExitCode -ne 0 -or $modes -ne '0640,0755')
{
    "FAIL: apply did not give each target the mode of its source (exit $($apply.ExitCode), modes $modes)"
    exit 1
}
'PASS: without a mode, each target has the mode of its source'
exit 0
