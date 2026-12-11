# Confere a publicação: health, chave da página e rotas do APK fechadas pela internet.
# Uso: $env:WEB_API_KEY = '<chave>'; .\smoke-test.ps1 -BaseUrl https://motorista-apk.comproveplat.com
param(
    [Parameter(Mandatory)][string]$BaseUrl
)

$ErrorActionPreference = 'Stop'
$base = $BaseUrl.TrimEnd('/')
$failures = 0

function Invoke-Probe([string]$method, [string]$path, [hashtable]$headers = @{}, [string]$body = $null) {
    $params = @{ Uri = "$base$path"; Method = $method; Headers = $headers; UseBasicParsing = $true; TimeoutSec = 30 }
    if ($body) { $params.Body = $body; $params.ContentType = 'application/json; charset=utf-8' }
    try {
        $response = Invoke-WebRequest @params
        return [pscustomobject]@{ Status = [int]$response.StatusCode; Content = [string]$response.Content }
    } catch {
        if ($null -eq $_.Exception.Response) { throw }
        return [pscustomobject]@{ Status = [int]$_.Exception.Response.StatusCode; Content = [string]$_.ErrorDetails.Message }
    }
}

function Assert-Check([string]$label, [bool]$passed, [string]$detail) {
    if ($passed) { Write-Host "OK: $label ($detail)" -ForegroundColor Green }
    else { $script:failures++; Write-Host "FALHA: $label ($detail)" -ForegroundColor Red }
}

$health = Invoke-Probe 'GET' '/health'
Assert-Check 'health responde 200' ($health.Status -eq 200) "HTTP $($health.Status)"

$noKey = Invoke-Probe 'POST' '/v1/web/eventos' @{} '{}'
Assert-Check 'rota da página sem chave é recusada' ($noKey.Status -eq 401) "HTTP $($noKey.Status)"

$apkRoute = Invoke-Probe 'GET' '/v1/sync/pull'
Assert-Check 'rota do APK não está publicada' ($apkRoute.Status -eq 404) "HTTP $($apkRoute.Status)"

if ($env:WEB_API_KEY) {
    $body = @{
        clique_id = "smoke-$([guid]::NewGuid().ToString('N'))"
        motorista_id = '1x2'
        tipo = 'recolhimento_feito'
        ocorrido_em = (Get-Date -Format 'yyyy-MM-ddTHH:mm:sszzz')
        payload = @{}
    } | ConvertTo-Json -Depth 5
    $withKey = Invoke-Probe 'POST' '/v1/web/eventos' @{ 'X-Api-Key' = $env:WEB_API_KEY } $body
    $expected = $withKey.Status -eq 200 -and $withKey.Content -match 'motorista_nao_autorizado'
    Assert-Check 'chave aceita e Bubble consultado (motorista inexistente)' $expected "HTTP $($withKey.Status)"
    if (-not $expected) { Write-Host "Resposta da API: $($withKey.Content)" -ForegroundColor Yellow }
} else {
    Write-Host 'AVISO: WEB_API_KEY não definida; teste com chave pulado.' -ForegroundColor Yellow
}

if ($failures -gt 0) { Write-Host "`n$failures falha(s)." -ForegroundColor Red; exit 1 }
Write-Host "`nPublicação conferida." -ForegroundColor Green
