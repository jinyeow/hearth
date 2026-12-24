# Base: red "FAIL: apply did not report a Conflict for the edited target"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out -Files 'README.md', 'init.lua'
Write-Manifest -Sandbox $sandbox
Invoke-FirstApply -Hearth $hearth -Sandbox $sandbox
$target = Join-Path $sandbox.Home 'app/README.md'
Set-Content -LiteralPath $target -Value 'edited' -NoNewline
Write-Manifest -Sandbox $sandbox -IgnoreJson '["README.md"]'

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')

if ($apply.ExitCode -ne 3 -or $apply.Output -notmatch 'x conflict\s+~/app/README\.md')
{
    "FAIL: apply did not report a Conflict for the edited target (exit $($apply.ExitCode))"
    exit 1
}
if (-not (Test-Path -LiteralPath $target) -or (Get-Content -LiteralPath $target -Raw) -cne 'edited')
{
    'FAIL: apply lost the edit of a newly ignored target'
    exit 1
}
'PASS: apply reported a Conflict for the edited target and kept it'
exit 0
