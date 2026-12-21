<#
.SYNOPSIS
  Writes app.env and sql.env next to this script: the local cluster's secrets, with a new random database password.
  Git ignores both files. Leaves existing files alone, because the database keeps the password it was created with.
  To start again with a new password, delete the files and the database's disk (docs/kubernetes.md, "Starting again").
#>
$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot 'app.env'
$sql = Join-Path $PSScriptRoot 'sql.env'

if ((Test-Path $app) -or (Test-Path $sql)) {
    Write-Host 'app.env or sql.env already exists: left as it is.'
    return
}

# Letters and digits only (nothing that means something in a connection string), plus a fixed part that meets
# SQL Server's rule of upper case, lower case, digit and symbol.
$chars = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
$bytes = [byte[]]::new(24)
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)  # works in Windows PowerShell 5.1 too
$password = 'Gb-' + (-join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] })) + '-9a'

Set-Content -Path $sql -Encoding ascii -Value "MSSQL_SA_PASSWORD=$password"
Set-Content -Path $app -Encoding ascii -Value @(
    "ConnectionStrings__GreenBelt=Server=sql,1433;Database=GreenBeltRelay;User Id=sa;Password=$password;TrustServerCertificate=True"
    '# GoogleSheets__ServiceAccountKey=  (optional: the key JSON on one line, for "Import from sheet")'
)
Write-Host "Wrote $app and $sql"
