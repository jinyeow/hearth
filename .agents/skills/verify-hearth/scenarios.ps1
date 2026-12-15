#Requires -Version 7
<#
.SYNOPSIS
The Scenario runner: runs a spec's frozen scenarios against a commit and prints one Evidence row
per scenario.

.DESCRIPTION
Reads scenarios/<Spec>/ in this checkout and checks every file against frozen.sha256. When a file
changed or is gone, it names the file, prints no row and exits 1. Otherwise it runs each
AC<n>-<slug>.ps1 with -Repo <detached worktree of Commit> and -Out <folder>, in its own HOME and
temp folder, and removes the worktree after. NUGET_PACKAGES keeps the caller's package cache, so
a scenario that publishes hearth does not download its packages again.

It prints each transcript, then one row per scenario:
| <scenario> | <commit> | <exit code> | <key output> | <PASS, RED or FAIL> |
The key output is the last non-empty line. PASS is exit 0. RED is a non-zero exit whose output
matches the signature on the scenario's first line, # Base: red "<regex>". Anything else is FAIL.

Exit codes: 0 when every row is PASS; 1 otherwise, or when no row is printed.

.PARAMETER Spec
The spec's <id>-<slug>, the name of its folder in scenarios/.

.PARAMETER Commit
The commit to run the scenarios against.

.EXAMPLE
pwsh .agents/skills/verify-hearth/scenarios.ps1 -Spec 59-resolve-before-settle -Commit HEAD
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Spec,

    [Parameter(Mandatory)]
    [string] $Commit
)

$ErrorActionPreference = 'Stop'

function Invoke-ScenarioRunner
{
    param([string] $Spec, [string] $Commit)

    $repo = "$(& git -C $PSScriptRoot rev-parse --show-toplevel)"
    $folder = Join-Path $PSScriptRoot "scenarios/$Spec"
    $frozen = Join-Path $folder 'frozen.sha256'
    if (-not (Test-Path -LiteralPath $frozen))
    {
        [Console]::Error.WriteLine("No frozen scenarios for spec '$Spec': $frozen does not exist.")
        return
    }
    $sha = "$(& git -C $repo rev-parse --verify --quiet "$Commit^{commit}")"
    if (-not $sha)
    {
        [Console]::Error.WriteLine("'$Commit' is not a commit in $repo.")
        return
    }

    $recorded = @{}
    foreach ($line in Get-Content -LiteralPath $frozen)
    {
        if ($line -match '^([0-9a-f]{64})  (.+)$') { $recorded[$Matches[2]] = $Matches[1] }
    }
    $files = @(Get-ChildItem -LiteralPath $folder -File -Recurse -Force |
            ForEach-Object { [pscustomobject]@{ File = $_; Name = [IO.Path]::GetRelativePath($folder, $_.FullName).Replace('\', '/') } } |
            Where-Object Name -NE 'frozen.sha256')
    $changed = @(foreach ($file in $files)
        {
            if ($recorded[$file.Name] -ne (Get-FileHash -LiteralPath $file.File.FullName -Algorithm SHA256).Hash.ToLowerInvariant()) { $file.Name }
        }) + @($recorded.Keys | Where-Object { $_ -notin $files.Name } | ForEach-Object { "$_ (missing)" })
    if ($changed)
    {
        [Console]::Error.WriteLine("Scenarios changed after they were frozen, so no row is printed: $($changed -join ', '). A scenario changes only through its spec, with a new hash.")
        return
    }

    $logDir = Join-Path ([IO.Path]::GetTempPath()) "verify-hearth-$([guid]::NewGuid().ToString('N').Substring(0, 8))"
    $worktree = Join-Path $logDir 'worktree'
    & git -C $repo worktree add --quiet --detach $worktree $sha
    if ($LASTEXITCODE -ne 0) { throw "git worktree add for $sha failed in $repo." }
    $packages = $env:NUGET_PACKAGES
    if (-not $packages) { $packages = Join-Path $HOME '.nuget/packages' }
    $rows = [System.Collections.Generic.List[string]]::new()
    try
    {
        $scripts = $files | Where-Object Name -Match '^AC(\d+)-[^/]+\.ps1$' | Sort-Object { [int]($_.Name -replace '^AC(\d+)-.*', '$1') }, Name | ForEach-Object File
        foreach ($scenario in $scripts)
        {
            $name = $scenario.BaseName
            $scratch = Join-Path $logDir $name
            $isolated = @{
                HOME = Join-Path $scratch 'home'
                USERPROFILE = Join-Path $scratch 'home'
                TMPDIR = Join-Path $scratch 'tmp'
                TMP = Join-Path $scratch 'tmp'
                TEMP = Join-Path $scratch 'tmp'
                NUGET_PACKAGES = $packages
            }
            New-Item -ItemType Directory -Path $isolated.HOME, $isolated.TMPDIR, (Join-Path $scratch 'out') -Force | Out-Null
            $saved = @{}
            foreach ($key in $isolated.Keys)
            {
                $saved[$key] = [Environment]::GetEnvironmentVariable($key)
                [Environment]::SetEnvironmentVariable($key, $isolated[$key])
            }
            try
            {
                $output = @(& (Join-Path $PSHOME 'pwsh') -NoProfile -File $scenario.FullName -Repo $worktree -Out (Join-Path $scratch 'out') 2>&1 | ForEach-Object { "$_" })
                $exitCode = $LASTEXITCODE
            }
            finally
            {
                foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key]) }
            }
            "== $name"
            $output

            $header = Get-Content -LiteralPath $scenario.FullName -TotalCount 1
            $result = 'FAIL'
            if ($exitCode -eq 0) { $result = 'PASS' }
            elseif ($header -match '^# Base: red "(.+)"\s*$')
            {
                $signature = $Matches[1]
                if ($output | Where-Object { $_ -match $signature }) { $result = 'RED' }
            }
            $key = "$($output | Where-Object { $_.Trim() } | Select-Object -Last 1)".Trim() -replace '\|', '\|'
            $rows.Add("| $name | $($sha.Substring(0, 7)) | $exitCode | $key | $result |")
        }
    }
    finally
    {
        & git -C $repo worktree remove --force $worktree
        Remove-Item -LiteralPath $logDir -Recurse -Force -ErrorAction SilentlyContinue
    }

    ''
    '| Scenario | Commit | Exit | Key output | Result |'
    '|---|---|---|---|---|'
    $rows
    $script:ScenarioExitCode = [int]($rows.Count -eq 0 -or [bool]($rows | Where-Object { $_ -notmatch '\| PASS \|$' }))
}

$script:ScenarioExitCode = 1
Invoke-ScenarioRunner -Spec $Spec -Commit $Commit
exit $script:ScenarioExitCode
