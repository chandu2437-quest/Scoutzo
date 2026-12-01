// Scoutzo on Azure (Central India by default).
//
//   Web (Next.js, public HTTPS) ──► API (.NET, internal only) ──► Azure SQL (serverless)
//
// Secrets live in Key Vault; the apps read them through a user-assigned managed identity, which also pulls images
// from the registry. Deployed by scripts/azure/provision.sh in two passes: first the core (deployApps = false),
// then, once the images and secrets exist, the container apps (deployApps = true).

targetScope = 'resourceGroup'

@description('Short prefix for resource names.')
param prefix string = 'quest'

param location string = resourceGroup().location

@description('Second pass: create the container apps (needs images in the registry and secrets in Key Vault).')
param deployApps bool = false

param apiImage string = ''
param webImage string = ''

@description('Which settings the apps load (config/appsettings.{name}.json): Production, or Staging for UAT.')
@allowed(['Production', 'Staging'])
param appEnvironment string = 'Production'

@description('The web app\'s public address, used for links in emails.')
param publicUrl string = 'https://scoutzo.app'

@description('SQL administrator login (the password comes from the provisioning script and is stored only in Key Vault).')
param sqlAdminLogin string = 'questadmin'

@secure()
param sqlAdminPassword string

@description('Use the Azure SQL Database free offer (a monthly free allowance; pauses when used up).')
param useFreeOffer bool = true

var suffix = uniqueString(resourceGroup().id)
var names = {
  logs: '${prefix}-logs'
  identity: '${prefix}-apps-id'
  registry: toLower('${prefix}acr${suffix}')
  vault: toLower('${prefix}-kv-${take(suffix, 8)}')
  sqlServer: toLower('${prefix}-sql-${suffix}')
  database: '${prefix}db'
  environment: '${prefix}-env'
  api: '${prefix}-api'
  web: '${prefix}-web'
}

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: names.logs
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    // Stays inside the 5 GB a month that is free; a log storm stops at the cap instead of billing (Nov 2026: 16 GB in three days).
    workspaceCapping: { dailyQuotaGb: json('0.2') }
  }
}

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: names.identity
  location: location
}

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: names.registry
  location: location
  sku: { name: 'Basic' }
  properties: { adminUserEnabled: false }
}

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: names.vault
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
  }
}

// Built-in role ids.
var acrPullRole = '7f951dda-4ed3-4680-a7ca-43fe172d538d'
var keyVaultSecretsUserRole = '4633458b-17de-408a-b874-0445c86b69e6'

resource identityCanPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, identity.id, acrPullRole)
  scope: registry
  properties: {
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRole)
  }
}

resource identityCanReadSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(vault.id, identity.id, keyVaultSecretsUserRole)
  scope: vault
  properties: {
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRole)
  }
}

resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: names.sqlServer
  location: location
  properties: {
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

// Lets Azure services (the Container Apps) reach the server. Not open to the internet.
resource sqlAllowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource database 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: names.database
  location: location
  sku: {
    name: 'GP_S_Gen5'
    tier: 'GeneralPurpose'
    family: 'Gen5'
    capacity: 2
  }
  properties: {
    autoPauseDelay: 15 // the shortest allowed: every idle quarter-hour is unbilled
    minCapacity: json('0.5')
    maxSizeBytes: 34359738368 // 32 GB
    useFreeLimit: useFreeOffer
    freeLimitExhaustionBehavior: useFreeOffer ? 'AutoPause' : null
    requestedBackupStorageRedundancy: 'Local'
  }
}

resource appsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: names.environment
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
  }
}

// Key Vault secret references (the provisioning script stores the values).
var secretNames = ['sql-connection-string', 'tmdb-token', 'google-places-key', 'admin-api-key', 'zeptomail-api-key', 'here-api-key', 'weatherapi-api-key', 'movieglu-client', 'movieglu-us-api-key', 'movieglu-us-authorization']
var appSecrets = [
  for s in secretNames: {
    name: s
    keyVaultUrl: 'https://${names.vault}${environment().suffixes.keyvaultDns}/secrets/${s}'
    identity: identity.id
  }
]

resource api 'Microsoft.App/containerApps@2024-03-01' = if (deployApps) {
  name: names.api
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${identity.id}': {} }
  }
  properties: {
    managedEnvironmentId: appsEnvironment.id
    configuration: {
      // Internal only: reachable from the web app (http://quest-api), never from the internet.
      ingress: {
        external: false
        targetPort: 8080
        allowInsecure: true
      }
      registries: [{ server: registry.properties.loginServer, identity: identity.id }]
      secrets: appSecrets
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          resources: { cpu: json('0.5'), memory: '1Gi' }
          env: [
            { name: 'ConnectionStrings__Scoutzo', secretRef: 'sql-connection-string' }
            { name: 'Tmdb__ReadAccessToken', secretRef: 'tmdb-token' }
            { name: 'GooglePlaces__ApiKey', secretRef: 'google-places-key' }
            { name: 'Admin__ApiKey', secretRef: 'admin-api-key' }
            { name: 'ZeptoMail__ApiKey', secretRef: 'zeptomail-api-key' }
            // Travel times (HERE) and weather (WeatherAPI.com) for composed plans and home's weather line.
            { name: 'Here__ApiKey', secretRef: 'here-api-key' }
            { name: 'WeatherApi__ApiKey', secretRef: 'weatherapi-api-key' }
            // Showtimes and booking links (MovieGlu, US territory; quota-limited evaluation key until a paid plan).
            { name: 'MovieGlu__Client', secretRef: 'movieglu-client' }
            { name: 'MovieGlu__Territories__US__ApiKey', secretRef: 'movieglu-us-api-key' }
            { name: 'MovieGlu__Territories__US__Authorization', secretRef: 'movieglu-us-authorization' }
            // Links in account emails point here.
            { name: 'App__PublicUrl', value: publicUrl }
            // Other settings (flags, providers' countries, migrations on startup) come from config/ and the host's appsettings.
            { name: 'ASPNETCORE_ENVIRONMENT', value: appEnvironment }
          ]
          probes: [
            {
              type: 'Liveness'
              httpGet: { path: '/health', port: 8080 }
              initialDelaySeconds: 10
              periodSeconds: 30
            }
          ]
        }
      ]
      scale: { minReplicas: 0, maxReplicas: 2 }
    }
  }
  dependsOn: [identityCanPull, identityCanReadSecrets]
}

resource web 'Microsoft.App/containerApps@2024-03-01' = if (deployApps) {
  name: names.web
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${identity.id}': {} }
  }
  properties: {
    managedEnvironmentId: appsEnvironment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 3000
        allowInsecure: false
      }
      registries: [{ server: registry.properties.loginServer, identity: identity.id }]
    }
    template: {
      containers: [
        {
          name: 'web'
          image: webImage
          resources: { cpu: json('0.5'), memory: '1Gi' }
          env: [{ name: 'SCOUTZO_API_URL', value: 'http://${names.api}' }]
        }
      ]
      scale: { minReplicas: 0, maxReplicas: 3 }
    }
  }
  dependsOn: [api, identityCanPull]
}

output registryName string = registry.name
output registryLoginServer string = registry.properties.loginServer
output vaultName string = vault.name
output sqlServerName string = sqlServer.name
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output databaseName string = database.name
output apiName string = names.api
output webName string = names.web
output webUrl string = deployApps ? 'https://${web!.properties.configuration.ingress.fqdn}' : ''
