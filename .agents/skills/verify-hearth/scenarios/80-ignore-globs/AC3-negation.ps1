# Base: red "FAIL: apply did not follow the ! rule"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$cases = @(
    @{ Name = 'file'; Ignore = '["*.md", "!keep.md"]'; Expected = 'docs/keep.md init.lua keep.md' }
    @{ Name = 'last-wins'; Ignore = '["!keep.md", "*.md"]'; Expected = 'init.lua' }
    @{ Name = 'ignored-parent'; Ignore = '["docs/", "!docs/keep.md"]'; Expected = 'drop.md init.lua keep.md' }
)
foreach ($case in $cases)
{
    $sandbox = Initialize-Sandbox -Out (Join-Path $Out $case.Name) -Files 'init.lua', 'keep.md', 'drop.md', 'docs/keep.md', 'docs/drop.md'
    Write-Manifest -Sandbox $sandbox -IgnoreJson $case.Ignore

    $apply = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply')

    $deployed = Get-Deployed -Sandbox $sandbox
    "$($case.Ignore) deployed: $deployed"
    if ($apply.ExitCode -ne 0 -or $deployed -cne $case.Expected)
    {
        "FAIL: apply did not follow the ! rule for $($case.Ignore) (exit $($apply.ExitCode))"
        exit 1
    }
}
'PASS: ! brings a file back, the last match wins, and an ignored folder stays ignored'
exit 0
