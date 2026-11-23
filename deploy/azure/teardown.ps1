<#
.SYNOPSIS
  Deletes every billable StokPlus resource (the resource group) and the pipeline's service principal.
  The Azure DevOps project, repo and pipeline history are free and are kept.
#>
param(
    [string] $ResourceGroup = 'stokplus-rg',
    [Parameter(Mandatory)] [string] $Suffix
)

$ErrorActionPreference = 'Stop'

$spId = az ad sp list --display-name "stokplus-pipeline-$Suffix" --query '[0].appId' -o tsv
if ($spId) {
    az ad app delete --id $spId
    Write-Host "Deleted service principal stokplus-pipeline-$Suffix"
}

az group delete -n $ResourceGroup --yes
if ($LASTEXITCODE -ne 0) { throw "Deleting resource group $ResourceGroup failed" }
Write-Host "Deleted resource group $ResourceGroup. Nothing billable remains."
