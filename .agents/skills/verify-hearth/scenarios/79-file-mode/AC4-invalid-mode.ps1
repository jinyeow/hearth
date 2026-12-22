# Base: red "FAIL: plan accepted the mode"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
Write-FileWithMode -Path (Join-Path $sandbox.Repo 'ssh/config') -Content 'Host a' -Mode '644'
foreach ($value in '"0999"', '"rw"', '"4755"', '"60"', '600')
{
    Write-Manifest -Sandbox $sandbox -Source 'ssh/config' -Target '{home}/.ssh/config' -ModeJson $value
    $run = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('plan')
    if ($run.ExitCode -ne 1 -or $run.Error -notmatch "modules\.ssh\[0\].*'mode' must be a string of three octal digits")
    {
        "FAIL: plan accepted the mode $value or did not name it (exit $($run.ExitCode))"
        exit 1
    }
}
'PASS: plan refused each invalid mode and named the Placement'
exit 0
