$InformationPreference = 'Continue'

function Initialize-Sandbox
{
    param([string] $Out)
    $sandbox = [pscustomobject]@{
        Out = $Out
        Home = Join-Path $Out 'home'
        State = Join-Path $Out 'state'
    }
    New-Item -ItemType Directory -Path $sandbox.Home, $sandbox.State -Force | Out-Null
    $sandbox
}

function Initialize-DotfilesRepo
{
    param([pscustomobject] $Sandbox, [string] $Name, [System.Collections.Specialized.OrderedDictionary] $Modules)
    $repo = Join-Path $Sandbox.Out $Name
    $placements = [System.Collections.Generic.List[string]]::new()
    foreach ($module in $Modules.Keys)
    {
        $folder = Join-Path $repo $module
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        for ($index = 1; $index -le $Modules[$module]; $index++)
        {
            $file = 'f{0:d2}.txt' -f $index
            Set-Content -LiteralPath (Join-Path $folder $file) -Value "$module-$file" -NoNewline
        }
        $placements.Add("`"$module`": [ { `"source`": `"$module`", `"target`": `"{home}/$module`" } ]")
    }
    Set-Content -LiteralPath (Join-Path $repo 'hearth.jsonc') -Value "{ `"version`": 1, `"modules`": { $($placements -join ', ') } }"
    $repo
}

function Remove-Source
{
    [CmdletBinding(SupportsShouldProcess)]
    param([string] $Repo, [string] $Module, [int] $Count)
    for ($index = 1; $index -le $Count; $index++)
    {
        $source = Join-Path -Path $Repo -ChildPath $Module -AdditionalChildPath ('f{0:d2}.txt' -f $index)
        if ($PSCmdlet.ShouldProcess($source, 'Remove the source'))
        {
            Remove-Item -LiteralPath $source
        }
    }
}

function Get-TargetCount
{
    param([pscustomobject] $Sandbox, [string] $Module)
    $folder = Join-Path $Sandbox.Home $Module
    if (-not (Test-Path -LiteralPath $folder)) { return 0 }
    @(Get-ChildItem -LiteralPath $folder -File).Count
}

function Get-StateHash
{
    param([pscustomobject] $Sandbox)
    (Get-FileHash -LiteralPath (Join-Path $Sandbox.State 'state.json') -Algorithm SHA256).Hash
}

function Invoke-Hearth
{
    param([string] $Hearth, [pscustomobject] $Sandbox, [string] $RepoPath, [string[]] $Arguments)
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new($Hearth)
    foreach ($argument in $Arguments + @('--repo', $RepoPath)) { $startInfo.ArgumentList.Add($argument) }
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

function Initialize-Applied
{
    param([string] $Hearth, [pscustomobject] $Sandbox, [string] $Name, [System.Collections.Specialized.OrderedDictionary] $Modules)
    $repo = Initialize-DotfilesRepo -Sandbox $Sandbox -Name $Name -Modules $Modules
    $first = Invoke-Hearth -Hearth $Hearth -Sandbox $Sandbox -RepoPath $repo -Arguments @('apply')
    if ($first.ExitCode -ne 0)
    {
        throw [System.InvalidOperationException]::new("the first apply of $Name failed (exit $($first.ExitCode)).")
    }
    $repo
}

function Test-GuardLine
{
    param([pscustomobject] $Run, [int] $Deletes, [int] $Targets)
    $Run.Output -match "Apply is blocked: $Deletes deletes, more than half of the $Targets targets in the State"
}
