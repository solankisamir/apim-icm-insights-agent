# APIM IcM Insights Agent

An AI-powered agent built on Microsoft Foundry that provides intelligent insights into Azure API Management incidents by querying Kusto databases.

## 🚀 Try It Out

**The Foundry agent is available for tryout at: [https://aka.ms/apim-icm-insights-agent](https://aka.ms/apim-icm-insights-agent)**

## Overview

This repository contains:
- **Azure Functions** - Backend functions that provide Kusto query capabilities
- **Foundry Deployment Scripts** - Python scripts to create and manage the agent in Microsoft Foundry

## Functions

| Function | Method | Description |
|----------|--------|-------------|
| `ExecuteQuery` | POST | Execute a KQL query |
| `ListTables` | GET/POST | List tables in a database |
| `GetTableSchema` | GET/POST | Get schema for a table |
| `SampleTableData` | GET/POST | Get sample rows from a table |

## Prerequisites

1. .NET 8 SDK
2. Azure Functions Core Tools v4
3. Azure CLI (for deployment)

## Local Development

```bash
# Restore packages
dotnet restore

# Run locally
func start
```

## Agent Management (.NET)

This project includes a .NET CLI for managing the APIM Kusto Agent in Azure AI Foundry.

### Create/Update the Agent

```bash
# Create or update the agent (deletes existing agent with same name)
dotnet run -- agent create

# Create without deleting existing agent
dotnet run -- agent create --keep-existing
```

### List Agents

```bash
dotnet run -- agent list
```

### Delete an Agent

```bash
dotnet run -- agent delete <agent-id>
```

### Environment Variables

| Variable | Description | Default |
|----------|-------------|---------|
| `PROJECT_ENDPOINT` | Azure AI Foundry project endpoint | `https://apim-icm-insights-resource.services.ai.azure.com/api/projects/apim-icm-insights` |
| `KUSTO_FUNCTIONS_URL` | URL of deployed Azure Functions | (your function app URL) |
| `KUSTO_FUNCTIONS_KEY` | Function key for authentication | (optional) |

### Authentication

The agent manager uses `DefaultAzureCredential`, which supports:
- Azure CLI (`az login`)
- Visual Studio / VS Code credentials
- Managed Identity (when deployed)

## Deployment

### 1. Create Azure Function App with Managed Identity

```bash
# Variables
RESOURCE_GROUP="your-resource-group"
FUNCTION_APP_NAME="apim-kusto-tools"
LOCATION="westus2"
STORAGE_ACCOUNT="apimkustotoolsstorage"

# Create storage account
az storage account create \
    --name $STORAGE_ACCOUNT \
    --resource-group $RESOURCE_GROUP \
    --location $LOCATION \
    --sku Standard_LRS

# Create Function App with system-assigned managed identity
az functionapp create \
    --name $FUNCTION_APP_NAME \
    --resource-group $RESOURCE_GROUP \
    --consumption-plan-location $LOCATION \
    --runtime dotnet-isolated \
    --runtime-version 8 \
    --functions-version 4 \
    --storage-account $STORAGE_ACCOUNT \
    --assign-identity '[system]'

# Get the managed identity principal ID
az functionapp identity show \
    --name $FUNCTION_APP_NAME \
    --resource-group $RESOURCE_GROUP \
    --query principalId -o tsv
```

### 2. Grant Kusto Access to Managed Identity

Run these commands in Kusto Explorer or Azure Data Explorer web UI:

```kql
// For APIMProd database on apim.kusto.windows.net
.add database APIMProd viewers ('aadapp=<managed-identity-object-id>;<tenant-id>') 'APIM Kusto Agent Function'

// For APIMTest database on apimtest.westus2.kusto.windows.net  
.add database APIMTest viewers ('aadapp=<managed-identity-object-id>;<tenant-id>') 'APIM Kusto Agent Function'
```

### 3. Deploy the Functions

```bash
# Build and publish
dotnet publish -c Release

# Deploy to Azure
func azure functionapp publish $FUNCTION_APP_NAME
```

## API Usage

### ExecuteQuery

```bash
POST /api/ExecuteQuery
Content-Type: application/json

{
    "query": "All(\"Orchestration\") | where PreciseTimeStamp > ago(1h) | take 10",
    "database": "APIMProd"
}
```

### ListTables

```bash
GET /api/ListTables?database=APIMProd
```

### GetTableSchema

```bash
GET /api/GetTableSchema?table=Orchestration&database=APIMProd
```

### SampleTableData

```bash
GET /api/SampleTableData?table=Orchestration&database=APIMProd&size=10
```

## Microsoft Foundry Integration

After deployment, these functions can be connected as tools to the APIM Kusto Agent in Microsoft Foundry.

**Agent ID**: `asst_graGq8gIWK6kGXi93QpAkG8L`
**Project Endpoint**: `https://apim-ai-incident-insights.services.ai.azure.com/api/projects/icm-insights`

## Security Notes

- Functions use `AuthorizationLevel.Function` - requires function key for access
- Kusto authentication uses Managed Identity via `DefaultAzureCredential`
- No secrets stored in code - all authentication is identity-based

## Contributing

This project welcomes contributions and suggestions. Please open an issue or submit a pull request.

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.
