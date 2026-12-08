<#
.SYNOPSIS
  CEMS Lesson 10: generate the reviewed schema artifacts from the current commit.
.DESCRIPTION
  Produces (under .\artifacts, which is git-ignored):
    - cems-idempotent.sql : idempotent EF Core migration script for human review/execution
    - cems-migrate[.exe]  : self-contained EF Core migration bundle
    - *.sha256            : SHA-256 digests to record in docs/Operations-SOP.md
  This script NEVER connects to a database and NEVER applies a migration.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\scripts\New-MigrationArtifacts.ps1
  powershell -ExecutionPolicy Bypass -File .\scripts\New-MigrationArtifacts.ps1 -Runtime linux-x64
#>
param(
    [string]$Runtime = 'win-x64'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$project = '.\src\CampusEvents\CampusEvents.csproj'
New-Item -ItemType Directory -Force .\artifacts | Out-Null

dotnet tool restore
if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed.' }

dotnet ef migrations script --idempotent --project $project --startup-project $project -o .\artifacts\cems-idempotent.sql
if ($LASTEXITCODE -ne 0) { throw 'Idempotent script generation failed.' }

$bundle = if ($Runtime -like 'win-*') { '.\artifacts\cems-migrate.exe' } else { '.\artifacts\cems-migrate' }
dotnet ef migrations bundle --project $project --startup-project $project --self-contained -r $Runtime -o $bundle --force
if ($LASTEXITCODE -ne 0) { throw 'Migration bundle generation failed.' }

foreach ($file in @('.\artifacts\cems-idempotent.sql', $bundle)) {
    $hash = (Get-FileHash $file -Algorithm SHA256).Hash
    "$hash" | Set-Content "$file.sha256"
    Write-Host "$file SHA-256: $hash"
}
Write-Host 'Review artifacts\cems-idempotent.sql before any execution. Record the commit and digests in docs/Operations-SOP.md.'
