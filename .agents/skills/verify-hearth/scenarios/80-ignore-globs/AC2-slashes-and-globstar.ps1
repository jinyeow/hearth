# Base: red "FAIL: apply did not follow the slash and \*\* rules"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out -Files @(
    'notes.md', 'lua/notes.md',
    'cache/a.bin', 'lua/cache/deep/b.bin', 'bin/cache',
    'docs/top.txt', 'docs/a/b/deep.txt', 'docs/a/page.md', 'lua/docs/other.txt'
)
Write-Manifest -Sandbox $sandbox -IgnoreJson '["/notes.md", "cache/", "docs/**/*.txt"]'

$apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')

$deployed = Get-Deployed -Sandbox $sandbox
"Deployed: $deployed"
if ($apply.ExitCode -ne 0 -or $deployed -cne 'bin/cache docs/a/page.md lua/docs/other.txt lua/notes.md')
{
    "FAIL: apply did not follow the slash and ** rules (exit $($apply.ExitCode))"
    exit 1
}
'PASS: /notes.md, cache/ and docs/**/*.txt left out what git would'
exit 0
