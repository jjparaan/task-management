# Stores this project's local passwords in .NET user secrets, outside the repository. Nothing is printed or kept in history.
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '..\backend\src\TaskManagement.Api\TaskManagement.Api.csproj'
$secretsId = ([xml](Get-Content -Raw $project)).SelectSingleNode('//UserSecretsId').InnerText
if (-not $secretsId) { throw 'The API project has no UserSecretsId.' }

# [string] matters: Read-Host returns a wrapped value, which the connection string builder refuses.
function Read-Text([string]$label, [string]$default) {
    [string]$text = Read-Host $label
    if ($text.Trim()) { $text.Trim() } else { $default }
}
function Read-Secret([string]$label) {
    $secure = Read-Host $label -AsSecureString
    [System.Net.NetworkCredential]::new('', $secure).Password
}

[string]$port = Read-Text 'PostgreSQL port (press Enter for 5432)' '5432'
if ($port -notmatch '^\d{1,5}$') { throw 'The port must be a number, such as 5432.' }
[string]$user = Read-Text 'PostgreSQL username (press Enter for postgres)' 'postgres'
[string]$database = Read-Secret 'PostgreSQL password'
[string]$adminName = Read-Text 'Username for the first Superadmin' ''
if (-not $adminName) { throw 'The Superadmin needs a username.' }
[string]$adminPassword = Read-Secret 'Password for the first Superadmin (8 or more characters)'
if ($adminPassword.Length -lt 8) { throw 'The Superadmin password needs at least 8 characters.' }

$bytes = New-Object byte[] 48
$random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$random.GetBytes($bytes)

$connection = New-Object System.Data.Common.DbConnectionStringBuilder
$connection['Host'] = 'localhost'
$connection['Port'] = $port
$connection['Database'] = 'task_management'
$connection['Username'] = $user
$connection['Password'] = $database

# Written here rather than piped to "dotnet user-secrets", because Windows PowerShell can add a byte-order mark that it cannot read.
$folder = Join-Path $env:APPDATA "Microsoft\UserSecrets\$secretsId"
$file = Join-Path $folder 'secrets.json'
$secrets = if (Test-Path $file) { [System.IO.File]::ReadAllText($file) | ConvertFrom-Json } else { New-Object psobject }
$values = [ordered]@{
    'ConnectionStrings:Default' = [string]$connection.ConnectionString
    'Jwt:Key'                   = [Convert]::ToBase64String($bytes)
    'Seed:SuperAdminUsername'   = $adminName
    'Seed:SuperAdminPassword'   = $adminPassword
}
foreach ($name in $values.Keys) { $secrets | Add-Member -NotePropertyName $name -NotePropertyValue $values[$name] -Force }
New-Item -ItemType Directory -Force $folder | Out-Null
[System.IO.File]::WriteAllText($file, ($secrets | ConvertTo-Json), (New-Object System.Text.UTF8Encoding $false))
Write-Host 'Saved. You can close this window.'
