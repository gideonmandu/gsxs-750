@description('Location for the managed identity.')
param location string

@description('Name of the user-assigned managed identity.')
param identityName string

@description('Tags to apply to the resource.')
param tags object = {}

resource managedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: identityName
  location: location
  tags: tags
}

@description('The resource ID of the managed identity.')
output identityId string = managedIdentity.id

@description('The principal ID of the managed identity.')
output identityPrincipalId string = managedIdentity.properties.principalId

@description('The client ID of the managed identity.')
output identityClientId string = managedIdentity.properties.clientId

@description('The name of the managed identity.')
output identityName string = managedIdentity.name
