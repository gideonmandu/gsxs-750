@description('Location for the Document Intelligence account.')
param location string

@description('Name of the Document Intelligence account.')
param docIntelligenceName string

@description('Principal ID of the managed identity for RBAC.')
param identityPrincipalId string

@description('Tags to apply to the resource.')
param tags object = {}

resource docIntelligence 'Microsoft.CognitiveServices/accounts@2024-04-01-preview' = {
  name: docIntelligenceName
  location: location
  tags: tags
  kind: 'FormRecognizer'
  sku: {
    name: 'S0'
  }
  properties: {
    customSubDomainName: docIntelligenceName
    publicNetworkAccess: 'Enabled'
  }
}

// Cognitive Services User role assignment
resource cognitiveServicesUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(docIntelligence.id, identityPrincipalId, 'a97b65f3-24c7-4388-baec-2e87135dc908')
  scope: docIntelligence
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', 'a97b65f3-24c7-4388-baec-2e87135dc908')
    principalId: identityPrincipalId
    principalType: 'ServicePrincipal'
  }
}

@description('The name of the Document Intelligence account.')
output docIntelligenceName string = docIntelligence.name

@description('The endpoint of the Document Intelligence account.')
output docIntelligenceEndpoint string = docIntelligence.properties.endpoint
