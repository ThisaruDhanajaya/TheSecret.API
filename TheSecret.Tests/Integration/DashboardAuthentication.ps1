param([switch]$SkipBuild, [string]$TestConnectionString)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($TestConnectionString)) {
    throw 'SQL authentication now persists test accounts. Supply -TestConnectionString for a disposable migrated database, or run dotnet run --project TheSecret.Tests/Integration/AuthPersistence/AuthPersistenceChecks.csproj for automatic isolation and cleanup.'
}
Add-Type -AssemblyName System.Net.Http
$apiRoot = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'TheSecret.API'

if (-not $SkipBuild) {
    dotnet build (Join-Path $apiRoot 'TheSecret.API.csproj') --nologo
    if ($LASTEXITCODE -ne 0) { throw 'API build failed.' }
}

function New-RandomSecret {
    $bytes = New-Object byte[] 48
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $rng.GetBytes($bytes)
        return [Convert]::ToBase64String($bytes)
    } finally { $rng.Dispose() }
}

function ConvertTo-Base64Url([byte[]]$Bytes) {
    return [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

function Read-Claims([string]$Token) {
    $payload = $Token.Split('.')[1].Replace('-', '+').Replace('_', '/')
    $payload = $payload.PadRight($payload.Length + ((4 - $payload.Length % 4) % 4), '=')
    return [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($payload)) | ConvertFrom-Json
}

function New-TestToken($Claims, [string]$Key, [switch]$Unsigned) {
    $algorithm = if ($Unsigned) { 'none' } else { 'HS256' }
    $header = ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes((@{ alg = $algorithm; typ = 'JWT' } | ConvertTo-Json -Compress)))
    $payload = ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes(($Claims | ConvertTo-Json -Compress)))
    $data = $header + '.' + $payload
    if ($Unsigned) { return $data + '.' }
    $hmac = New-Object System.Security.Cryptography.HMACSHA256
    try {
        $hmac.Key = [Text.Encoding]::UTF8.GetBytes($Key)
        return $data + '.' + (ConvertTo-Base64Url ($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($data))))
    } finally { $hmac.Dispose() }
}

function Send-Request([string]$Method, [string]$Path, $Body = $null, [string]$Token = '', $Client = $script:client) {
    $request = New-Object System.Net.Http.HttpRequestMessage
    $request.Method = New-Object System.Net.Http.HttpMethod($Method)
    $request.RequestUri = [uri]($script:baseUrl + $Path)
    if ($null -ne $Body) {
        $json = $Body | ConvertTo-Json -Compress
        $request.Content = New-Object System.Net.Http.StringContent($json, [Text.Encoding]::UTF8, 'application/json')
    }
    if ($Token) { $request.Headers.TryAddWithoutValidation('Authorization', 'Bearer ' + $Token) | Out-Null }
    try {
        $response = $Client.SendAsync($request).GetAwaiter().GetResult()
        try {
            return [pscustomobject]@{
                Status = [int]$response.StatusCode
                Body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                CacheControl = [string]$response.Headers.CacheControl
            }
        } finally { $response.Dispose() }
    } finally { $request.Dispose() }
}

$script:checkCount = 0
function Assert-Status($Response, [int]$Expected, [string]$Name) {
    if ($Response.Status -ne $Expected) { throw "$Name expected HTTP $Expected, got $($Response.Status)." }
    $script:checkCount++
    Write-Host "PASS: $Name"
}

$listener = New-Object System.Net.Sockets.TcpListener([Net.IPAddress]::Loopback, 0)
$listener.Start()
$port = $listener.LocalEndpoint.Port
$listener.Stop()
$script:baseUrl = 'http://127.0.0.1:' + $port
$signingKey = New-RandomSecret
$adminPassword = New-RandomSecret
$adminEmail = 'dashboard-check@example.test'
$process = New-Object System.Diagnostics.Process
$process.StartInfo.FileName = 'dotnet'
$process.StartInfo.Arguments = '"' + (Join-Path $apiRoot 'bin/Debug/net8.0/TheSecret.API.dll') + '" --urls ' + $script:baseUrl
$process.StartInfo.WorkingDirectory = $apiRoot
$process.StartInfo.UseShellExecute = $false
$process.StartInfo.CreateNoWindow = $true
$process.StartInfo.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
$process.StartInfo.RedirectStandardOutput = $true
$process.StartInfo.RedirectStandardError = $true
$process.StartInfo.EnvironmentVariables['ASPNETCORE_ENVIRONMENT'] = 'Development'
$process.StartInfo.EnvironmentVariables['ConnectionStrings__DefaultConnection'] = $TestConnectionString
$process.StartInfo.EnvironmentVariables['Jwt__SigningKey'] = $signingKey
$process.StartInfo.EnvironmentVariables['Jwt__Issuer'] = 'TheSecret.API'
$process.StartInfo.EnvironmentVariables['Jwt__Audience'] = 'TheSecret.Client'
$process.StartInfo.EnvironmentVariables['Auth__Admin__Email'] = $adminEmail
$process.StartInfo.EnvironmentVariables['Auth__Admin__Password'] = $adminPassword
$handler = New-Object System.Net.Http.HttpClientHandler
$handler.UseCookies = $false
$handler.UseProxy = $false
$script:client = New-Object System.Net.Http.HttpClient($handler)
$script:client.Timeout = [TimeSpan]::FromSeconds(5)
$cookieHandler = New-Object System.Net.Http.HttpClientHandler
$cookieHandler.UseProxy = $false
$cookieClient = New-Object System.Net.Http.HttpClient($cookieHandler)

try {
    $process.Start() | Out-Null
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    $ready = $false
    for ($attempt = 0; $attempt -lt 100; $attempt++) {
        if ($process.HasExited) { throw ('API exited: ' + $stderr.GetAwaiter().GetResult() + $stdout.GetAwaiter().GetResult()) }
        try {
            $anonymous = Send-Request GET '/api/admin/dashboard/summary'
            $ready = $true
            break
        } catch { Start-Sleep -Milliseconds 100 }
    }
    if (-not $ready) { throw 'API did not become ready.' }
    Assert-Status $anonymous 401 'anonymous dashboard is rejected'
    Assert-Status (Send-Request GET '/api/admin/dashboard/summary' -Token 'invalid') 401 'malformed bearer is rejected'

    $customerPassword = New-RandomSecret
    $registered = Send-Request POST '/api/auth/register' -Body @{
        fullName = 'Dashboard Test Customer'; email = 'customer-check@example.test'; password = $customerPassword; role = 'Admin'
    }
    Assert-Status $registered 201 'customer registration succeeds'
    if (($registered.Body | ConvertFrom-Json).role -ne 'Customer') { throw 'Public registration elevated a role.' }
    Assert-Status (Send-Request POST '/api/auth/token' -Body @{ email = $adminEmail; password = 'incorrect' }) 401 'incorrect credentials cannot get a token'
    $customerLogin = Send-Request POST '/api/auth/token' -Body @{ email = 'customer-check@example.test'; password = $customerPassword }
    Assert-Status $customerLogin 200 'customer token is issued'
    $customerToken = ($customerLogin.Body | ConvertFrom-Json).accessToken
    Assert-Status (Send-Request GET '/api/admin/dashboard/summary' -Token $customerToken) 403 'customer cannot access admin dashboard'

    $adminLogin = Send-Request POST '/api/auth/token' -Body @{ email = $adminEmail; password = $adminPassword }
    Assert-Status $adminLogin 200 'admin token is issued'
    if ($adminLogin.CacheControl -notmatch 'no-store') { throw 'Token response must disable caching.' }
    $adminToken = ($adminLogin.Body | ConvertFrom-Json).accessToken
    $summary = Send-Request GET '/api/admin/dashboard/summary' -Token $adminToken
    Assert-Status $summary 200 'admin bearer can query database summary'
    $summaryData = $summary.Body | ConvertFrom-Json
    foreach ($field in @('totalProducts', 'totalOrders', 'totalCustomers', 'totalRevenue', 'pendingOrders', 'pendingDeliveries')) {
        if ($null -eq $summaryData.$field) { throw "Summary field $field is missing." }
    }
    Assert-Status (Send-Request GET '/api/auth/me' -Token $adminToken) 200 'bearer user identifier supports existing me endpoint'

    foreach ($invalidCase in @('expired', 'issuer', 'audience', 'signature', 'unsigned', 'session', 'role', 'user')) {
        $claims = Read-Claims $adminToken
        $key = $signingKey
        switch ($invalidCase) {
            'expired' { $claims.exp = [DateTimeOffset]::UtcNow.AddMinutes(-2).ToUnixTimeSeconds(); $claims.nbf = $claims.exp - 60 }
            'issuer' { $claims.iss = 'other-issuer' }
            'audience' { $claims.aud = 'other-audience' }
            'signature' { $key = New-RandomSecret }
            'session' { $claims.session_version = 'old-session' }
            'role' { $claims.role = 'Customer' }
            'user' { $claims.'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier' = '2147483647' }
        }
        $token = New-TestToken $claims $key -Unsigned:($invalidCase -eq 'unsigned')
        Assert-Status (Send-Request GET '/api/admin/dashboard/summary' -Token $token) 401 "$invalidCase token is rejected"
    }
    $elevatedClaims = Read-Claims $customerToken
    $elevatedClaims.role = 'Admin'
    Assert-Status (Send-Request GET '/api/admin/dashboard/summary' -Token (New-TestToken $elevatedClaims $signingKey)) 401 'customer role escalation is rejected against server state'

    Assert-Status (Send-Request POST '/api/auth/login' -Body @{ email = $adminEmail; password = $adminPassword } -Client $cookieClient) 200 'existing cookie login succeeds'
    Assert-Status (Send-Request GET '/api/admin/dashboard/summary' -Client $cookieClient) 200 'admin cookie authorizes dashboard'
    Assert-Status (Send-Request GET '/api/admin/dashboard/summary' -Token 'invalid' -Client $cookieClient) 401 'invalid bearer cannot fall back to a valid cookie'
    Assert-Status (Send-Request POST '/api/auth/logout' -Client $cookieClient) 204 'cookie logout succeeds'
    Assert-Status (Send-Request GET '/api/admin/dashboard/summary' -Client $cookieClient) 401 'logged out cookie loses access'
    Write-Host "Passed $script:checkCount HTTP checks. Test credentials existed only in the test process."
} finally {
    if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
    $process.Dispose()
    $script:client.Dispose()
    $cookieClient.Dispose()
}
