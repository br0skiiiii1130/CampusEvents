<#
.SYNOPSIS
  CEMS Lesson 10: create the FIRST production Administrator (human-run, one time).
.DESCRIPTION
  Starts the published CEMS app in its console-only bootstrap mode
  (--bootstrap-administrator). The web server is not started and no HTTP endpoint exists.
  The app refuses if any Administrator already exists.
  Uses the RUNTIME connection (Identity rows are ordinary data; no schema rights needed).
  All secrets are read with hidden prompts into this process only and removed afterwards.
  Your machine's public IP must temporarily be allowed in the SQL firewall.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\scripts\Bootstrap-Administrator.ps1 -Email admin@your-campus.example
#>
param(
    [Parameter(Mandatory = $true)][string]$Email,
    [string]$DisplayName = 'CEMS Administrator',
    [string]$PublishedApp = '.\artifacts\CampusEvents-Release\CampusEvents.dll'
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path $PublishedApp)) {
    throw "Published app not found. Run: dotnet publish .\src\CampusEvents\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release"
}

function Read-Secret([string]$prompt) {
    $secure = Read-Host -AsSecureString $prompt
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}

try {
    $env:ConnectionStrings__DefaultConnection = Read-Secret 'Runtime connection string for cemsdb (input hidden)'
    $env:BootstrapAdministrator__Password = Read-Secret 'New Administrator password (8+ chars, digit, upper, lower; input hidden)'
    $env:BootstrapAdministrator__Email = $Email
    $env:BootstrapAdministrator__DisplayName = $DisplayName
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    dotnet $PublishedApp --bootstrap-administrator
    if ($LASTEXITCODE -ne 0) { throw "Bootstrap refused or failed (exit code $LASTEXITCODE). See the console message." }
    Write-Host 'First Administrator ready. Sign in on the live site, then remove your temporary SQL firewall rule.'
}
finally {
    foreach ($name in 'ConnectionStrings__DefaultConnection','BootstrapAdministrator__Password','BootstrapAdministrator__Email','BootstrapAdministrator__DisplayName','ASPNETCORE_ENVIRONMENT') {
        Remove-Item "Env:$name" -ErrorAction SilentlyContinue
    }
}
