// The reminder Worker on Azure: an hourly Container Apps Job running src/Host/Scoutzo.Worker (--once), and the storage
// account for its wake-up note, so an hourly run that has nothing to send never wakes the (auto-pausing) database.
//
// Added to an existing deployment by scripts/azure/add-worker.sh (main.bicep must have been deployed first): it refers
// to main.bicep's identity, registry, Key Vault and Container Apps environment by name.

targetScope = 'resourceGroup'

param prefix string = 'quest'

param location string = resourceGroup().location

@description('The Worker image, e.g. questacr….azurecr.io/worker:<sha>.')
param workerImage string

@description('Which settings the Worker loads (config/appsettings.{name}.json): Production, or Staging for UAT.')
@allowed(['Production', 'Staging'])
param appEnvironment string = 'Production'

@description('The web app\'s public address, for the link in reminder emails.')
param publicUrl string = 'https://scoutzo.app'

@description('When the Worker runs (cron, UTC). Hourly: reminders go out up to an hour early (Reminders:SendAheadMinutes).')
param schedule string = '0 * * * *'

var suffix = uniqueString(resourceGroup().id)
var names = {
  identity: '${prefix}-apps-id'
  registry: toLower('${prefix}acr${suffix}')
  vault: toLower('${prefix}-kv-${take(suffix, 8)}')
  environment: '${prefix}-env'
  storage: toLower('${prefix}st${take(suffix, 13)}')
  worker: '${prefix}-worker'
}

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: names.identity
}

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' existing = {
  name: names.registry
}

resource appsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' existing = {
  name: names.environment
}

// One tiny JSON blob; Microsoft Entra sign-in only (no account keys, nothing public).
resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: names.storage
  location: location
  sku: { name: 'Standard_LRS' }
  kind: 'StorageV2'
  properties: {
    accessTier: 'Hot'
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
  }
}

resource blobs 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource workerContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobs
  name: 'worker'
  properties: { publicAccess: 'None' }
}

// Storage Blob Data Contributor for the apps' identity (the API nudges the note, the Worker reads and writes it).
var blobDataContributorRole = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'

resource identityCanUseBlobs 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storage.id, identity.id, blobDataContributorRole)
  scope: storage
  properties: {
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', blobDataContributorRole)
  }
}

var wakeupBlobUri = '${storage.properties.primaryEndpoints.blob}worker/reminders.json'
// Where the API keeps its durable cache (public lists, the "this build is migrated" notes): small JSON blobs.
var cacheBlobPrefixUri = '${storage.properties.primaryEndpoints.blob}worker/cache'

// Only what the Worker needs: the database, the email provider, Google Places (reminders re-check each stop's hours)
// and WeatherAPI.com (reminders carry the forecast for the plan's hours).
var workerSecrets = [
  for s in ['sql-connection-string', 'zeptomail-api-key', 'google-places-key', 'weatherapi-api-key']: {
    name: s
    keyVaultUrl: 'https://${names.vault}${environment().suffixes.keyvaultDns}/secrets/${s}'
    identity: identity.id
  }
]

resource worker 'Microsoft.App/jobs@2024-03-01' = {
  name: names.worker
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${identity.id}': {} }
  }
  properties: {
    environmentId: appsEnvironment.id
    configuration: {
      triggerType: 'Schedule'
      scheduleTriggerConfig: {
        cronExpression: schedule
        parallelism: 1
        replicaCompletionCount: 1
      }
      // A run takes seconds; the next hour's run picks up anything left (deliveries are idempotent).
      replicaTimeout: 600
      replicaRetryLimit: 0
      registries: [{ server: registry.properties.loginServer, identity: identity.id }]
      secrets: workerSecrets
    }
    template: {
      containers: [
        {
          name: 'worker'
          image: workerImage
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [
            { name: 'ConnectionStrings__Scoutzo', secretRef: 'sql-connection-string' }
            { name: 'ZeptoMail__ApiKey', secretRef: 'zeptomail-api-key' }
            { name: 'GooglePlaces__ApiKey', secretRef: 'google-places-key' }
            { name: 'WeatherApi__ApiKey', secretRef: 'weatherapi-api-key' }
            { name: 'App__PublicUrl', value: publicUrl }
            { name: 'DOTNET_ENVIRONMENT', value: appEnvironment }
            { name: 'Reminders__WakeupBlobUri', value: wakeupBlobUri }
            // Which managed identity DefaultAzureCredential uses (the apps' user-assigned one).
            { name: 'AZURE_CLIENT_ID', value: identity.properties.clientId }
          ]
        }
      ]
    }
  }
  dependsOn: [identityCanUseBlobs, workerContainer]
}

output workerName string = worker.name
output wakeupBlobUri string = wakeupBlobUri
output cacheBlobPrefixUri string = cacheBlobPrefixUri
output identityClientId string = identity.properties.clientId
