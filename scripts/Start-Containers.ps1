$ErrorActionPreference = 'Stop'
if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Docker is not installed or is not on PATH. Install/start Docker Desktop with Linux containers, then rerun this script.' }
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    & "$PSScriptRoot/Initialize-Local.ps1"
    $containerOS = docker info --format '{{.OSType}}'
    if ($LASTEXITCODE -ne 0) { throw 'Docker Engine is not running.' }
    if ($containerOS -ne 'linux') { throw 'Select Linux containers in Docker Desktop before starting this stack.' }
    docker compose -f compose.stack.yml config --quiet
    if ($LASTEXITCODE -ne 0) { throw 'Invalid Compose configuration.' }
    docker compose -f compose.stack.yml up -d --build --wait
    if ($LASTEXITCODE -ne 0) { throw 'Container startup failed. Inspect docker compose -f compose.stack.yml logs.' }
    docker compose -f compose.stack.yml ps
    if ($LASTEXITCODE -ne 0) { throw 'Could not list the backend containers.' }
    $apiAddress = docker compose -f compose.stack.yml port api 8080
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the API port.' }
    Write-Host "API port mapping: $apiAddress"
} finally { Pop-Location }
