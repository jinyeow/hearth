# Base: same
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out -Files 'init.lua', 'private.key', '.DS_Store'
Set-Content -LiteralPath (Join-Path $sandbox.Repo '.gitignore') -Value '*.key'
git -C $sandbox.Repo init --quiet
git -C $sandbox.Repo check-ignore --quiet app/private.key
if ($LASTEXITCODE -ne 0) { throw [System.InvalidOperationException]::new('git does not ignore app/private.key in the fixture.') }
Write-Manifest -Sandbox $sandbox

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')

$deployed = Get-Deployed -Sandbox $sandbox
"Deployed: $deployed"
if ($apply.ExitCode -ne 0 -or $deployed -cne '.DS_Store init.lua private.key')
{
    "FAIL: apply left out a file that no ignore pattern names (exit $($apply.ExitCode))"
    exit 1
}
'PASS: without ignore, apply deployed every file, also the gitignored one'
exit 0
