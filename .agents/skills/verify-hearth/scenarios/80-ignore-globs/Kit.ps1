$InformationPreference = 'Continue'

# A sandbox whose repo folder 'app' holds the given files. Each file's content is its own path.
function Initialize-Sandbox
{
    param([string] $Out, [string[]] $Files)
    $sandbox = [pscustomobject]@{
        Repo = Join-Path $Out 'repo'
        Home = Join-Path $Out 'home'
        State = Join-Path $Out 'state'
    }
    New-Item -ItemType Directory -Path $sandbox.Home, $sandbox.State -Force | Out-Null
    foreach ($file in $Files)
    {
        $path = Join-Path -Path $sandbox.Repo -ChildPath 'app' -AdditionalChildPath $file
        New-Item -ItemType Directory -Path (Split-Path -Path $path -Parent) -Force | Out-Null
        Set-Content -LiteralPath $path -Value $file -NoNewline
    }
    $sandbox
}

# The Module 'app' places the folder 'app' at {home}/app. IgnoreJson is the JSON value of its
# ignore list, or empty for none. ExtraPlacement is the JSON of a second Placement, or empty.
function Write-Manifest
{
    param([pscustomobject] $Sandbox, [string] $IgnoreJson, [string] $ExtraPlacement, [string] $Source = 'app')
    $ignore = if ($IgnoreJson) { ", `"ignore`": $IgnoreJson" } else { '' }
    $extra = if ($ExtraPlacement) { ", $ExtraPlacement" } else { '' }
    Set-Content -LiteralPath (Join-Path $Sandbox.Repo 'hearth.jsonc') -Value "{ `"version`": 1, `"modules`": { `"app`": [ { `"source`": `"$Source`", `"target`": `"{home}/$Source`"$ignore }$extra ] } }"
}

# The deployed files under {home}/app, relative, in ordinal order, joined with a space.
function Get-Deployed
{
    param([pscustomobject] $Sandbox)
    $root = Join-Path $Sandbox.Home 'app'
    if (-not (Test-Path -LiteralPath $root)) { return '' }
    $files = [string[]]@(Get-ChildItem -LiteralPath $root -File -Recurse -Force | ForEach-Object { [System.IO.Path]::GetRelativePath($root, $_.FullName).Replace('\', '/') })
    [System.Array]::Sort($files, [System.StringComparer]::Ordinal)
    $files -join ' '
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
