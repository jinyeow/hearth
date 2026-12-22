# Base: red "FAIL: apply did not set the mode on every file of the folder source"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
New-Item -ItemType Directory -Path (Join-Path $sandbox.Repo 'ssh/keys') | Out-Null
Write-FileWithMode -Path (Join-Path $sandbox.Repo 'ssh/config') -Content 'Host a' -Mode '644'
Write-FileWithMode -Path (Join-Path $sandbox.Repo 'ssh/keys/rotate.sh') -Content 'echo rotate' -Mode '755'
Write-Manifest -Sandbox $sandbox -Source 'ssh' -Target '{home}/.ssh' -ModeJson '"600"'

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')

$files = 'config', 'keys/rotate.sh' | ForEach-Object { Get-Mode -Path (Join-Path $sandbox.Home ".ssh/$_") }
"File modes: $($files -join ', ')"
if ($apply.ExitCode -ne 0 -or ($files -join ',') -ne '0600,0600')
{
    "FAIL: apply did not set the mode on every file of the folder source (exit $($apply.ExitCode))"
    exit 1
}
$closed = '.ssh', '.ssh/keys' | Where-Object { -not ([System.IO.File]::GetUnixFileMode((Join-Path $sandbox.Home $_)) -band [System.IO.UnixFileMode]::UserExecute) }
if ($closed)
{
    "FAIL: apply took the owner's execute bit from the folder $($closed -join ', ')"
    exit 1
}
'PASS: every file of the folder source has mode 0600, and its owner can open each folder'
exit 0
