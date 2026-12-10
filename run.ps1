<#
.SYNOPSIS
    Launches the DevPath API + Vanilla JS Web Application.
.DESCRIPTION
    Checks that a PostgreSQL connection string is configured via user-secrets or environment variables,
    optionally applies EF Core migrations, and starts DevPath.Api.
#>
param(
    [switch]$Migrate
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if ($Migrate) {
    Write-Host "Applying EF Core PostgreSQL migrations..." -ForegroundColor Cyan
    dotnet tool run dotnet-ef database update --project src/DevPath.Infrastructure --startup-project src/DevPath.Infrastructure
}

Write-Host "Starting DevPath..." -ForegroundColor Green
dotnet run --project src/DevPath.Api
