#Requires -Version 7
<#
.SYNOPSIS
Publishes hearth from a checkout the way CI ships it, and prints the binary's path.

.DESCRIPTION
Runs dotnet publish on src/Hearth as a self-contained single file for this machine's runtime,
into <Repo>/bin/publish. When the binary is already there, it publishes nothing. A scenario calls
it to get the shipped binary of the commit under test:

    $hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo

.PARAMETER Repo
The checkout to publish from, such as the worktree the Scenario runner passes as -Repo.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Repo
)

$ErrorActionPreference = 'Stop'

$project = Join-Path $Repo 'src/Hearth'
if (-not (Test-Path -LiteralPath $project)) { throw [System.IO.DirectoryNotFoundException]::new("$project does not exist, so $Repo is not a hearth checkout.") }
$out = Join-Path $Repo 'bin/publish'
$binary = Join-Path $out ($IsWindows ? 'hearth.exe' : 'hearth')
if (-not (Test-Path -LiteralPath $binary))
{
    $runtime = [System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
    $log = & dotnet publish $project -c Release -r $runtime --self-contained -p:PublishSingleFile=true -o $out 2>&1
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish of $project for $runtime failed with exit $LASTEXITCODE`n$($log -join "`n")" }
}
$binary
