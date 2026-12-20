# Base: same
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
foreach ($case in @(@{ Name = 'share'; Total = 20; Drop = 6 }, @{ Name = 'count'; Total = 6; Drop = 5 }))
{
    $sandbox = Initialize-Sandbox -Out (Join-Path $Out $case.Name)
    $dotfiles = Initialize-Applied -Hearth $hearth -Sandbox $sandbox -Name 'repo' -Modules ([ordered]@{ a = $case.Total })
    Remove-Source -Repo $dotfiles -Module 'a' -Count $case.Drop

    $run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $dotfiles -Arguments @('apply')

    $left = Get-TargetCount -Sandbox $sandbox -Module 'a'
    "Deleting $($case.Drop) of $($case.Total): exit $($run.ExitCode), $left targets left"
    if ($run.ExitCode -ne 0 -or $left -ne ($case.Total - $case.Drop))
    {
        "FAIL: apply did not delete $($case.Drop) of $($case.Total) targets"
        exit 1
    }
}
'PASS: apply deleted 6 of 20 and 5 of 6 targets'
exit 0
