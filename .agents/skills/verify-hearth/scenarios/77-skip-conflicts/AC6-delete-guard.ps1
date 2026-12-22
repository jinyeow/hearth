# Base: red "FAIL: the Delete guard did not stop apply --skip-conflicts"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out -Count 10
Invoke-FirstApply -Hearth $hearth -Sandbox $sandbox
foreach ($index in 1..3) { Write-Target -Sandbox $sandbox -Index $index -Content 'edited' }
foreach ($index in 1..9) { Remove-Item -LiteralPath (Get-SourcePath -Sandbox $sandbox -Index $index) }
$before = Get-MachineSnapshot -Sandbox $sandbox

$guarded = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply', '--skip-conflicts')
$guardLine = $guarded.Output -match 'Apply is blocked: 6 deletes, more than half of the 10 targets in the State'
if ($guarded.ExitCode -ne 4 -or -not $guardLine -or $guarded.Output -match 'Apply skipped' -or (Get-MachineSnapshot -Sandbox $sandbox) -ne $before)
{
    "FAIL: the Delete guard did not stop apply --skip-conflicts with nothing written (exit $($guarded.ExitCode))"
    exit 1
}

$allowed = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -Arguments @('apply', '--skip-conflicts', '--allow-deletes')
$contents = (1..10 | ForEach-Object { Read-Target -Sandbox $sandbox -Index $_ }) -join '|'
"Targets: $contents"
$expected = (@('edited') * 3 + @('<absent>') * 6 + @('source 10')) -join '|'
if ($allowed.ExitCode -ne 3 -or -not (Test-SkippedLine -Run $allowed -Conflicts 3) -or $contents -cne $expected)
{
    "FAIL: apply --skip-conflicts --allow-deletes did not delete 6 targets and keep 3 Conflicts (exit $($allowed.ExitCode))"
    exit 1
}
'PASS: the Delete guard stopped apply --skip-conflicts, and --allow-deletes deleted 6 targets and kept 3 Conflicts'
exit 0
