#Requires -Version 7.0

BeforeAll {
    $script:Runner = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) '.agents/skills/verify-hearth/scenarios.ps1'
    $script:Pwsh = (Get-Process -Id $PID).Path

    function Invoke-FixtureGit
    {
        param([string] $Path, [string[]] $Arguments)
        $output = & git -C $Path -c user.name=test -c user.email=test@example.invalid @Arguments
        if ($LASTEXITCODE -ne 0) { throw "git $($Arguments -join ' ') failed in $Path" }
        $output
    }

    function Write-Frozen
    {
        param([string] $Folder)
        $lines = Get-ChildItem -LiteralPath $Folder -File -Recurse -Force |
            ForEach-Object { [pscustomobject]@{ File = $_; Name = [IO.Path]::GetRelativePath($Folder, $_.FullName).Replace('\', '/') } } |
            Where-Object Name -NE 'frozen.sha256' | Sort-Object Name |
            ForEach-Object { "$((Get-FileHash -LiteralPath $_.File.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)" }
        [IO.File]::WriteAllText((Join-Path $Folder 'frozen.sha256'), (($lines -join "`n") + "`n"))
    }

    function Build-RunnerFixture
    {
        param([hashtable] $Scenarios)
        $path = Join-Path $TestDrive ([guid]::NewGuid().ToString('N').Substring(0, 8))
        $skill = Join-Path $path '.agents/skills/verify-hearth'
        New-Item -ItemType Directory -Path $skill -Force | Out-Null
        Copy-Item -LiteralPath $script:Runner -Destination $skill
        Set-Content -LiteralPath (Join-Path $path 'greet.ps1') -Value "param([string] `$Name = 'world')`n`"Hello, `$Name`""
        Invoke-FixtureGit $path @('init', '-q', '-b', 'main') | Out-Null
        Invoke-FixtureGit $path @('add', '-A') | Out-Null
        Invoke-FixtureGit $path @('commit', '-qm', 'base') | Out-Null
        $base = "$(Invoke-FixtureGit $path @('rev-parse', 'HEAD'))"
        Invoke-FixtureGit $path @('checkout', '-qb', 'feat/1-shout') | Out-Null
        $folder = Join-Path $skill 'scenarios/1-shout'
        New-Item -ItemType Directory -Path $folder | Out-Null
        foreach ($name in $Scenarios.Keys)
        {
            New-Item -ItemType Directory -Path (Split-Path (Join-Path $folder $name) -Parent) -Force | Out-Null
            Set-Content -LiteralPath (Join-Path $folder $name) -Value $Scenarios[$name]
        }
        Write-Frozen $folder
        Invoke-FixtureGit $path @('add', '-A') | Out-Null
        Invoke-FixtureGit $path @('commit', '-qm', 'spec: scenarios') | Out-Null
        Set-Content -LiteralPath (Join-Path $path 'greet.ps1') -Value "param([string] `$Name = 'world', [switch] `$Shout)`n`$g = `"Hello, `$Name`"`nif (`$Shout) { `$g.ToUpperInvariant() } else { `$g }"
        Invoke-FixtureGit $path @('commit', '-qam', 'feat: shout') | Out-Null
        [pscustomobject]@{ Path = $path; Folder = $folder; Base = $base; Head = "$(Invoke-FixtureGit $path @('rev-parse', 'HEAD'))" }
    }

    function Invoke-Runner
    {
        param([string] $Fixture, [string] $Commit, [string] $Spec = '1-shout')
        $runner = Join-Path $Fixture '.agents/skills/verify-hearth/scenarios.ps1'
        $output = @(& $script:Pwsh -NoProfile -File $runner -Spec $Spec -Commit $Commit 2>&1 | ForEach-Object { "$_" })
        $rows = foreach ($line in $output)
        {
            if ($line -match '^\|\s*(AC[^|]*?)\s*\|\s*([0-9a-f]{7,40})\s*\|\s*(-?\d+)\s*\|(.*)\|\s*(PASS|RED|FAIL)\s*\|\s*$')
            {
                [pscustomobject]@{ Scenario = $Matches[1]; Commit = $Matches[2]; Exit = [int]$Matches[3]; Key = $Matches[4].Trim(); Result = $Matches[5] }
            }
        }
        [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = $output; Rows = @($rows) }
    }

    $script:Shout = @'
# Base: red "FAIL: greet.ps1 has no -Shout"
param([string] $Repo, [string] $Out)
$printed = & pwsh -NoProfile -File (Join-Path $Repo 'greet.ps1') -Name Ada -Shout 2>&1
"printed: $printed"
if ("$printed" -ceq 'HELLO, ADA') { 'PASS: greet.ps1 shouts'; exit 0 }
'FAIL: greet.ps1 has no -Shout'
exit 1
'@
}

Describe 'scenarios.ps1' {
    It 'gives a red row on the base for the declared reason and a pass row on the head' {
        $fixture = Build-RunnerFixture @{ 'AC1-shout.ps1' = $script:Shout }

        $base = Invoke-Runner $fixture.Path $fixture.Base
        $base.ExitCode | Should -Be 1
        $base.Rows.Count | Should -Be 1
        $base.Rows[0].Scenario | Should -Be 'AC1-shout'
        $fixture.Base | Should -BeLike "$($base.Rows[0].Commit)*"
        $base.Rows[0].Exit | Should -Be 1
        $base.Rows[0].Key | Should -Be 'FAIL: greet.ps1 has no -Shout'
        $base.Rows[0].Result | Should -Be 'RED'

        $head = Invoke-Runner $fixture.Path $fixture.Head
        $head.ExitCode | Should -Be 0
        $head.Rows.Count | Should -Be 1
        $fixture.Head | Should -BeLike "$($head.Rows[0].Commit)*"
        $head.Rows[0].Exit | Should -Be 0
        $head.Rows[0].Key | Should -Be 'PASS: greet.ps1 shouts'
        $head.Rows[0].Result | Should -Be 'PASS'
    }

    It 'fails a red scenario that fails for another reason, and passes a same scenario' {
        $fixture = Build-RunnerFixture @{
            'AC1-shout.ps1' = $script:Shout -replace 'red "FAIL: greet.ps1 has no -Shout"', 'red "FAIL: no shout switch"'
            'AC2-default.ps1' = "# Base: same`nparam([string] `$Repo, [string] `$Out)`n'PASS: greets the world'`nexit 0"
        }

        $base = Invoke-Runner $fixture.Path $fixture.Base

        $base.ExitCode | Should -Be 1
        ($base.Rows | Where-Object Scenario -EQ 'AC1-shout').Result | Should -Be 'FAIL'
        ($base.Rows | Where-Object Scenario -EQ 'AC2-default').Result | Should -Be 'PASS'
    }

    It 'refuses a scenario changed after it was frozen, names it and prints no row' {
        $fixture = Build-RunnerFixture @{ 'AC1-shout.ps1' = $script:Shout }
        Set-Content -LiteralPath (Join-Path $fixture.Folder 'AC1-shout.ps1') -Value "# Base: red `"FAIL`"`n'PASS: weakened'`nexit 0"

        $run = Invoke-Runner $fixture.Path $fixture.Head

        $run.ExitCode | Should -Be 1
        ($run.Output -join "`n") | Should -Match 'AC1-shout\.ps1'
        $run.Rows.Count | Should -Be 0
    }

    It 'refuses a frozen scenario that is gone, and names it as missing' {
        $fixture = Build-RunnerFixture @{ 'AC1-shout.ps1' = $script:Shout; 'AC2-extra.ps1' = $script:Shout }
        Remove-Item -LiteralPath (Join-Path $fixture.Folder 'AC2-extra.ps1')

        $run = Invoke-Runner $fixture.Path $fixture.Head

        $run.ExitCode | Should -Be 1
        ($run.Output -join "`n") | Should -Match 'AC2-extra\.ps1 \(missing\)'
        $run.Rows.Count | Should -Be 0
    }

    It "runs each scenario in its own HOME and keeps the caller's NuGet package cache" {
        $fixture = Build-RunnerFixture @{
            'AC1-home.ps1' = "# Base: same`nparam([string] `$Repo, [string] `$Out)`nSet-Content -LiteralPath (Join-Path `$HOME '.probe') -Value x`n`"NUGET=`$env:NUGET_PACKAGES`"`n'PASS: wrote the probe'`nexit 0"
        }
        $callerHome = Join-Path $TestDrive 'caller-home'
        New-Item -ItemType Directory -Path $callerHome | Out-Null
        $saved = @{ HOME = $env:HOME; NUGET_PACKAGES = $env:NUGET_PACKAGES }
        $env:HOME = $callerHome
        $env:NUGET_PACKAGES = $null
        try { $run = Invoke-Runner $fixture.Path $fixture.Head }
        finally { $env:HOME = $saved.HOME; $env:NUGET_PACKAGES = $saved.NUGET_PACKAGES }

        $run.Rows[0].Result | Should -Be 'PASS'
        Join-Path $callerHome '.probe' | Should -Not -Exist
        $run.Output | Should -Contain "NUGET=$(Join-Path $callerHome '.nuget/packages')"
    }

    It 'exits 1 and names the commit when it is not a commit' {
        $fixture = Build-RunnerFixture @{ 'AC1-shout.ps1' = $script:Shout }

        $run = Invoke-Runner $fixture.Path 'no-such-ref'

        $run.ExitCode | Should -Be 1
        ($run.Output -join "`n") | Should -Match "'no-such-ref' is not a commit"
        $run.Rows.Count | Should -Be 0
    }

    It 'exits 1 and names the spec when it has no frozen scenarios' {
        $fixture = Build-RunnerFixture @{ 'AC1-shout.ps1' = $script:Shout }

        $run = Invoke-Runner $fixture.Path $fixture.Head -Spec '2-missing'

        $run.ExitCode | Should -Be 1
        ($run.Output -join "`n") | Should -Match '2-missing'
        $run.Rows.Count | Should -Be 0
    }

    It 'runs the scenarios in the order of their criterion number' {
        $same = "# Base: same`nparam([string] `$Repo, [string] `$Out)`n'PASS: ran'`nexit 0"
        $fixture = Build-RunnerFixture @{ 'AC10-a.ps1' = $same; 'AC2-b.ps1' = $same }

        $run = Invoke-Runner $fixture.Path $fixture.Head

        $run.Rows.Scenario | Should -Be @('AC2-b', 'AC10-a')
    }

    It 'prints the table with no row and exits 1 when the folder has no scenario script' {
        $fixture = Build-RunnerFixture @{ 'Kit.ps1' = "'helper'" }

        $run = Invoke-Runner $fixture.Path $fixture.Head

        $run.ExitCode | Should -Be 1
        $run.Output | Should -Contain '| Scenario | Commit | Exit | Key output | Result |'
        $run.Rows.Count | Should -Be 0
    }

    It 'escapes a pipe in the key output so the row keeps its columns' {
        $fixture = Build-RunnerFixture @{ 'AC1-pipe.ps1' = "# Base: same`nparam([string] `$Repo, [string] `$Out)`n'PASS: a|b'`nexit 0" }

        $run = Invoke-Runner $fixture.Path $fixture.Head

        $run.Rows[0].Key | Should -BeExactly 'PASS: a\|b'
    }

    It 'removes its worktree after the run' {
        $fixture = Build-RunnerFixture @{ 'AC1-shout.ps1' = $script:Shout }

        Invoke-Runner $fixture.Path $fixture.Base | Out-Null

        @(Invoke-FixtureGit $fixture.Path @('worktree', 'list')).Count | Should -Be 1
    }
}
