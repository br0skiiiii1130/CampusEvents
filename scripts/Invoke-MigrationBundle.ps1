<#
.SYNOPSIS
  CEMS Lesson 10: apply the REVIEWED migration bundle as the MIGRATION operator (human-run only).
.DESCRIPTION
  Run from YOUR machine (its public IP must be in the SQL firewall) after the SOP preflight:
  target confirmed, backup/recovery point confirmed, bundle digest matches the recorded one.
  The migration connection string is read with a hidden prompt, placed only in this process's
  environment, and removed afterwards. It is never echoed, logged or passed as an argument.
  Never run this from the web app, at app startup, or in the deploy workflow.
#>
param(
    [string]$Bundle = '.\artifacts\cems-migrate.exe',
    [Parameter(Mandatory = $true)][string]$ExpectedSha256
)
$ErrorActionPreference = 'Stop'
$actual = (Get-FileHash $Bundle -Algorithm SHA256).Hash
if ($actual -ne $ExpectedSha256.ToUpperInvariant()) { throw "Bundle digest mismatch: refusing to run." }

$secure = Read-Host -AsSecureString 'Migration connection string (SQL admin/migrator for cemsdb; input hidden)'
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try {
    $env:ConnectionStrings__DefaultConnection = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    & $Bundle
    if ($LASTEXITCODE -ne 0) { throw "Migration bundle failed with exit code $LASTEXITCODE. Block application promotion." }
    Write-Host 'Migration applied. Verify __EFMigrationsHistory, then remove your temporary firewall rule.'
}
finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue
    Remove-Item Env:ASPNETCORE_ENVIRONMENT -ErrorAction SilentlyContinue
}
