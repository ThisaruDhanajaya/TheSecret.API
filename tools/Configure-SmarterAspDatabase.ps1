<#
.SYNOPSIS
Checks the SmarterASP.NET database connection and configures local Development secrets.
.DESCRIPTION
Run from PowerShell. The database password is prompted with masked input and is
never written to repository files. User-secrets are used only for Development;
set ConnectionStrings__DefaultConnection separately on the production host.
This script does not apply migrations or copy existing data.
.EXAMPLE
.\tools\Configure-SmarterAspDatabase.ps1
#>
[CmdletBinding()]
param(
    # Use only after verifying that the host requires this certificate exception.
    [switch]$TrustServerCertificate
)

$ErrorActionPreference = 'Stop'
$apiProject = Join-Path $PSScriptRoot '..\TheSecret.API\TheSecret.API.csproj'
Add-Type -AssemblyName System.Data

$securePassword = Read-Host 'SmarterASP.NET database password' -AsSecureString
$passwordPointer = [IntPtr]::Zero
$connection = $null
$connectionSettings = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
try {
    $passwordPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($passwordPointer)
    if ([string]::IsNullOrWhiteSpace($password) -or $password -eq 'YOUR_DB_PASSWORD') {
        throw 'Enter the actual database password.'
    }

    $connectionSettings['Data Source'] = 'sql8005.site4now.net'
    $connectionSettings['Initial Catalog'] = 'db_ad175e_thesecretdb'
    $connectionSettings['User ID'] = 'db_ad175e_thesecretdb_admin'
    $connectionSettings['Password'] = $password
    $connectionSettings['Encrypt'] = $true
    $connectionSettings['TrustServerCertificate'] = $TrustServerCertificate.IsPresent
    if ($TrustServerCertificate) {
        Write-Warning 'SQL certificate validation is bypassed for this local connection by explicit request. This does not change production settings.'
    }
    $connectionSettings['Connect Timeout'] = 15

    $connection = New-Object System.Data.SqlClient.SqlConnection($connectionSettings.ConnectionString)
    try {
        $connection.Open()
    }
    catch {
        # Do not include connection details or credentials in error output.
        throw 'Database connection failed. Check the password, SQL access settings, and network access to sql8005.site4now.net.'
    }
    $connection.Close()

    # Pass JSON over stdin so the password does not appear in process arguments.
    @{ 'ConnectionStrings:DefaultConnection' = $connectionSettings.ConnectionString } |
        ConvertTo-Json -Compress |
        & dotnet user-secrets set --project $apiProject
    if ($LASTEXITCODE -ne 0) {
        throw 'The connection succeeded, but saving the Development user-secret failed.'
    }

    Write-Host 'Connection verified. Saved ConnectionStrings:DefaultConnection to Development user-secrets.'
    Write-Host 'No migrations were applied. Configure the production host connection separately.'
}
finally {
    if ($null -ne $connection) { $connection.Dispose() }
    $connectionSettings.Clear()
    $password = $null
    if ($passwordPointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($passwordPointer)
    }
    $securePassword.Dispose()
}
