# Azure Service Bus - Local Development Notes

## Connection String Storage

**IMPORTANT**: Never commit connection strings to source control!

### Local Development Files (Git Ignored)
These files contain sensitive connection strings and should be in `.gitignore`:

```
# Azure connection details
.azure-deployment.json

# Function local settings
EventHandlers.Functions/local.settings.json

# Local appsettings overrides
*.Development.json
appsettings.Local.json
```

### Recommended Approach for Local Development

#### Option 1: User Secrets (Recommended for APIs)
```bash
# Products.API
cd Products.API
dotnet user-secrets init
dotnet user-secrets set "AzureServiceBus:ConnectionString" "YOUR_CONNECTION_STRING"
dotnet user-secrets set "UseAzureServiceBus" "true"
```

Then update Program.cs:
```csharp
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>();
}
```

#### Option 2: Environment Variables
```bash
# Windows (PowerShell)
$env:AzureServiceBus__ConnectionString = "YOUR_CONNECTION_STRING"
$env:UseAzureServiceBus = "true"

# Linux/Mac
export AzureServiceBus__ConnectionString="YOUR_CONNECTION_STRING"
export UseAzureServiceBus="true"
```

#### Option 3: appsettings.Local.json (Gitignored)
Create `appsettings.Local.json`:
```json
{
  "AzureServiceBus": {
    "ConnectionString": "YOUR_CONNECTION_STRING"
  },
  "UseAzureServiceBus": true
}
```

Update Program.cs:
```csharp
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true);
```

### For Azure Functions

Use `local.settings.json` (already gitignored by default):
```json
{
  "IsEncrypted": false,
  "Values": {
    "ServiceBusConnection": "YOUR_CONNECTION_STRING"
  }
}
```

### Team Sharing

Share connection strings securely:
1. **Azure Key Vault** - Store centrally
2. **Team password manager** - 1Password, LastPass
3. **Azure DevOps Library** - For CI/CD
4. **Slack/Teams** - Direct message (delete after)

### Production

Use **Managed Identity** - no connection strings needed!

```bicep
// Function App with Managed Identity
identity: {
  type: 'SystemAssigned'
}

// Function accesses Service Bus without connection string
```

## Getting Connection Strings

### From Azure Portal
1. Go to Service Bus namespace
2. Click "Shared access policies"
3. Click "RootManageSharedAccessKey"
4. Copy "Primary Connection String"

### From Azure CLI
```bash
az servicebus namespace authorization-rule keys list \
  --resource-group rg-eventsystem-dev \
  --namespace-name eventsystem-sb-dev \
  --name RootManageSharedAccessKey \
  --query primaryConnectionString \
  --output tsv
```

### From PowerShell Script
```powershell
# The deploy-azure.ps1 script saves to .azure-deployment.json
$deployment = Get-Content .azure-deployment.json | ConvertFrom-Json
$connectionString = $deployment.ServiceBusConnectionString
```

## Sample .gitignore Entries

Add these to your `.gitignore`:
```gitignore
# Azure local development
.azure-deployment.json
**/local.settings.json

# AppSettings overrides
appsettings.Local.json
appsettings.*.Local.json

# User secrets
**/secrets.json

# Environment files
.env
.env.local
```

## Verification Checklist

Before committing:
- [ ] No connection strings in code
- [ ] No connection strings in appsettings.json
- [ ] `.azure-deployment.json` is gitignored
- [ ] `local.settings.json` is gitignored
- [ ] Team members can get connection strings from Azure Portal

## Rotating Connection Strings

When rotating keys:
1. Generate new key in Azure Portal (Secondary key first)
2. Update local configuration
3. Update CI/CD pipelines
4. Test thoroughly
5. Regenerate primary key
6. Update again
7. Delete old key values from password managers
