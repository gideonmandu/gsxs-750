@description('Location for the App Service resources.')
param location string

@description('Name of the App Service Plan.')
param appServicePlanName string

@description('Name of the Web App.')
param webAppName string

@description('Resource ID of the user-assigned managed identity.')
param identityId string

@description('Client ID of the user-assigned managed identity.')
param identityClientId string

@description('Azure AI Search endpoint.')
param searchServiceEndpoint string

@description('Azure OpenAI endpoint.')
param openaiEndpoint string

@description('GPT-4o deployment name.')
param gpt4oDeploymentName string

@description('Embedding deployment name.')
param embeddingDeploymentName string

@description('Document Intelligence endpoint.')
param docIntelligenceEndpoint string

@description('Blob storage endpoint.')
param blobEndpoint string

@description('Application Insights connection string.')
param appInsightsConnectionString string

@description('Tags to apply to the resources.')
param tags object = {}

resource appServicePlan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: appServicePlanName
  location: location
  tags: tags
  sku: {
    name: 'B1'
    tier: 'Basic'
  }
  properties: {
    reserved: true // Linux
  }
}

resource webApp 'Microsoft.Web/sites@2023-12-01' = {
  name: webAppName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    serverFarmId: appServicePlan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|8.0'
      alwaysOn: true
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      appSettings: [
        {
          name: 'AZURE_CLIENT_ID'
          value: identityClientId
        }
        {
          name: 'AzureAISearch__Endpoint'
          value: searchServiceEndpoint
        }
        {
          name: 'AzureAISearch__IndexName'
          value: 'bike-docs-index'
        }
        {
          name: 'AzureOpenAI__Endpoint'
          value: openaiEndpoint
        }
        {
          name: 'AzureOpenAI__ChatDeployment'
          value: gpt4oDeploymentName
        }
        {
          name: 'AzureOpenAI__EmbeddingDeployment'
          value: embeddingDeploymentName
        }
        {
          name: 'AzureDocIntelligence__Endpoint'
          value: docIntelligenceEndpoint
        }
        {
          name: 'AzureStorage__BlobEndpoint'
          value: blobEndpoint
        }
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: appInsightsConnectionString
        }
      ]
    }
  }
}

@description('The default hostname of the web app.')
output webAppHostname string = webApp.properties.defaultHostName

@description('The name of the web app.')
output webAppName string = webApp.name
