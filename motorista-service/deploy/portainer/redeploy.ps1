# Dispara o redeploy da stack no Portainer pelo webhook (a URL com token não é exibida).
# Uso: $env:PORTAINER_STACK_WEBHOOK = '<url>'; .\redeploy.ps1
param(
    [string]$WebhookUrl = $env:PORTAINER_STACK_WEBHOOK
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($WebhookUrl)) {
    throw 'Informe -WebhookUrl ou defina PORTAINER_STACK_WEBHOOK.'
}

$response = Invoke-WebRequest -Method Post -Uri $WebhookUrl -UseBasicParsing -TimeoutSec 60
Write-Host "Webhook respondeu HTTP $($response.StatusCode). Acompanhe o pull e os logs da stack no Portainer."
