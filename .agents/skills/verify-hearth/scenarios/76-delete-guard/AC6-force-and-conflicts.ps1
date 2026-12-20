# Base: red "FAIL: apply did not print both blocked lines"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
$sandbox = Initialize-Sandbox -Out $Out
$dotfiles = Initialize-Applied -Hearth $hearth -Sandbox $sandbox -Name 'repo' -Modules ([ordered]@{ a = 10 })
foreach ($index in 1..3)
{
    Set-Content -LiteralPath (Join-Path -Path $sandbox.Home -ChildPath 'a' -AdditionalChildPath ('f{0:d2}.txt' -f $index)) -Value 'edited' -NoNewline
}
Remove-Source -Repo $dotfiles -Module 'a' -Count 9

$plain = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $dotfiles -Arguments @('apply')
if ($plain.ExitCode -ne 3 -or $plain.Output -notmatch 'Apply is blocked by 3 conflict' -or -not (Test-GuardLine -Run $plain -Deletes 6 -Targets 10))
{
    "FAIL: apply did not print both blocked lines (exit $($plain.ExitCode))"
    exit 1
}

$forced = Invoke-Hearth -Hearth $hearth -Sandbox $sandbox -RepoPath $dotfiles -Arguments @('apply', '--force')
$left = Get-TargetCount -Sandbox $sandbox -Module 'a'
$edited = Get-Content -LiteralPath (Join-Path $sandbox.Home 'a/f01.txt') -Raw
"Targets left: $left, f01.txt holds '$edited'"
if ($forced.ExitCode -ne 3 -or -not (Test-GuardLine -Run $forced -Deletes 9 -Targets 10) -or $left -ne 10 -or $edited -ne 'edited')
{
    "FAIL: apply --force did not stop at the Delete guard (exit $($forced.ExitCode), $left targets left)"
    exit 1
}
'PASS: apply printed both blocked lines, and apply --force stopped at 9 of 10 deletes'
exit 0
