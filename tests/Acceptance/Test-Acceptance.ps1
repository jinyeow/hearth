#Requires -Version 7.0
<#
.SYNOPSIS
Runs the acceptance criteria of spec 1 against a published hearth binary.

.DESCRIPTION
Runs each acceptance criterion against the hearth binary that -Hearth names, in
its own temporary folder. Every run sets HEARTH_HOME and HEARTH_STATE to that folder, so
hearth never reads or writes the real profile. A preflight run stops the script
before any write if the binary does not honour the sandbox.

The script prints the commands, their output and one PASS or FAIL line per
check. It exits 1 when any check fails. If a step throws, the run stops, the
summary counts it as a failure, and the fixtures are kept for inspection. AC10
runs only on Windows and AC11 only on Linux.

.PARAMETER Hearth
The path to a published hearth binary.

.EXAMPLE
dotnet publish src/Hearth -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o bin/publish
pwsh tests/Acceptance/Test-Acceptance.ps1 -Hearth bin/publish/hearth
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Hearth
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

class Fixture
{
    [string] $Root
    [string] $Repo
    [string] $Home
    [string] $State
    [string] $WorkingDirectory
}

class HearthRun
{
    [int] $ExitCode
    [string] $Output
    [string] $Error
}

$InformationPreference = 'Continue'
$script:WorkRoot = Join-Path ([System.IO.Path]::GetTempPath()) "hearth-acceptance-$([guid]::NewGuid().ToString('N'))"
$script:Failures = [System.Collections.Generic.List[string]]::new()
$script:CheckCount = 0
$script:Criterion = ''

if (-not (Test-Path -LiteralPath $Hearth -PathType Leaf))
{
    throw [System.IO.FileNotFoundException]::new("No hearth binary at $Hearth. Publish hearth and pass the path of the binary to -Hearth.", $Hearth)
}

$script:Hearth = (Resolve-Path -LiteralPath $Hearth).ProviderPath

function Initialize-Fixture
{
    [OutputType([Fixture])]
    param()

    $root = Join-Path $script:WorkRoot ([guid]::NewGuid().ToString('N'))
    $fixture = [Fixture]@{
        Root = $root
        Repo = Join-Path $root 'repo'
        Home = Join-Path $root 'home'
        State = Join-Path $root 'state'
        WorkingDirectory = Join-Path $root 'cwd'
    }
    foreach ($folder in @($fixture.Repo, $fixture.Home, $fixture.WorkingDirectory))
    {
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
    }

    $repoFile = @{ Fixture = $fixture; RelativePath = 'git/gitignore'; Content = "*.log`n" }
    Write-RepoFile @repoFile
    $repoFile = @{ Fixture = $fixture; RelativePath = 'nvim/init.lua'; Content = "require('options')`n" }
    Write-RepoFile @repoFile
    $repoFile = @{ Fixture = $fixture; RelativePath = 'nvim/lua/keymaps.lua'; Content = "-- keymaps`n" }
    Write-RepoFile @repoFile
    $repoFile = @{ Fixture = $fixture; RelativePath = 'nvim/lua/options.lua'; Content = "vim.o.number = true`n" }
    Write-RepoFile @repoFile
    $manifest = @{
        Fixture = $fixture
        RelativePath = 'hearth.jsonc'
        Content = @'
{
  "version": 1,
  "modules": {
    "git": [ { "source": "git/gitignore", "target": "{home}/.gitignore" } ],
    "neovim": [ { "source": "nvim", "target": "{home}/.config/nvim" } ],
  },
}
'@
    }
    Write-RepoFile @manifest
    return $fixture
}

function Write-RepoFile
{
    param([Fixture] $Fixture, [string] $RelativePath, [string] $Content)

    $path = Join-Path $Fixture.Repo $RelativePath
    New-Item -ItemType Directory -Path (Split-Path -Parent $path) -Force | Out-Null
    [System.IO.File]::WriteAllText($path, $Content)
}

function Get-FixtureFile
{
    [OutputType([pscustomobject[]])]
    param([Fixture] $Fixture)

    $pairs = [System.Collections.Generic.List[pscustomobject]]::new()
    $pairs.Add([pscustomobject]@{ Source = Join-Path $Fixture.Repo 'git/gitignore'; Target = Join-Path $Fixture.Home '.gitignore' })
    foreach ($relative in @('init.lua', 'lua/keymaps.lua', 'lua/options.lua'))
    {
        $pairs.Add([pscustomobject]@{ Source = Join-Path $Fixture.Repo "nvim/$relative"; Target = Join-Path $Fixture.Home ".config/nvim/$relative" })
    }

    return $pairs.ToArray()
}

function Invoke-Hearth
{
    [OutputType([HearthRun])]
    param(
        [Fixture] $Fixture,
        [string[]] $Arguments,
        [hashtable] $Environment = @{},
        [switch] $NoRepo
    )

    $argumentList = [System.Collections.Generic.List[string]]::new([string[]]$Arguments)
    if (-not $NoRepo)
    {
        $argumentList.AddRange([string[]]@('--repo', $Fixture.Repo))
    }

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new($script:Hearth)
    foreach ($argument in $argumentList)
    {
        $startInfo.ArgumentList.Add($argument)
    }

    $startInfo.WorkingDirectory = $Fixture.WorkingDirectory
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    foreach ($name in @('HEARTH_REPO', 'XDG_CONFIG_HOME', 'XDG_STATE_HOME'))
    {
        $startInfo.Environment.Remove($name) | Out-Null
    }

    $startInfo.Environment['HEARTH_HOME'] = $Fixture.Home
    $startInfo.Environment['HEARTH_STATE'] = $Fixture.State
    foreach ($name in $Environment.Keys)
    {
        $startInfo.Environment[$name] = $Environment[$name]
    }

    $process = [System.Diagnostics.Process]::Start($startInfo)
    $outputTask = $process.StandardOutput.ReadToEndAsync()
    $errorTask = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    $run = [HearthRun]@{ ExitCode = $process.ExitCode; Output = $outputTask.Result; Error = $errorTask.Result }

    Write-Information "> hearth $($argumentList -join ' ')"
    foreach ($line in ($run.Output + $run.Error) -split "`r?`n" | Where-Object { $_ })
    {
        Write-Information "    $line"
    }

    Write-Information "    exit=$($run.ExitCode)"
    return $run
}

function Assert-Check
{
    param([string] $Name, [bool] $Condition, [string] $Observed)

    $script:CheckCount++
    $result = $Condition ? 'PASS' : 'FAIL'
    Write-Information "CHECK $script:Criterion ${Name}: $result ($Observed)"
    if (-not $Condition)
    {
        $script:Failures.Add("$script:Criterion ${Name}: $Observed")
    }
}

function Enter-Criterion
{
    param([string] $Id, [string] $Title)

    $script:Criterion = $Id
    Write-Information ''
    Write-Information "### $Id $Title"
}

function Test-SameContent
{
    [OutputType([bool])]
    param([string] $Left, [string] $Right)

    if (-not (Test-Path -LiteralPath $Left -PathType Leaf) -or -not (Test-Path -LiteralPath $Right -PathType Leaf))
    {
        return $false
    }

    return (Get-FileHash -LiteralPath $Left).Hash -eq (Get-FileHash -LiteralPath $Right).Hash
}

function Test-FixtureCopy
{
    [OutputType([bool])]
    param([Fixture] $Fixture)

    return @(Get-FixtureFile -Fixture $Fixture | Where-Object { -not (Test-SameContent $_.Source $_.Target) }).Count -eq 0
}

function Get-Snapshot
{
    [OutputType([string])]
    param([string] $Folder)

    if (-not (Test-Path -LiteralPath $Folder))
    {
        return '<absent>'
    }

    $entries = Get-ChildItem -LiteralPath $Folder -Recurse -Force | Sort-Object FullName | ForEach-Object {
        $relative = [System.IO.Path]::GetRelativePath($Folder, $_.FullName)
        $_.PSIsContainer ? "$relative/" : "$relative $((Get-FileHash -LiteralPath $_.FullName).Hash)"
    }
    return ($entries -join "`n")
}

function Get-StateEntryCount
{
    [OutputType([int])]
    param([Fixture] $Fixture)

    $path = Join-Path $Fixture.State 'state.json'
    if (-not (Test-Path -LiteralPath $path))
    {
        return -1
    }

    return @((Get-Content -LiteralPath $path -Raw | ConvertFrom-Json).entries).Count
}

function Get-LastLine
{
    [OutputType([string])]
    param([string] $Text)

    return @($Text -split "`r?`n" | Where-Object { $_ })[-1]
}

function Test-PlanLine
{
    [OutputType([bool])]
    param([string] $Output, [string] $Action, [string] $Target)

    return $Output -match "(?m)^\s+\S $([regex]::Escape($Action))\s+$([regex]::Escape($Target))(\s|$)"
}

function Test-IsLink
{
    [OutputType([bool])]
    param([string] $Path)

    return [bool](Get-Item -LiteralPath $Path -Force).LinkTarget
}

function Get-HomeDisplay
{
    [OutputType([string])]
    param([string] $RelativePath)

    return '~' + [System.IO.Path]::DirectorySeparatorChar + $RelativePath.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
}

function Get-DefaultStateFolder
{
    [OutputType([string])]
    param()

    if ($IsWindows)
    {
        return Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'hearth'
    }

    return $env:XDG_STATE_HOME ? (Join-Path $env:XDG_STATE_HOME 'hearth') : (Join-Path $HOME '.local/state/hearth')
}

function Invoke-Preflight
{
    param()

    $fixture = Initialize-Fixture
    $run = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    if ($run.Output -notmatch "(?m)^State: $([regex]::Escape($fixture.State))\s*$")
    {
        throw [System.InvalidOperationException]::new("hearth did not use HEARTH_STATE '$($fixture.State)'. Stopping before any run can write to the real profile.")
    }
}

function Test-Ac1
{
    Enter-Criterion 'AC1' 'plan on an empty home lists 4 adds'
    $fixture = Initialize-Fixture
    $plan = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    $adds = @($plan.Output -split "`r?`n" | Where-Object { $_ -match '^\s+\+ add\s' }).Count
    Assert-Check 'exit code is 2' ($plan.ExitCode -eq 2) "exit=$($plan.ExitCode)"
    Assert-Check '4 add lines' ($adds -eq 4) "adds=$adds"
    Assert-Check '.gitignore listed under git' ($plan.Output -match "(?ms)^git\r?\n\s+\+ add\s+$([regex]::Escape((Get-HomeDisplay '.gitignore')))") 'git heading then .gitignore'
    $summary = Get-LastLine $plan.Output
    Assert-Check 'summary line' ($summary -eq 'Plan: 4 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 0 unchanged.') $summary
    $homeEntries = @(Get-ChildItem -LiteralPath $fixture.Home -Force).Count
    Assert-Check 'home folder still empty' ($homeEntries -eq 0) "entries=$homeEntries"
}

function Test-Ac2
{
    Enter-Criterion 'AC2' 'apply then plan converges'
    $fixture = Initialize-Fixture
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    $plan = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    Assert-Check 'apply exits 0' ($apply.ExitCode -eq 0) "exit=$($apply.ExitCode)"
    Assert-Check 'every target is a byte-identical copy' (Test-FixtureCopy $fixture) 'compared 4 files'
    Assert-Check 'State has 4 entries' ((Get-StateEntryCount $fixture) -eq 4) "entries=$(Get-StateEntryCount $fixture)"
    Assert-Check 'plan exits 0' ($plan.ExitCode -eq 0) "exit=$($plan.ExitCode)"
    $summary = Get-LastLine $plan.Output
    Assert-Check 'plan lists no changes' ($summary -eq 'Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 4 unchanged.') $summary
}

function Test-Ac3
{
    Enter-Criterion 'AC3' 'an edited source is a modify'
    $fixture = Initialize-Fixture
    Invoke-Hearth -Fixture $fixture -Arguments @('apply') | Out-Null
    Add-Content -LiteralPath (Join-Path $fixture.Repo 'nvim/lua/options.lua') -Value 'vim.o.wrap = false'
    $first = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    $second = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    Assert-Check 'first plan exits 2' ($first.ExitCode -eq 2) "exit=$($first.ExitCode)"
    Assert-Check 'first plan lists 1 modify' (Test-PlanLine $first.Output 'modify' (Get-HomeDisplay '.config/nvim/lua/options.lua')) (Get-LastLine $first.Output)
    Assert-Check 'apply exits 0' ($apply.ExitCode -eq 0) "exit=$($apply.ExitCode)"
    Assert-Check 'target matches the new source' (Test-SameContent (Join-Path $fixture.Repo 'nvim/lua/options.lua') (Join-Path $fixture.Home '.config/nvim/lua/options.lua')) 'compared options.lua'
    Assert-Check 'second plan exits 0' ($second.ExitCode -eq 0) "exit=$($second.ExitCode)"
}

function Test-Ac4
{
    Enter-Criterion 'AC4' 'a file removed from the repo is deleted, a user file is kept'
    $fixture = Initialize-Fixture
    Invoke-Hearth -Fixture $fixture -Arguments @('apply') | Out-Null
    Remove-Item -LiteralPath (Join-Path $fixture.Repo 'nvim/lua/keymaps.lua')
    $userFile = Join-Path $fixture.Home '.config/nvim/user.lua'
    [System.IO.File]::WriteAllText($userFile, "-- mine`n")
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    Assert-Check 'apply exits 0' ($apply.ExitCode -eq 0) "exit=$($apply.ExitCode)"
    Assert-Check 'deleted target is gone' (-not (Test-Path -LiteralPath (Join-Path $fixture.Home '.config/nvim/lua/keymaps.lua'))) 'keymaps.lua'
    Assert-Check 'user file unchanged' ([System.IO.File]::ReadAllText($userFile) -eq "-- mine`n") 'user.lua'
    Assert-Check 'State has 3 entries' ((Get-StateEntryCount $fixture) -eq 3) "entries=$(Get-StateEntryCount $fixture)"
}

function Test-Ac5
{
    Enter-Criterion 'AC5' 'an edited target is drift and apply keeps it'
    $fixture = Initialize-Fixture
    Invoke-Hearth -Fixture $fixture -Arguments @('apply') | Out-Null
    $target = Join-Path $fixture.Home '.gitignore'
    [System.IO.File]::WriteAllText($target, "*.tmp`n")
    $plan = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    Assert-Check 'plan lists drift' (Test-PlanLine $plan.Output 'drift' (Get-HomeDisplay '.gitignore')) 'drift line for .gitignore'
    Assert-Check 'plan exits 0' ($plan.ExitCode -eq 0) "exit=$($plan.ExitCode)"
    Assert-Check 'apply exits 0' ($apply.ExitCode -eq 0) "exit=$($apply.ExitCode)"
    Assert-Check 'target keeps the edited bytes' ([System.IO.File]::ReadAllText($target) -eq "*.tmp`n") '.gitignore'
}

function Initialize-ConflictFixture
{
    [OutputType([Fixture])]
    param()

    $fixture = Initialize-Fixture
    Invoke-Hearth -Fixture $fixture -Arguments @('apply') | Out-Null
    Add-Content -LiteralPath (Join-Path $fixture.Repo 'git/gitignore') -Value '*.bak'
    [System.IO.File]::WriteAllText((Join-Path $fixture.Home '.gitignore'), "*.tmp`n")
    return $fixture
}

function Initialize-UnmanagedFixture
{
    [OutputType([Fixture])]
    param()

    $fixture = Initialize-Fixture
    [System.IO.File]::WriteAllText((Join-Path $fixture.Home '.gitignore'), "*.mine`n")
    return $fixture
}

function Test-Ac6
{
    Enter-Criterion 'AC6' 'a conflict blocks apply'
    $fixture = Initialize-ConflictFixture
    $before = Get-Snapshot $fixture.Home
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    Assert-Check 'apply exits 3' ($apply.ExitCode -eq 3) "exit=$($apply.ExitCode)"
    Assert-Check 'output names the conflict' (Test-PlanLine $apply.Output 'conflict' (Get-HomeDisplay '.gitignore')) 'conflict line for .gitignore'
    Assert-Check 'every target keeps its bytes' ((Get-Snapshot $fixture.Home) -eq $before) 'home snapshot compared'
}

function Test-Ac7
{
    Enter-Criterion 'AC7' '--force and --backup'
    $fixture = Initialize-ConflictFixture
    $source = Join-Path $fixture.Repo 'git/gitignore'
    $target = Join-Path $fixture.Home '.gitignore'
    $force = Invoke-Hearth -Fixture $fixture -Arguments @('apply', '--force')
    Assert-Check '--force exits 0' ($force.ExitCode -eq 0) "exit=$($force.ExitCode)"
    Assert-Check '--force: target matches source' (Test-SameContent $source $target) '.gitignore'
    Assert-Check '--force: no backup folder' (-not (Test-Path -LiteralPath (Join-Path $fixture.State 'backups'))) 'backups'

    $fixture = Initialize-ConflictFixture
    $source = Join-Path $fixture.Repo 'git/gitignore'
    $target = Join-Path $fixture.Home '.gitignore'
    $backup = Invoke-Hearth -Fixture $fixture -Arguments @('apply', '--force', '--backup')
    $saved = @(Get-ChildItem -LiteralPath (Join-Path $fixture.State 'backups') -Recurse -File -Force -Filter '.gitignore' -ErrorAction SilentlyContinue)
    Assert-Check '--force --backup exits 0' ($backup.ExitCode -eq 0) "exit=$($backup.ExitCode)"
    Assert-Check '--force --backup: target matches source' (Test-SameContent $source $target) '.gitignore'
    Assert-Check '--backup holds the replaced bytes' ($saved.Count -eq 1 -and [System.IO.File]::ReadAllText($saved[0].FullName) -eq "*.tmp`n") "backups found=$($saved.Count)"

    $fixture = Initialize-UnmanagedFixture
    $unmanaged = Invoke-Hearth -Fixture $fixture -Arguments @('apply', '--force')
    Assert-Check '--force on the AC8 state exits 0' ($unmanaged.ExitCode -eq 0) "exit=$($unmanaged.ExitCode)"
    Assert-Check '--force on the AC8 state: .gitignore matches source' (Test-SameContent (Join-Path $fixture.Repo 'git/gitignore') (Join-Path $fixture.Home '.gitignore')) '.gitignore'
}

function Test-Ac8
{
    Enter-Criterion 'AC8' 'an unmanaged target is skipped'
    $fixture = Initialize-UnmanagedFixture
    $plan = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    $others = @(Get-FixtureFile -Fixture $fixture | Select-Object -Skip 1 | Where-Object { -not (Test-SameContent $_.Source $_.Target) }).Count
    Assert-Check 'plan lists unmanaged' (Test-PlanLine $plan.Output 'unmanaged' (Get-HomeDisplay '.gitignore')) 'unmanaged line for .gitignore'
    Assert-Check 'plan exits 2' ($plan.ExitCode -eq 2) "exit=$($plan.ExitCode)"
    Assert-Check 'apply exits 3' ($apply.ExitCode -eq 3) "exit=$($apply.ExitCode)"
    Assert-Check 'the other 3 targets are written' ($others -eq 0) "mismatched=$others"
    Assert-Check '.gitignore keeps its bytes' ([System.IO.File]::ReadAllText((Join-Path $fixture.Home '.gitignore')) -eq "*.mine`n") '.gitignore'
}

function Test-Ac9
{
    Enter-Criterion 'AC9' 'import then apply adopts an unmanaged target'
    $fixture = Initialize-UnmanagedFixture
    Invoke-Hearth -Fixture $fixture -Arguments @('apply') | Out-Null
    $before = Get-Snapshot $fixture.Home
    $import = Invoke-Hearth -Fixture $fixture -Arguments @('import', 'git')
    $afterImport = Get-Snapshot $fixture.Home
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    $plan = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    Assert-Check 'import exits 0' ($import.ExitCode -eq 0) "exit=$($import.ExitCode)"
    Assert-Check 'import changes no target' ($afterImport -eq $before) 'home snapshot compared'
    Assert-Check 'apply exits 0' ($apply.ExitCode -eq 0) "exit=$($apply.ExitCode)"
    Assert-Check '.gitignore matches source' (Test-SameContent (Join-Path $fixture.Repo 'git/gitignore') (Join-Path $fixture.Home '.gitignore')) '.gitignore'
    Assert-Check 'final plan exits 0' ($plan.ExitCode -eq 0) "exit=$($plan.ExitCode)"
}

function Test-Ac10
{
    Enter-Criterion 'AC10' 'a Windows junction is replaced with copies'
    $fixture = Initialize-Fixture
    $nvimTarget = Join-Path $fixture.Home '.config/nvim'
    New-Item -ItemType Directory -Path (Split-Path -Parent $nvimTarget) -Force | Out-Null
    New-Item -ItemType Junction -Path $nvimTarget -Target (Join-Path $fixture.Repo 'nvim') | Out-Null
    Assert-Check 'precondition: nvim target is a junction' (Test-IsLink $nvimTarget) 'junction created'
    $repoBefore = Get-Snapshot $fixture.Repo
    $import = Invoke-Hearth -Fixture $fixture -Arguments @('import', 'neovim')
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    $attributes = (Get-Item -LiteralPath $nvimTarget -Force).Attributes
    Assert-Check 'import exits 0' ($import.ExitCode -eq 0) "exit=$($import.ExitCode)"
    Assert-Check 'apply exits 0' ($apply.ExitCode -eq 0) "exit=$($apply.ExitCode)"
    Assert-Check 'nvim target has no reparse point' (-not $attributes.HasFlag([System.IO.FileAttributes]::ReparsePoint)) "$attributes"
    Assert-Check 'every target is a byte-identical copy' (Test-FixtureCopy $fixture) 'compared 4 files'
    Assert-Check 'repo files unchanged' ((Get-Snapshot $fixture.Repo) -eq $repoBefore) 'repo snapshot compared'
}

function Test-Ac11
{
    Enter-Criterion 'AC11' 'Linux symlinks are replaced with copies'
    $fixture = Initialize-Fixture
    $nvimTarget = Join-Path $fixture.Home '.config/nvim'
    $gitTarget = Join-Path $fixture.Home '.gitignore'
    New-Item -ItemType Directory -Path (Split-Path -Parent $nvimTarget) -Force | Out-Null
    New-Item -ItemType SymbolicLink -Path $nvimTarget -Target (Join-Path $fixture.Repo 'nvim') | Out-Null
    New-Item -ItemType SymbolicLink -Path $gitTarget -Target (Join-Path $fixture.Repo 'git/gitignore') | Out-Null
    Assert-Check 'precondition: both targets are symlinks' ((Test-IsLink $nvimTarget) -and (Test-IsLink $gitTarget)) 'symlinks created'
    $repoBefore = Get-Snapshot $fixture.Repo
    $import = Invoke-Hearth -Fixture $fixture -Arguments @('import', 'neovim', 'git')
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    Assert-Check 'import exits 0' ($import.ExitCode -eq 0) "exit=$($import.ExitCode)"
    Assert-Check 'apply exits 0' ($apply.ExitCode -eq 0) "exit=$($apply.ExitCode)"
    Assert-Check 'neither target is a symlink' (-not (Test-IsLink $nvimTarget) -and -not (Test-IsLink $gitTarget)) 'links checked'
    Assert-Check 'every target is a byte-identical copy' (Test-FixtureCopy $fixture) 'compared 4 files'
    Assert-Check 'repo files unchanged' ((Get-Snapshot $fixture.Repo) -eq $repoBefore) 'repo snapshot compared'
}

function Test-Ac12
{
    Enter-Criterion 'AC12' 'per-OS targets and path tokens'
    $fixture = Initialize-Fixture
    $manifest = @{
        Fixture = $fixture
        RelativePath = 'hearth.jsonc'
        Content = @'
{
  "version": 1,
  "modules": {
    "tokens": [
      { "source": "git/gitignore", "target": { "windows": "{home}/windows-only" } },
      { "source": "git/gitignore", "target": "{home}/home-file" },
      { "source": "git/gitignore", "target": "{config}/config-file" },
      { "source": "git/gitignore", "target": { "windows": "{localappdata}/hearth-acceptance/la", "linux": "{home}/la" } },
      { "source": "git/gitignore", "target": { "windows": "{appdata}/hearth-acceptance/ad", "linux": "{home}/ad" } },
      { "source": "git/gitignore", "target": { "windows": "{documents}/hearth-acceptance/doc", "linux": "{home}/doc" } },
    ],
  },
}
'@
    }
    Write-RepoFile @manifest
    $plan = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    $xdgConfig = Join-Path $fixture.Root 'xdg-config'
    $xdgRun = @{ Fixture = $fixture; Arguments = @('plan'); Environment = @{ XDG_CONFIG_HOME = $xdgConfig } }
    $xdgPlan = Invoke-Hearth @xdgRun
    $emptyRun = @{ Fixture = $fixture; Arguments = @('plan'); Environment = @{ XDG_CONFIG_HOME = '' } }
    $emptyPlan = Invoke-Hearth @emptyRun
    Assert-Check 'plan exits 2' ($plan.ExitCode -eq 2) "exit=$($plan.ExitCode)"
    Assert-Check '{home} resolves to the home folder' (Test-PlanLine $plan.Output 'add' (Get-HomeDisplay 'home-file')) 'home-file'
    Assert-Check '{config} falls back to {home}/.config' (Test-PlanLine $plan.Output 'add' (Get-HomeDisplay '.config/config-file')) 'config-file'
    Assert-Check '{config} uses XDG_CONFIG_HOME when set' (Test-PlanLine $xdgPlan.Output 'add' (Join-Path $xdgConfig 'config-file')) $xdgConfig
    Assert-Check '{config} falls back when XDG_CONFIG_HOME is empty' (Test-PlanLine $emptyPlan.Output 'add' (Get-HomeDisplay '.config/config-file')) 'config-file'
    if ($IsWindows)
    {
        Assert-Check 'Windows-only Placement is listed' (Test-PlanLine $plan.Output 'add' (Get-HomeDisplay 'windows-only')) 'windows-only'
        foreach ($token in @(
                @{ Name = '{localappdata}'; Folder = 'LocalApplicationData'; Leaf = 'la' },
                @{ Name = '{appdata}'; Folder = 'ApplicationData'; Leaf = 'ad' },
                @{ Name = '{documents}'; Folder = 'MyDocuments'; Leaf = 'doc' }))
        {
            $expected = Join-Path ([Environment]::GetFolderPath($token.Folder)) "hearth-acceptance/$($token.Leaf)"
            Assert-Check "$($token.Name) resolves to the known folder" (Test-PlanLine $plan.Output 'add' $expected) $expected
        }
    }
    else
    {
        Assert-Check 'Windows-only Placement is absent' (-not ($plan.Output -match 'windows-only')) 'windows-only'
        foreach ($token in @('{localappdata}', '{appdata}', '{documents}'))
        {
            $tokenFixture = Initialize-Fixture
            $manifest = @{ Fixture = $tokenFixture; RelativePath = 'hearth.jsonc'; Content = "{ `"version`": 1, `"modules`": { `"git`": [ { `"source`": `"git/gitignore`", `"target`": `"$token/file`" } ] } }" }
            Write-RepoFile @manifest
            $run = Invoke-Hearth -Fixture $tokenFixture -Arguments @('plan')
            Assert-Check "$token in a Linux target is a Manifest error" ($run.ExitCode -eq 1 -and $run.Error.Contains('hearth.jsonc') -and $run.Error.Contains('modules.git[0]') -and $run.Error.Contains($token)) "exit=$($run.ExitCode)"
        }
    }
}

function Test-Ac13
{
    Enter-Criterion 'AC13' 'Manifest errors exit 1 and change nothing'
    $cases = @(
        @{ Name = 'unknown token'; Manifest = '{ "version": 1, "modules": { "git": [ { "source": "git/gitignore", "target": "{nowhere}/.gitignore" } ] } }'; Source = 'git/gitignore' },
        @{ Name = 'missing source'; Manifest = '{ "version": 1, "modules": { "git": [ { "source": "git/missing", "target": "{home}/.gitignore" } ] } }'; Source = 'git/missing' })
    foreach ($case in $cases)
    {
        foreach ($verb in @('plan', 'apply', 'import'))
        {
            $fixture = Initialize-Fixture
            $manifest = @{ Fixture = $fixture; RelativePath = 'hearth.jsonc'; Content = $case.Manifest }
            Write-RepoFile @manifest
            $homeBefore = Get-Snapshot $fixture.Home
            $stateBefore = Get-Snapshot $fixture.State
            $run = Invoke-Hearth -Fixture $fixture -Arguments @($verb)
            $manifestPath = Join-Path $fixture.Repo 'hearth.jsonc'
            $names = $run.Error.Contains($manifestPath) -and $run.Error.Contains("modules.git[0] (source '$($case.Source)')")
            Assert-Check "$($case.Name), ${verb}: exits 1" ($run.ExitCode -eq 1) "exit=$($run.ExitCode)"
            Assert-Check "$($case.Name), ${verb}: names the Manifest and Placement" $names ($run.Error.Trim())
            Assert-Check "$($case.Name), ${verb}: home and State unchanged" ((Get-Snapshot $fixture.Home) -eq $homeBefore -and (Get-Snapshot $fixture.State) -eq $stateBefore) 'snapshots compared'
        }
    }
}

function Test-Ac14
{
    Enter-Criterion 'AC14' 'no repo found'
    $fixture = Initialize-Fixture
    $manifestAbove = $null
    for ($folder = [System.IO.DirectoryInfo]::new($fixture.WorkingDirectory); $folder; $folder = $folder.Parent)
    {
        if (Test-Path -LiteralPath (Join-Path $folder.FullName 'hearth.jsonc'))
        {
            $manifestAbove = $folder.FullName
            break
        }
    }

    Assert-Check 'precondition: no hearth.jsonc in the current folder or a parent' ($null -eq $manifestAbove) "found=$manifestAbove"
    $run = Invoke-Hearth -Fixture $fixture -Arguments @('plan') -NoRepo
    Assert-Check 'exit code is 1' ($run.ExitCode -eq 1) "exit=$($run.ExitCode)"
    Assert-Check 'error names --repo, HEARTH_REPO and the hearth.jsonc search' ($run.Error.Contains('--repo') -and $run.Error.Contains('HEARTH_REPO') -and $run.Error.Contains('hearth.jsonc') -and $run.Error.Contains("searched upward from") -and $run.Error.Contains((Join-Path (Split-Path -Leaf $fixture.Root) 'cwd'))) ($run.Error.Trim())
}

function Test-CaptureAc1
{
    Enter-Criterion 'Capture-AC1' 'capture copies a drifted target back to its source'
    $fixture = Initialize-Fixture
    Invoke-Hearth -Fixture $fixture -Arguments @('apply') | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $fixture.Home '.config/nvim/init.lua'), "require('edited')`n")
    $capture = Invoke-Hearth -Fixture $fixture -Arguments @('capture')
    $plan = Invoke-Hearth -Fixture $fixture -Arguments @('plan')
    $captured = "captured $(Get-HomeDisplay '.config/nvim/init.lua') into nvim/init.lua (module neovim)"
    Assert-Check 'capture exits 0' ($capture.ExitCode -eq 0) "exit=$($capture.ExitCode)"
    Assert-Check 'capture names the target and its source' ($capture.Output.Contains($captured)) $captured
    Assert-Check 'summary line' ((Get-LastLine $capture.Output) -eq 'Capture: 1 captured.') (Get-LastLine $capture.Output)
    Assert-Check 'source matches the target' (Test-SameContent (Join-Path $fixture.Repo 'nvim/init.lua') (Join-Path $fixture.Home '.config/nvim/init.lua')) 'compared init.lua'
    Assert-Check 'plan exits 0' ($plan.ExitCode -eq 0) "exit=$($plan.ExitCode)"
    $summary = Get-LastLine $plan.Output
    Assert-Check 'plan lists no changes' ($summary -eq 'Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 4 unchanged.') $summary
}

function Test-Ac15
{
    param([string] $RealHomeBefore, [string] $RealStateBefore, [string] $RealHome, [string] $RealState)

    Enter-Criterion 'AC15' 'HEARTH_HOME and HEARTH_STATE keep hearth in the sandbox'
    $fixture = Initialize-Fixture
    $apply = Invoke-Hearth -Fixture $fixture -Arguments @('apply')
    Assert-Check 'apply exits 0' ($apply.ExitCode -eq 0) "exit=$($apply.ExitCode)"
    Assert-Check 'targets land under HEARTH_HOME' (Test-FixtureCopy $fixture) 'compared 4 files'
    Assert-Check 'State lands under HEARTH_STATE' ((Get-StateEntryCount $fixture) -eq 4) "entries=$(Get-StateEntryCount $fixture)"
    Assert-Check 'real home targets unchanged by the whole run' ((Get-RealHomeSnapshot $RealHome) -eq $RealHomeBefore) $RealHome
    Assert-Check 'real State folder unchanged by the whole run' ((Get-Snapshot $RealState) -eq $RealStateBefore) $RealState
    foreach ($variable in @('HEARTH_HOME', 'HEARTH_STATE'))
    {
        $relativeRun = @{ Fixture = $fixture; Arguments = @('plan'); Environment = @{ $variable = 'relative/folder' } }
        $run = Invoke-Hearth @relativeRun
        Assert-Check "relative $variable exits 1" ($run.ExitCode -eq 1 -and $run.Error.Contains("$variable must be an absolute path")) "exit=$($run.ExitCode)"
    }
}

function Get-RealHomeSnapshot
{
    [OutputType([string])]
    param([string] $RealHome)

    $gitignore = Join-Path $RealHome '.gitignore'
    $gitignoreState = (Test-Path -LiteralPath $gitignore -PathType Leaf) ? (Get-FileHash -LiteralPath $gitignore).Hash : '<absent>'
    return ".gitignore $gitignoreState`n" + (Get-Snapshot (Join-Path $RealHome '.config/nvim'))
}

try
{
    $realHome = [Environment]::GetFolderPath('UserProfile')
    $realState = Get-DefaultStateFolder
    $realHomeBefore = Get-RealHomeSnapshot $realHome
    $realStateBefore = Get-Snapshot $realState

    Write-Information "Testing $script:Hearth"
    Invoke-Preflight

    Test-Ac1
    Test-Ac2
    Test-Ac3
    Test-Ac4
    Test-Ac5
    Test-Ac6
    Test-Ac7
    Test-Ac8
    Test-Ac9
    if ($IsWindows)
    {
        Test-Ac10
    }
    else
    {
        Test-Ac11
    }

    Test-Ac12
    Test-Ac13
    Test-Ac14
    Test-CaptureAc1
    $realFolders = @{
        RealHomeBefore = $realHomeBefore
        RealStateBefore = $realStateBefore
        RealHome = $realHome
        RealState = $realState
    }
    Test-Ac15 @realFolders
}
catch
{
    $script:Failures.Add("run stopped early: $($_.Exception.Message)")
    throw
}
finally
{
    Write-Information ''
    Write-Information "Checks: $script:CheckCount, failed: $($script:Failures.Count)"
    foreach ($failure in $script:Failures)
    {
        Write-Information "FAIL $failure"
    }

    if ($script:Failures.Count -eq 0 -and (Test-Path -LiteralPath $script:WorkRoot))
    {
        Remove-Item -LiteralPath $script:WorkRoot -Recurse -Force
    }
    elseif (Test-Path -LiteralPath $script:WorkRoot)
    {
        Write-Information "Fixtures kept for inspection: $script:WorkRoot"
    }
}

if ($script:Failures.Count -gt 0)
{
    exit 1
}
