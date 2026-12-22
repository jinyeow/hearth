$InformationPreference = 'Continue'

function Initialize-Sandbox
{
    param([string] $Out, [int] $Count)
    $sandbox = [pscustomobject]@{
        Repo = Join-Path $Out 'repo'
        Home = Join-Path $Out 'home'
        State = Join-Path $Out 'state'
    }
    New-Item -ItemType Directory -Path (Join-Path $sandbox.Repo 'a'), $sandbox.Home, $sandbox.State -Force | Out-Null
    foreach ($index in 1..$Count) { Write-Source -Sandbox $sandbox -Index $index -Content "source $index" }
    Set-Content -LiteralPath (Join-Path $sandbox.Repo 'hearth.jsonc') -Value '{ "version": 1, "modules": { "a": [ { "source": "a", "target": "{home}/a" } ] } }'
    $sandbox
}

function Get-SourcePath
{
    param([pscustomobject] $Sandbox, [int] $Index)
    Join-Path -Path $Sandbox.Repo -ChildPath 'a' -AdditionalChildPath ('f{0:d2}.txt' -f $Index)
}

function Get-TargetPath
{
    param([pscustomobject] $Sandbox, [int] $Index)
    Join-Path -Path $Sandbox.Home -ChildPath 'a' -AdditionalChildPath ('f{0:d2}.txt' -f $Index)
}

function Write-Source
{
    param([pscustomobject] $Sandbox, [int] $Index, [string] $Content)
    Set-Content -LiteralPath (Get-SourcePath -Sandbox $Sandbox -Index $Index) -Value $Content -NoNewline
}

function Write-Target
{
    param([pscustomobject] $Sandbox, [int] $Index, [string] $Content)
    Set-Content -LiteralPath (Get-TargetPath -Sandbox $Sandbox -Index $Index) -Value $Content -NoNewline
}

# The target's content, or '<absent>'.
function Read-Target
{
    param([pscustomobject] $Sandbox, [int] $Index)
    $path = Get-TargetPath -Sandbox $Sandbox -Index $Index
    if (Test-Path -LiteralPath $path) { Get-Content -LiteralPath $path -Raw } else { '<absent>' }
}

# The SHA-256 that the State records for the target, or '<absent>'.
function Read-StateEntry
{
    param([pscustomobject] $Sandbox, [int] $Index)
    $state = Get-Content -LiteralPath (Join-Path $Sandbox.State 'state.json') -Raw | ConvertFrom-Json
    $entry = $state.entries | Where-Object { [System.IO.Path]::GetFileName($_.target) -eq ('f{0:d2}.txt' -f $Index) }
    if ($entry) { $entry.sha256 } else { '<absent>' }
}

# Every target with its content hash, and the hash of state.json.
function Get-MachineSnapshot
{
    param([pscustomobject] $Sandbox)
    $files = @(Get-ChildItem -LiteralPath $Sandbox.Home -File -Recurse -Force | Sort-Object FullName) + @(Get-Item -LiteralPath (Join-Path $Sandbox.State 'state.json'))
    ($files | ForEach-Object { "$($_.Name) $((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash)" }) -join '; '
}

function Invoke-Hearth
{
    param([string] $Hearth, [pscustomobject] $Sandbox, [string[]] $Arguments)
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new($Hearth)
    foreach ($argument in $Arguments + @('--repo', $Sandbox.Repo)) { $startInfo.ArgumentList.Add($argument) }
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    foreach ($name in @('HEARTH_REPO', 'XDG_CONFIG_HOME', 'XDG_STATE_HOME')) { $startInfo.Environment.Remove($name) | Out-Null }
    $startInfo.Environment['HEARTH_HOME'] = $Sandbox.Home
    $startInfo.Environment['HEARTH_STATE'] = $Sandbox.State
    $process = [System.Diagnostics.Process]::Start($startInfo)
    $output = $process.StandardOutput.ReadToEndAsync()
    $errorText = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    $run = [pscustomobject]@{ ExitCode = $process.ExitCode; Output = $output.Result; Error = $errorText.Result }
    Write-Information "> hearth $($Arguments -join ' ') (exit $($run.ExitCode))"
    ($run.Output + $run.Error) -split "`r?`n" | Where-Object { $_ } | ForEach-Object { Write-Information "    $_" }
    $run
}

function Invoke-FirstApply
{
    param([string] $Hearth, [pscustomobject] $Sandbox)
    $first = Invoke-Hearth -Hearth $Hearth -Sandbox $Sandbox -Arguments @('apply')
    if ($first.ExitCode -ne 0)
    {
        throw [System.InvalidOperationException]::new("the first apply failed (exit $($first.ExitCode)).")
    }
}

# After an apply of f01 to f04: f02 is a modify, f03 a delete, f05 an add and f04 has no change.
# With -Conflict, f01 is a Conflict.
function Initialize-MixedPlan
{
    param([string] $Hearth, [string] $Out, [switch] $Conflict)
    $sandbox = Initialize-Sandbox -Out $Out -Count 4
    Invoke-FirstApply -Hearth $Hearth -Sandbox $sandbox
    Write-Source -Sandbox $sandbox -Index 2 -Content 'changed source 2'
    Remove-Item -LiteralPath (Get-SourcePath -Sandbox $sandbox -Index 3)
    Write-Source -Sandbox $sandbox -Index 5 -Content 'source 5'
    if ($Conflict)
    {
        Write-Source -Sandbox $sandbox -Index 1 -Content 'changed source 1'
        Write-Target -Sandbox $sandbox -Index 1 -Content 'edited'
    }
    $sandbox
}

function Test-MixedPlanWritten
{
    param([pscustomobject] $Sandbox)
    $contents = 2, 3, 5 | ForEach-Object { Read-Target -Sandbox $Sandbox -Index $_ }
    Write-Information "f02, f03, f05: $($contents -join ', ')"
    ($contents -join '|') -ceq 'changed source 2|<absent>|source 5'
}

function Test-SkippedLine
{
    param([pscustomobject] $Run, [int] $Conflicts)
    $Run.Output -match "Apply skipped $Conflicts conflict\. Each target keeps the change made on this machine\."
}
