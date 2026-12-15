$InformationPreference = 'Continue'

function Initialize-Fixture
{
    param([string] $Out)
    $fixture = [pscustomobject]@{
        Repo = Join-Path $Out 'repo'
        Home = Join-Path $Out 'home'
        State = Join-Path $Out 'state'
    }
    New-Item -ItemType Directory -Path (Join-Path $fixture.Repo 'git'), $fixture.Home, $fixture.State -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $fixture.Repo 'git/gitignore') -Value '*.log' -NoNewline
    Set-Content -LiteralPath (Join-Path $fixture.Repo 'git/gitconfig') -Value '[core]' -NoNewline
    Write-Manifest -Fixture $fixture -Json '{ "version": 1, "modules": { "git": [ { "source": "git/gitignore", "target": "{home}/.gitignore" } ] } }'
    $fixture
}

function Write-Manifest
{
    param([pscustomobject] $Fixture, [string] $Json)
    Set-Content -LiteralPath (Join-Path $Fixture.Repo 'hearth.jsonc') -Value $Json
}

function Invoke-Hearth
{
    param([string] $Hearth, [pscustomobject] $Fixture, [string[]] $Arguments)
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new($Hearth)
    foreach ($argument in $Arguments + @('--repo', $Fixture.Repo)) { $startInfo.ArgumentList.Add($argument) }
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    foreach ($name in @('HEARTH_REPO', 'XDG_CONFIG_HOME', 'XDG_STATE_HOME')) { $startInfo.Environment.Remove($name) | Out-Null }
    $startInfo.Environment['HEARTH_HOME'] = $Fixture.Home
    $startInfo.Environment['HEARTH_STATE'] = $Fixture.State
    $process = [System.Diagnostics.Process]::Start($startInfo)
    $output = $process.StandardOutput.ReadToEndAsync()
    $errorText = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    $run = [pscustomobject]@{ ExitCode = $process.ExitCode; Output = $output.Result; Error = $errorText.Result }
    Write-Information "> hearth $($Arguments -join ' ') (exit $($run.ExitCode))"
    ($run.Output + $run.Error) -split "`r?`n" | Where-Object { $_ } | ForEach-Object { Write-Information "    $_" }
    $run
}

function Initialize-PendingWrite
{
    param([string] $Hearth, [pscustomobject] $Fixture)
    $stateFile = Join-Path $Fixture.State 'state.json'
    New-Item -ItemType Directory -Path $stateFile | Out-Null
    $interrupted = Invoke-Hearth -Hearth $Hearth -Fixture $Fixture -Arguments @('apply')
    Remove-Item -LiteralPath $stateFile
    if ($interrupted.ExitCode -ne 1 -or -not (Test-Path -LiteralPath (Join-Path $Fixture.State 'pending.json')))
    {
        throw [System.InvalidOperationException]::new("the interrupted apply left no pending write record (exit $($interrupted.ExitCode)).")
    }
}

function Get-StateSnapshot
{
    param([pscustomobject] $Fixture)
    $files = Get-ChildItem -LiteralPath $Fixture.State -File -Force | Sort-Object Name
    ($files | ForEach-Object { "$($_.Name) $((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash)" }) -join '; '
}

function Assert-ManifestErrorKeepsState
{
    param([string] $Repo, [string] $Out, [string] $Verb)
    $hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
    $fixture = Initialize-Fixture -Out $Out
    Initialize-PendingWrite -Hearth $hearth -Fixture $fixture
    Write-Manifest -Fixture $fixture -Json '{ "version": 1, "modules": { "git": [ { "source": "git/gitignore", "target": "{home}/.gitignore" } ], "extra": [ { "source": "git/gitconfig", "target": "{home}/.gitignore" } ] } }'
    $before = Get-StateSnapshot -Fixture $fixture
    "State folder before: $before"

    $run = Invoke-Hearth -Hearth $hearth -Fixture $fixture -Arguments @($Verb)

    $after = Get-StateSnapshot -Fixture $fixture
    "State folder after: $after"
    if ($run.ExitCode -ne 1 -or $run.Error -notmatch 'both place')
    {
        "FAIL: $Verb did not stop on the Manifest error (exit $($run.ExitCode))"
        exit 1
    }
    if ($after -ne $before)
    {
        "FAIL: $Verb changed the State folder on a Manifest error"
        exit 1
    }
    "PASS: $Verb stopped on the Manifest error and left the State folder as it was"
    exit 0
}
