# Stores this project's local passwords in .NET user secrets, outside the repository. Nothing is printed or kept in history.
$ErrorActionPreference = 'Stop'
$OutputEncoding = New-Object System.Text.UTF8Encoding $false
$api = Join-Path $PSScriptRoot '..\backend\src\TaskManagement.Api'
function Read-Secret([string]$label) {
    $secure = Read-Host $label -AsSecureString
    [System.Net.NetworkCredential]::new('', $secure).Password
}
$port = Read-Host 'PostgreSQL port (press Enter for 5432)'
if (-not $port) { $port = '5432' }
$user = Read-Host 'PostgreSQL username (press Enter for postgres)'
if (-not $user) { $user = 'postgres' }
$database = Read-Secret 'PostgreSQL password'
$adminName = Read-Host 'Username for the first Superadmin'
$adminPassword = Read-Secret 'Password for the first Superadmin (8 or more characters)'
if ($adminPassword.Length -lt 8) { throw 'The Superadmin password needs at least 8 characters.' }
$bytes = New-Object byte[] 48
$random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$random.GetBytes($bytes)
$connection = New-Object System.Data.Common.DbConnectionStringBuilder
$connection['Host'] = 'localhost'; $connection['Port'] = $port; $connection['Database'] = 'task_management'
$connection['Username'] = $user; $connection['Password'] = $database
@{
    'ConnectionStrings:Default' = $connection.ConnectionString
    'Jwt:Key'                   = [Convert]::ToBase64String($bytes)
    'Seed:SuperAdminUsername'   = $adminName
    'Seed:SuperAdminPassword'   = $adminPassword
} | ConvertTo-Json | dotnet user-secrets set --project $api
if ($LASTEXITCODE -ne 0) { throw 'The secrets could not be saved.' }
Write-Host 'Saved. You can close this window.'
