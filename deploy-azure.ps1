# Azure Service Bus Event System - Quick Start Deployment Script

param(
    [Parameter(Mandatory=$false)]
    [string]$SubscriptionId,
    
    [Parameter(Mandatory=$false)]
    [string]$ResourceGroupName = "rg-eventsystem-dev",
    
    [Parameter(Mandatory=$false)]
    [string]$Location = "eastus",
    
    [Parameter(Mandatory=$false)]
    [string]$Environment = "dev"
)

Write-Host "?? Azure Service Bus Event System Deployment" -ForegroundColor Cyan
Write-Host "=============================================" -ForegroundColor Cyan
Write-Host ""

# Check if Azure CLI is installed
Write-Host "?? Checking prerequisites..." -ForegroundColor Yellow
try {
    az --version | Out-Null
    Write-Host "? Azure CLI is installed" -ForegroundColor Green
} catch {
    Write-Host "? Azure CLI is not installed. Please install it from https://aka.ms/InstallAzureCLI" -ForegroundColor Red
    exit 1
}

# Login to Azure
Write-Host ""
Write-Host "?? Logging in to Azure..." -ForegroundColor Yellow
az login

# Set subscription if provided
if ($SubscriptionId) {
    Write-Host "?? Setting subscription to $SubscriptionId..." -ForegroundColor Yellow
    az account set --subscription $SubscriptionId
}

$currentSub = az account show --query name -o tsv
Write-Host "? Using subscription: $currentSub" -ForegroundColor Green

# Create resource group
Write-Host ""
Write-Host "?? Creating resource group $ResourceGroupName..." -ForegroundColor Yellow
az group create --name $ResourceGroupName --location $Location | Out-Null
Write-Host "? Resource group created" -ForegroundColor Green

# Deploy Bicep template
Write-Host ""
Write-Host "???  Deploying Azure infrastructure..." -ForegroundColor Yellow
Write-Host "   This may take 3-5 minutes..." -ForegroundColor Gray

$deployment = az deployment group create `
    --resource-group $ResourceGroupName `
    --template-file infrastructure/main.bicep `
    --parameters environmentName=$Environment location=$Location `
    --query properties.outputs `
    -o json | ConvertFrom-Json

if ($LASTEXITCODE -eq 0) {
    Write-Host "? Infrastructure deployed successfully" -ForegroundColor Green
} else {
    Write-Host "? Deployment failed" -ForegroundColor Red
    exit 1
}

# Extract outputs
$serviceBusConnectionString = $deployment.serviceBusConnectionString.value
$functionAppName = $deployment.functionAppName.value
$serviceBusNamespace = $deployment.serviceBusNamespaceName.value

Write-Host ""
Write-Host "?? Deployment Summary" -ForegroundColor Cyan
Write-Host "=====================" -ForegroundColor Cyan
Write-Host "Service Bus Namespace: $serviceBusNamespace" -ForegroundColor White
Write-Host "Function App: $functionAppName" -ForegroundColor White
Write-Host ""

# Update local configuration files
Write-Host "??  Updating configuration files..." -ForegroundColor Yellow

# Update Products.API appsettings.json
$productsAppSettings = Get-Content "Products.API/appsettings.json" -Raw | ConvertFrom-Json
$productsAppSettings.AzureServiceBus.ConnectionString = $serviceBusConnectionString
$productsAppSettings.UseAzureServiceBus = $true
$productsAppSettings | ConvertTo-Json -Depth 10 | Set-Content "Products.API/appsettings.json"
Write-Host "? Updated Products.API/appsettings.json" -ForegroundColor Green

# Update Orders.API appsettings.json (if exists)
if (Test-Path "Orders.API/appsettings.json") {
    $ordersAppSettings = Get-Content "Orders.API/appsettings.json" -Raw | ConvertFrom-Json
    $ordersAppSettings.AzureServiceBus.ConnectionString = $serviceBusConnectionString
    $ordersAppSettings.UseAzureServiceBus = $true
    $ordersAppSettings | ConvertTo-Json -Depth 10 | Set-Content "Orders.API/appsettings.json"
    Write-Host "? Updated Orders.API/appsettings.json" -ForegroundColor Green
}

# Update Function local.settings.json
if (Test-Path "EventHandlers.Functions/local.settings.json") {
    $funcSettings = Get-Content "EventHandlers.Functions/local.settings.json" -Raw | ConvertFrom-Json
    $funcSettings.Values.ServiceBusConnection = $serviceBusConnectionString
    $funcSettings | ConvertTo-Json -Depth 10 | Set-Content "EventHandlers.Functions/local.settings.json"
    Write-Host "? Updated EventHandlers.Functions/local.settings.json" -ForegroundColor Green
}

Write-Host ""
Write-Host "?? Next Steps" -ForegroundColor Cyan
Write-Host "=============" -ForegroundColor Cyan
Write-Host ""
Write-Host "1. Build and deploy Azure Functions:" -ForegroundColor White
Write-Host "   cd EventHandlers.Functions" -ForegroundColor Gray
Write-Host "   func azure functionapp publish $functionAppName" -ForegroundColor Gray
Write-Host ""
Write-Host "2. Run Products.API locally:" -ForegroundColor White
Write-Host "   cd Products.API" -ForegroundColor Gray
Write-Host "   dotnet run" -ForegroundColor Gray
Write-Host ""
Write-Host "3. Test by creating a product:" -ForegroundColor White
Write-Host "   curl -X POST http://localhost:5001/api/products \" -ForegroundColor Gray
Write-Host "     -H 'Content-Type: application/json' \" -ForegroundColor Gray
Write-Host "     -d '{\"name\":\"Test\",\"price\":29.99,\"stock\":100}'" -ForegroundColor Gray
Write-Host ""
Write-Host "4. Monitor Functions in Azure Portal:" -ForegroundColor White
Write-Host "   https://portal.azure.com/#@/resource/subscriptions/.../resourceGroups/$ResourceGroupName/providers/Microsoft.Web/sites/$functionAppName" -ForegroundColor Gray
Write-Host ""
Write-Host "? Deployment completed successfully!" -ForegroundColor Green
Write-Host ""

# Save connection details to file
$connectionInfo = @{
    ResourceGroup = $ResourceGroupName
    ServiceBusNamespace = $serviceBusNamespace
    ServiceBusConnectionString = $serviceBusConnectionString
    FunctionAppName = $functionAppName
    DeployedAt = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
} | ConvertTo-Json

$connectionInfo | Set-Content ".azure-deployment.json"
Write-Host "?? Connection details saved to .azure-deployment.json" -ForegroundColor Green
