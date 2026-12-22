# Base: same
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out -Count 2
Invoke-FirstApply -Hearth $hearth -Sandbox $sandbox
foreach ($verb in @('plan', 'capture', 'import'))
{
    $run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @($verb, '--skip-conflicts')
    if ($run.ExitCode -ne 1 -or $run.Error -notmatch '--skip-conflicts')
    {
        "FAIL: $verb accepted --skip-conflicts (exit $($run.ExitCode))"
        exit 1
    }
}
'PASS: plan, capture and import refuse --skip-conflicts'
exit 0
