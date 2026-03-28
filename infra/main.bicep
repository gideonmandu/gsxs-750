targetScope = 'resourceGroup'

@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('Environment name used for resource naming.')
param environmentName string

@description('Principal ID of the current user for local development RBAC (optional).')
param principalId string = ''

@description('Tags to apply to all resources.')
param tags object = {}

var resourceToken = uniqueString(resourceGroup().id)
var prefix = 'bikedocs-${environmentName}'

// ──────────────────────────────────────────────
// User-Assigned Managed Identity
// ──────────────────────────────────────────────
module identity 'modules/identity.bicep' = {
  name: 'identity-deployment'
  params: {
    location: location
    identityName: '${prefix}-id-${resourceToken}'
    tags: tags
  }
}

// ──────────────────────────────────────────────
// Monitoring (Log Analytics + Application Insights)
// ──────────────────────────────────────────────
module monitoring 'modules/monitoring.bicep' = {
  name: 'monitoring-deployment'
  params: {
    location: location
    logAnalyticsName: '${prefix}-law-${resourceToken}'
    appInsightsName: '${prefix}-appi-${resourceToken}'
    tags: tags
  }
}

// ──────────────────────────────────────────────
// Storage Account
// ──────────────────────────────────────────────
module storage 'modules/storage.bicep' = {
  name: 'storage-deployment'
  params: {
    location: location
    storageAccountName: take('bikedocs${resourceToken}', 24)
    identityPrincipalId: identity.outputs.identityPrincipalId
    tags: tags
  }
}

// ──────────────────────────────────────────────
// Azure AI Search
// ──────────────────────────────────────────────
module search 'modules/search.bicep' = {
  name: 'search-deployment'
  params: {
    location: location
    searchServiceName: '${prefix}-srch-${resourceToken}'
    identityPrincipalId: identity.outputs.identityPrincipalId
    tags: tags
  }
}

// ──────────────────────────────────────────────
// Azure OpenAI
// ──────────────────────────────────────────────
module openai 'modules/openai.bicep' = {
  name: 'openai-deployment'
  params: {
    location: location
    openaiAccountName: '${prefix}-oai-${resourceToken}'
    identityPrincipalId: identity.outputs.identityPrincipalId
    tags: tags
  }
}

// ──────────────────────────────────────────────
// Document Intelligence
// ──────────────────────────────────────────────
module docIntelligence 'modules/docIntelligence.bicep' = {
  name: 'docintelligence-deployment'
  params: {
    location: location
    docIntelligenceName: '${prefix}-di-${resourceToken}'
    identityPrincipalId: identity.outputs.identityPrincipalId
    tags: tags
  }
}

// ──────────────────────────────────────────────
// App Service (API)
// ──────────────────────────────────────────────
module app 'modules/app.bicep' = {
  name: 'app-deployment'
  params: {
    location: location
    appServicePlanName: '${prefix}-plan-${resourceToken}'
    webAppName: '${prefix}-app-${resourceToken}'
    identityId: identity.outputs.identityId
    identityClientId: identity.outputs.identityClientId
    searchServiceEndpoint: search.outputs.searchServiceEndpoint
    openaiEndpoint: openai.outputs.openaiEndpoint
    gpt4oDeploymentName: openai.outputs.gpt4oDeploymentName
    embeddingDeploymentName: openai.outputs.embeddingDeploymentName
    docIntelligenceEndpoint: docIntelligence.outputs.docIntelligenceEndpoint
    blobEndpoint: storage.outputs.blobEndpoint
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    tags: tags
  }
}

// ──────────────────────────────────────────────
// Outputs
// ──────────────────────────────────────────────
@description('The hostname of the deployed web app.')
output webAppHostname string = app.outputs.webAppHostname

@description('The name of the web app.')
output webAppName string = app.outputs.webAppName

@description('The endpoint of the AI Search service.')
output searchServiceEndpoint string = search.outputs.searchServiceEndpoint

@description('The endpoint of the Azure OpenAI account.')
output openaiEndpoint string = openai.outputs.openaiEndpoint

@description('The endpoint of the Document Intelligence account.')
output docIntelligenceEndpoint string = docIntelligence.outputs.docIntelligenceEndpoint

@description('The blob endpoint of the storage account.')
output blobEndpoint string = storage.outputs.blobEndpoint

@description('The Application Insights connection string.')
output appInsightsConnectionString string = monitoring.outputs.appInsightsConnectionString
