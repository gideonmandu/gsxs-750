@description('Location for the AI Search service.')
param location string

@description('Name of the AI Search service.')
param searchServiceName string

@description('Principal ID of the managed identity for RBAC.')
param identityPrincipalId string

@description('Tags to apply to the resource.')
param tags object = {}

resource searchService 'Microsoft.Search/searchServices@2024-03-01-preview' = {
  name: searchServiceName
  location: location
  tags: tags
  sku: {
    name: 'basic'
  }
  properties: {
    replicaCount: 1
    partitionCount: 1
    hostingMode: 'default'
    semanticSearch: 'standard'
    authOptions: {
      aadOrApiKey: {
        aadAuthFailureMode: 'http401WithBearerChallenge'
      }
    }
  }
}

// Search Index Data Contributor role assignment
resource searchIndexDataContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(searchService.id, identityPrincipalId, '8ebe5a00-799e-43f5-93ac-243d3dce84a7')
  scope: searchService
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '8ebe5a00-799e-43f5-93ac-243d3dce84a7')
    principalId: identityPrincipalId
    principalType: 'ServicePrincipal'
  }
}

// Search Service Contributor role assignment
resource searchServiceContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(searchService.id, identityPrincipalId, '7ca78c08-252a-4471-8644-bb5ff32d4ba0')
  scope: searchService
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7ca78c08-252a-4471-8644-bb5ff32d4ba0')
    principalId: identityPrincipalId
    principalType: 'ServicePrincipal'
  }
}

@description('The name of the search service.')
output searchServiceName string = searchService.name

@description('The endpoint of the search service.')
output searchServiceEndpoint string = 'https://${searchService.name}.search.windows.net'
