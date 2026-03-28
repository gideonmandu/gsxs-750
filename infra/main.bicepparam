using './main.bicep'

param environmentName = 'dev'

param tags = {
  environment: 'dev'
  project: 'bike-docs-rag'
}
