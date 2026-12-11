# Pré-checagem antes de publicar: árvore limpa, commits enviados, build, testes e variáveis.
# Uso: .\preflight.ps1 [-EnvFile <caminho>] [-SkipTests]
param(
    [string]$EnvFile = (Join-Path $PSScriptRoot '..\.env.portainer'),
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
$serviceRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
# O .git interno de motorista-service está vazio: o repositório real é o da pasta-mãe.
$repoRoot = (git -C (Split-Path -Parent $serviceRoot) rev-parse --show-toplevel).Trim()
$requiredKeys = @('BUBBLE_APP_URL', 'BUBBLE_API_TOKEN', 'BUBBLE_HASH_SUFFIX', 'AUTH_SIGNING_KEY', 'WEB_API_KEY', 'TUNNEL_TOKEN')
$secretKeys = @('AUTH_SIGNING_KEY', 'WEB_API_KEY')
$minSecretLength = 32
$failures = @()

function Add-Failure([string]$message) {
    $script:failures += $message
    Write-Host "FALHA: $message" -ForegroundColor Red
}

function Write-Ok([string]$message) {
    Write-Host "OK: $message" -ForegroundColor Green
}

function Test-GitState {
    git -C $repoRoot fetch --quiet origin
    if ($LASTEXITCODE -ne 0) { Add-Failure 'git fetch falhou (sem acesso ao GitHub?)'; return }
    $dirty = git -C $repoRoot status --porcelain -- motorista-service
    if ($dirty) { Add-Failure "motorista-service tem alterações não commitadas:`n$dirty" } else { Write-Ok 'motorista-service sem alterações pendentes' }
    git -C $repoRoot rev-parse --verify -q '@{u}' | Out-Null
    if ($LASTEXITCODE -ne 0) { Add-Failure 'a branch atual não tem upstream no GitHub'; return }
    $unpushed = [int](git -C $repoRoot rev-list --count '@{u}..HEAD')
    if ($unpushed -gt 0) { Add-Failure "$unpushed commit(s) local(is) ainda não enviado(s)" } else { Write-Ok 'todos os commits estão no GitHub' }
    $branch = (git -C $repoRoot rev-parse --abbrev-ref HEAD).Trim()
    Write-Host "Referência para o Portainer: refs/heads/$branch"
}

function Test-Build {
    $solution = Join-Path $serviceRoot 'MotoristaService.slnx'
    dotnet build $solution --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { Add-Failure 'build falhou'; return }
    Write-Ok 'build sem erros'
    if ($SkipTests) { return }
    dotnet test $solution --no-build --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { Add-Failure 'testes falharam' } else { Write-Ok 'testes passaram' }
}

function Read-EnvFile([string]$path) {
    $values = @{}
    foreach ($line in Get-Content -LiteralPath $path) {
        if ($line -match '^\s*([A-Z_][A-Z0-9_]*)\s*=\s*(.*?)\s*$') {
            $values[$Matches[1]] = $Matches[2].Trim("'", '"')
        }
    }
    return $values
}

function Test-EnvFile {
    if (-not (Test-Path -LiteralPath $EnvFile)) { Add-Failure "arquivo de variáveis não encontrado: $EnvFile"; return }
    $ignored = git -C $repoRoot check-ignore -- (Resolve-Path -LiteralPath $EnvFile).Path
    if (-not $ignored) { Add-Failure 'o arquivo de variáveis não está no .gitignore' } else { Write-Ok 'arquivo de variáveis está fora do Git' }
    $values = Read-EnvFile $EnvFile
    foreach ($key in $requiredKeys) {
        if (-not $values.ContainsKey($key) -or [string]::IsNullOrWhiteSpace($values[$key])) { Add-Failure "variável vazia ou ausente: $key" }
    }
    foreach ($key in $secretKeys) {
        if ($values.ContainsKey($key) -and $values[$key].Length -lt $minSecretLength) {
            Add-Failure "$key precisa de pelo menos $minSecretLength caracteres (valor não exibido)"
        }
    }
    if ($values['BUBBLE_USE_LIVE'] -eq 'true') { Write-Host 'AVISO: BUBBLE_USE_LIVE=true grava na base real (live).' -ForegroundColor Yellow }
}

Test-GitState
Test-Build
Test-EnvFile

if ($failures.Count -gt 0) {
    Write-Host "`n$($failures.Count) falha(s). Não publique ainda." -ForegroundColor Red
    exit 1
}
Write-Host "`nTudo certo. Pode publicar." -ForegroundColor Green
