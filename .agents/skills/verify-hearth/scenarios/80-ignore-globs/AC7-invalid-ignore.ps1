# Base: red "FAIL: plan accepted ignore"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out -Files 'init.lua'
Set-Content -LiteralPath (Join-Path $sandbox.Repo 'single.txt') -Value 'single' -NoNewline
$cases = @(
    '"*.md"', '["*.md", 5]', '[""]', '["!"]', '["/"]', '["a//b"]', '["[a-z].md"]', '["a\\b"]', '["a**b"]', '["#notes"]', '["notes "]'
) | ForEach-Object { @{ Ignore = $_; Source = 'app' } }
$cases += @{ Ignore = '["*.md"]'; Source = 'single.txt' }
foreach ($case in $cases)
{
    Write-Manifest -Sandbox $sandbox -IgnoreJson $case.Ignore -Source $case.Source
    $run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('plan')
    if ($run.ExitCode -ne 1 -or $run.Error -notmatch "modules\.app\[0\] \(source '$([regex]::Escape($case.Source))'\): 'ignore'")
    {
        "FAIL: plan accepted ignore $($case.Ignore) on $($case.Source) or did not name it (exit $($run.ExitCode))"
        exit 1
    }
}
'PASS: plan refused each invalid ignore and named the Placement'
exit 0
