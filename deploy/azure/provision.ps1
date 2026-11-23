<#
.SYNOPSIS
  Creates the StokPlus Azure footprint (one resource group) and wires the Azure DevOps project
  (repo, service connections, variable group, pipeline) for azure-pipelines.yml.

.DESCRIPTION
  Cost-conscious defaults: App Service plan B1 (Linux) shared by both web apps, ACR Basic,
  Azure SQL Database free offer (serverless, auto-pauses when the monthly free limit is used).
  Remove everything with deploy/azure/teardown.ps1.

  Prerequisites: `az login`, the azure-devops CLI extension, and a PAT (full access, short expiry)
  in a local file. Secrets are generated here and only written to Azure / the variable group.

.EXAMPLE
  ./deploy/azure/provision.ps1 -Location westeurope -Org https://dev.azure.com/myorg -PatFile $HOME/.stokplus-azp-pat
#>
param(
    [Parameter(Mandatory)] [string] $Location,
    [Parameter(Mandatory)] [string] $Org,
    [Parameter(Mandatory)] [string] $PatFile,
    [string] $Project = 'StokPlus',
    [string] $ResourceGroup = 'stokplus-rg',
    [string] $Suffix = (-join ((97..122) | Get-Random -Count 6 | ForEach-Object { [char]$_ }))
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

function Invoke-Az {
    # Windows PowerShell 5.1 turns redirected native stderr (az warnings) into errors; rely on the exit code.
    $ErrorActionPreference = 'Continue'
    $out = & az @args --only-show-errors
    if ($LASTEXITCODE -ne 0) { throw "az $($args[0..2] -join ' ') failed (exit $LASTEXITCODE)" }
    $out
}

function Test-AzResource {
    $ErrorActionPreference = 'Continue'
    $id = & az @args --query id -o tsv --only-show-errors 2>$null
    [bool]$id
}

function New-Secret([int] $Length) {
    # Alphanumeric only: safe inside connection strings and pipeline app settings.
    $chars = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = [byte[]]::new($Length)
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    -join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] })
}

$pat = (Get-Content $PatFile -Raw).Trim([char]0xFEFF, "`r", "`n", ' ', "`t")
$env:AZURE_DEVOPS_EXT_PAT = $pat

$acr = "stokplusacr$Suffix"
$plan = 'stokplus-plan'
$apiApp = "stokplus-api-$Suffix"
$adminApp = "stokplus-admin-$Suffix"
$sqlServer = "stokplus-sql-$Suffix"
$sqlUser = 'stokplus'
$sqlPassword = 'Sp' + (New-Secret 22) + '9a'
$jwtKey = New-Secret 48

$sub = Invoke-Az account show --query '{id:id,name:name,tenant:tenantId}' -o json | ConvertFrom-Json
Write-Host "Subscription: $($sub.name)  Location: $Location  Suffix: $Suffix"

# ---------- Azure resources ----------
Invoke-Az group create -n $ResourceGroup -l $Location -o none

Write-Host 'Container registry (Basic)...'
if (-not (Test-AzResource acr show -g $ResourceGroup -n $acr)) {
    Invoke-Az acr create -g $ResourceGroup -n $acr --sku Basic --admin-enabled true -o none
}
$acrPassword = Invoke-Az acr credential show -n $acr --query 'passwords[0].value' -o tsv

Write-Host 'App Service plan (B1 Linux) + web apps...'
if (-not (Test-AzResource appservice plan show -g $ResourceGroup -n $plan)) {
    Invoke-Az appservice plan create -g $ResourceGroup -n $plan --is-linux --sku B1 -o none
}
foreach ($app in $apiApp, $adminApp) {
    if (-not (Test-AzResource webapp show -g $ResourceGroup -n $app)) {
        Invoke-Az webapp create -g $ResourceGroup -p $plan -n $app --container-image-name 'nginx:alpine' -o none
    }
    Invoke-Az webapp config appsettings set -g $ResourceGroup -n $app -o none --settings `
        "DOCKER_REGISTRY_SERVER_URL=https://$acr.azurecr.io" `
        "DOCKER_REGISTRY_SERVER_USERNAME=$acr" `
        "DOCKER_REGISTRY_SERVER_PASSWORD=$acrPassword"
}

Write-Host 'Azure SQL (free offer, serverless)...'
if (Test-AzResource sql server show -g $ResourceGroup -n $sqlServer) {
    # Rerun: the password generated above is new, so reset it to keep the variable group in sync.
    Invoke-Az sql server update -g $ResourceGroup -n $sqlServer -p $sqlPassword -o none
} else {
    Invoke-Az sql server create -g $ResourceGroup -n $sqlServer -l $Location -u $sqlUser -p $sqlPassword -o none
}
Invoke-Az sql server firewall-rule create -g $ResourceGroup -s $sqlServer -n AllowAzureServices `
    --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 -o none
$agentIp = (Invoke-RestMethod 'https://api.ipify.org').Trim()
Invoke-Az sql server firewall-rule create -g $ResourceGroup -s $sqlServer -n PipelineAgent `
    --start-ip-address $agentIp --end-ip-address $agentIp -o none
if (-not (Test-AzResource sql db show -g $ResourceGroup -s $sqlServer -n StokPlus)) {
    try {
        Invoke-Az sql db create -g $ResourceGroup -s $sqlServer -n StokPlus -o none `
            --edition GeneralPurpose --compute-model Serverless --family Gen5 --capacity 2 `
            --use-free-limit --free-limit-exhaustion-behavior AutoPause
    } catch {
        Write-Warning 'SQL free offer unavailable on this subscription; falling back to Basic (~0.16 USD/day).'
        Invoke-Az sql db create -g $ResourceGroup -s $sqlServer -n StokPlus --edition Basic -o none
    }
}

# ---------- Azure DevOps ----------
Invoke-Az devops configure --defaults organization=$Org
$existing = (Invoke-Az devops project list --query "value[?name=='$Project'].id" -o tsv)
if (-not $existing) {
    Write-Host "Azure DevOps project '$Project'..."
    Invoke-Az devops project create --name $Project --visibility private -o none
}
Invoke-Az devops configure --defaults organization=$Org project=$Project
$projectId = Invoke-Az devops project show --project $Project --query id -o tsv

function Get-EndpointId([string] $Name) {
    Invoke-Az devops service-endpoint list --query "[?name=='$Name'].id | [0]" -o tsv
}

Write-Host 'Service connection stokplus-azure (service principal scoped to the resource group)...'
if (-not (Get-EndpointId 'stokplus-azure')) {
    $sp = Invoke-Az ad sp create-for-rbac --name "stokplus-pipeline-$Suffix" --role Contributor `
        --scopes "/subscriptions/$($sub.id)/resourceGroups/$ResourceGroup" -o json | ConvertFrom-Json
    $env:AZURE_DEVOPS_EXT_AZURE_RM_SERVICE_PRINCIPAL_KEY = $sp.password
    $armId = Invoke-Az devops service-endpoint azurerm create --name stokplus-azure `
        --azure-rm-service-principal-id $sp.appId --azure-rm-subscription-id $sub.id `
        --azure-rm-subscription-name $sub.name --azure-rm-tenant-id $sp.tenant --query id -o tsv
    Remove-Item Env:AZURE_DEVOPS_EXT_AZURE_RM_SERVICE_PRINCIPAL_KEY
    Invoke-Az devops service-endpoint update --id $armId --enable-for-all true -o none
}

Write-Host 'Service connection stokplus-acr (Docker registry)...'
$oldAcrEndpoint = Get-EndpointId 'stokplus-acr'
if ($oldAcrEndpoint) { Invoke-Az devops service-endpoint delete --id $oldAcrEndpoint --yes -o none }
$endpointFile = New-TemporaryFile
@{
    name = 'stokplus-acr'; type = 'dockerregistry'; url = "https://$acr.azurecr.io"
    authorization = @{ scheme = 'UsernamePassword'; parameters = @{ registry = "https://$acr.azurecr.io"; username = $acr; password = $acrPassword } }
    data = @{ registrytype = 'Others' }; isShared = $false; isReady = $true
    serviceEndpointProjectReferences = @(@{ projectReference = @{ id = $projectId; name = $Project }; name = 'stokplus-acr' })
} | ConvertTo-Json -Depth 6 | Set-Content $endpointFile -Encoding ascii
try {
    $acrId = Invoke-Az devops service-endpoint create --service-endpoint-configuration $endpointFile --query id -o tsv
} finally { Remove-Item $endpointFile }
Invoke-Az devops service-endpoint update --id $acrId --enable-for-all true -o none

Write-Host 'Variable group stokplus-azure...'
$oldGroup = Invoke-Az pipelines variable-group list --group-name stokplus-azure --query '[0].id' -o tsv
if ($oldGroup) { Invoke-Az pipelines variable-group delete --id $oldGroup --yes -o none }
$groupId = Invoke-Az pipelines variable-group create --name stokplus-azure --authorize true --query id -o tsv --variables `
    "ACR_NAME=$acr" "API_APP=$apiApp" "ADMIN_APP=$adminApp" "AZURE_SQL_SERVER=$sqlServer" `
    'JWT_ISSUER=StokPlus' 'JWT_AUDIENCE=StokPlusAdmin' 'ACCESS_TOKEN_MINUTES=30'
Invoke-Az pipelines variable-group variable create --group-id $groupId --name AZURE_SQL_PASSWORD --secret true --value $sqlPassword -o none
Invoke-Az pipelines variable-group variable create --group-id $groupId --name JWT_KEY --secret true --value $jwtKey -o none

Write-Host ''
Write-Host "Done. API:   https://$apiApp.azurewebsites.net"
Write-Host "      Admin: https://$adminApp.azurewebsites.net"
Write-Host "Tear down:   ./deploy/azure/teardown.ps1 -ResourceGroup $ResourceGroup -Suffix $Suffix"
