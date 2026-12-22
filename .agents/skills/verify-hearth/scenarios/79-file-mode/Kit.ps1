$InformationPreference = 'Continue'

# A sandbox with the repo folder 'ssh', a home folder and a State folder.
function Initialize-Sandbox
{
    param([string] $Out)
    $sandbox = [pscustomobject]@{
        Repo = Join-Path $Out 'repo'
        Home = Join-Path $Out 'home'
        State = Join-Path $Out 'state'
    }
    New-Item -ItemType Directory -Path (Join-Path $sandbox.Repo 'ssh'), $sandbox.Home, $sandbox.State -Force | Out-Null
    $sandbox
}

# Writes a file with the given octal mode, whatever the umask is.
function Write-FileWithMode
{
    param([string] $Path, [string] $Content, [string] $Mode)
    Set-Content -LiteralPath $Path -Value $Content -NoNewline
    [System.IO.File]::SetUnixFileMode($Path, [System.IO.UnixFileMode][System.Convert]::ToInt32($Mode, 8))
}

# The four-digit octal mode of a file or folder.
function Get-Mode
{
    param([string] $Path)
    [System.Convert]::ToString([int][System.IO.File]::GetUnixFileMode($Path), 8).PadLeft(4, '0')
}

# One Placement in the Module 'ssh'. ModeJson is the JSON value of its mode, or empty for no mode.
function Write-Manifest
{
    param([pscustomobject] $Sandbox, [string] $Source, [string] $Target, [string] $ModeJson)
    $mode = if ($ModeJson) { ", `"mode`": $ModeJson" } else { '' }
    Set-Content -LiteralPath (Join-Path $Sandbox.Repo 'hearth.jsonc') -Value "{ `"version`": 1, `"modules`": { `"ssh`": [ { `"source`": `"$Source`", `"target`": `"$Target`"$mode } ] } }"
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
