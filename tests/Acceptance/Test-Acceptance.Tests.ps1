#Requires -Version 7.0

Describe 'Test-Acceptance.ps1 when a step throws' -Skip:$IsWindows {
    BeforeAll {
        $stub = Join-Path $TestDrive 'hearth'
        Set-Content -LiteralPath $stub -Value "#!/bin/sh`necho 'State: /not-the-sandbox'`n"
        [System.IO.File]::SetUnixFileMode($stub, [System.IO.UnixFileMode]'UserRead, UserWrite, UserExecute')
        $script:run = & (Join-Path $PSHOME 'pwsh') -NoProfile -File (Join-Path $PSScriptRoot 'Test-Acceptance.ps1') -Hearth $stub *>&1 | Out-String
        $script:exitCode = $LASTEXITCODE
        $script:kept = [regex]::Match($script:run, '(?m)^Fixtures kept for inspection: (?<path>\S+)').Groups['path'].Value
    }

    AfterAll {
        if ($script:kept -and (Test-Path -LiteralPath $script:kept))
        {
            Remove-Item -LiteralPath $script:kept -Recurse -Force
        }
    }

    It 'exits with a failure' {
        $script:exitCode | Should -Not -Be 0
    }

    It 'counts the crash as a failure in the summary' {
        $script:run | Should -Match '(?m)^Checks: 0, failed: 1$'
        $script:run | Should -Match '(?m)^FAIL run stopped early: hearth did not use HEARTH_STATE'
    }

    It 'keeps the fixtures for inspection' {
        $script:kept | Should -Not -BeNullOrEmpty
        Test-Path -LiteralPath $script:kept | Should -BeTrue
    }
}
