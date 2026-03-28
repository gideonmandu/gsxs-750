@description('Location for the monitoring resources.')
param location string

@description('Name of the Log Analytics workspace.')
param logAnalyticsName string

@description('Name of the Application Insights component.')
param appInsightsName string

@description('Tags to apply to the resources.')
param tags object = {}

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsName
  location: location
  tags: tags
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: appInsightsName
  location: location
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logAnalytics.id
  }
}

@description('The resource ID of the Log Analytics workspace.')
output logAnalyticsId string = logAnalytics.id

@description('The name of the Log Analytics workspace.')
output logAnalyticsName string = logAnalytics.name

@description('The resource ID of the Application Insights component.')
output appInsightsId string = appInsights.id

@description('The name of the Application Insights component.')
output appInsightsName string = appInsights.name

@description('The connection string for Application Insights.')
output appInsightsConnectionString string = appInsights.properties.ConnectionString

@description('The instrumentation key for Application Insights.')
output appInsightsInstrumentationKey string = appInsights.properties.InstrumentationKey
