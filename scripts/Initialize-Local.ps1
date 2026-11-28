$ErrorActionPreference = 'Stop'
$target = Join-Path (Split-Path $PSScriptRoot -Parent) '.env'
if (Test-Path -LiteralPath $target) { Write-Host '.env already exists; keeping its values.'; exit 0 }
function New-LocalSecret { $bytes = New-Object byte[] 48; $rng = [Security.Cryptography.RandomNumberGenerator]::Create(); try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }; [Convert]::ToBase64String($bytes) }
$template = Get-Content -Raw -LiteralPath (Join-Path (Split-Path $PSScriptRoot -Parent) '.env.example')
$template = $template.Replace('MYSQL_ROOT_PASSWORD=', 'MYSQL_ROOT_PASSWORD=' + (New-LocalSecret)).Replace('MYSQL_PASSWORD=', 'MYSQL_PASSWORD=' + (New-LocalSecret)).Replace('JWT_KEY=', 'JWT_KEY=' + (New-LocalSecret))
[IO.File]::WriteAllText($target, $template)
Write-Host 'Local .env generated. Do not commit it.'
