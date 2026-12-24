# Base: red "FAIL: apply did not deploy an ignored file through its own Placement"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo

$sandbox = Initialize-Sandbox -Out (Join-Path $Out 'overlap') -Files 'init.lua', 'keys/id'
Write-Manifest -Sandbox $sandbox -IgnoreJson '["/keys/id"]' -ExtraPlacement '{ "source": "app/keys/id", "target": "{home}/app/keys/id" }'
$overlap = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')
$deployed = Get-Deployed -Sandbox $sandbox
"Deployed: $deployed"
if ($overlap.ExitCode -ne 0 -or $deployed -cne 'init.lua keys/id')
{
    "FAIL: apply did not deploy an ignored file through its own Placement (exit $($overlap.ExitCode))"
    exit 1
}

$linked = Initialize-Sandbox -Out (Join-Path $Out 'link') -Files 'init.lua'
$outside = Join-Path $Out 'outside.txt'
Set-Content -LiteralPath $outside -Value 'outside' -NoNewline
New-Item -ItemType SymbolicLink -Path (Join-Path $linked.Repo 'app/outside.txt') -Target $outside | Out-Null
Write-Manifest -Sandbox $linked -IgnoreJson '["outside.txt"]'
$link = Invoke-Hearth -Hearth $hearth -Sandbox $linked -Arguments @('apply')
$deployed = Get-Deployed -Sandbox $linked
"Deployed: $deployed"
if ($link.ExitCode -ne 0 -or $deployed -cne 'init.lua')
{
    "FAIL: an ignored link out of the repo still stopped apply (exit $($link.ExitCode))"
    exit 1
}
'PASS: an ignored file can have its own Placement, and an ignored link out of the repo is no error'
exit 0
