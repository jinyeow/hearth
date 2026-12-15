# Base: red "FAIL: import changed the State folder on a Manifest error"
param([string] $Repo, [string] $Out)
. (Join-Path $PSScriptRoot 'Kit.ps1')
Assert-ManifestErrorKeepsState -Repo $Repo -Out $Out -Verb 'import'
