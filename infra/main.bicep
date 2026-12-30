// Everything the site needs in Azure, described as code. `az deployment group create` compares this file with what
// exists in the resource group and creates or updates resources until they match, so running it again is safe:
// unchanged resources are left alone. infra/deploy.ps1 runs it; docs/production.md explains each piece.
//
// Nothing personal is written here. The organiser's sign-in identity and email address are passed in when it runs.

targetScope = 'resourceGroup'

@description('Base name for the resources. The web app\'s name (and so its address) must be unused across all of Azure.')
@minLength(3)
@maxLength(20)
param name string = 'greenbeltrelay'

@description('Azure region for everything except email (which is global, with its data kept in the UK).')
param location string = resourceGroup().location

@description('App Service plan size. B1 is the smallest paid size (always on, health checks). F1 is free but sleeps when idle, allows 60 CPU minutes a day and few live-update connections.')
@allowed(['F1', 'B1', 'B2'])
param appServiceSku string = 'B1'

@description('Object ID of the person who administers the database and Key Vault (from `az ad signed-in-user show`).')
param adminObjectId string

@description('That person\'s sign-in name, shown as the database administrator.')
param adminLogin string

@description('Email address for the first administrator of the site. Used only while the database has none.')
param bootstrapAdminEmail string

@description('GitHub repository (owner/name) whose deploy workflow may publish the app.')
param githubRepo string = 'allangbarrie/GreenBeltRelay'

@description('How GitHub names this repository in its deploy tokens (deploy.ps1 asks GitHub). Newer repositories use an "immutable" form with ID numbers, such as repo:owner@123/name@456, so a deleted and re-created repository of the same name can\'t deploy.')
param githubSubjectPrefix string = 'repo:${githubRepo}'

@description('Set to true once the Google service-account key is stored in Key Vault (see docs/results-import.md).')
param googleSheetsKeyInVault bool = false

var isFree = appServiceSku == 'F1'
var googleKeySecretName = 'google-sheets-service-account-key'

// ---- Web app ----

resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: '${name}-plan'
  location: location
  kind: 'linux'
  sku: {
    name: appServiceSku
  }
  properties: {
    reserved: true // Linux
  }
}

resource site 'Microsoft.Web/sites@2024-04-01' = {
  name: name
  location: location
  kind: 'app,linux'
  identity: {
    // The app's own Entra identity. The database and Key Vault trust it, so no passwords are stored for them.
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      appCommandLine: 'dotnet GreenBelt.Api.dll'
      webSocketsEnabled: true // live results (SignalR)
      alwaysOn: !isFree
      healthCheckPath: isFree ? null : '/healthz'
      http20Enabled: true
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
    }
  }
}

// Deploys sign in through Entra (GitHub's OIDC token), so the old username/password publishing methods are switched off.
resource scmBasicAuth 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2024-04-01' = {
  parent: site
  name: 'scm'
  properties: {
    allow: false
  }
}

resource ftpBasicAuth 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2024-04-01' = {
  parent: site
  name: 'ftp'
  properties: {
    allow: false
  }
}

// App settings become .NET configuration ("__" stands for ":"). This replaces the whole list each time, so every
// setting lives here; secrets either come straight from the resource that owns them or from Key Vault.
resource appSettings 'Microsoft.Web/sites/config@2024-04-01' = {
  parent: site
  name: 'appsettings'
  properties: union(
    {
      ConnectionStrings__GreenBelt: 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${database.name};Authentication=Active Directory Managed Identity;Encrypt=True;Connect Timeout=60'
      Database__MigrateOnStartup: 'true'
      App__PublicUrl: 'https://${site.properties.defaultHostName}'
      Bootstrap__AdminEmail: bootstrapAdminEmail
      Email__ConnectionString: communication.listKeys().primaryConnectionString
      Email__SenderAddress: 'DoNotReply@${emailDomain.properties.mailFromSenderDomain}'
    },
    // A Key Vault reference: App Service fetches the secret with the app's identity and hands the app its value.
    googleSheetsKeyInVault
      ? { GoogleSheets__ServiceAccountKey: '@Microsoft.KeyVault(VaultName=${vault.name};SecretName=${googleKeySecretName})' }
      : {}
  )
}

// ---- Database ----

resource sqlServer 'Microsoft.Sql/servers@2023-08-01' = {
  name: '${name}-sql'
  location: location
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    // Entra sign-in only: there is no SQL username or password at all.
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: adminLogin
      sid: adminObjectId
      tenantId: tenant().tenantId
      principalType: 'User'
    }
  }
}

// 0.0.0.0 is Azure's convention for "services running in Azure", which is how the web app connects. Sign-in is
// still required; this only lets the connection reach the server.
resource allowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

// The Azure SQL free offer: serverless General Purpose, with a monthly allowance of compute and 32 GB. When the
// allowance runs out the database pauses until the next month rather than charging.
resource database 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: sqlServer
  name: 'greenbelt'
  location: location
  sku: {
    name: 'GP_S_Gen5'
    tier: 'GeneralPurpose'
    family: 'Gen5'
    capacity: 2
  }
  properties: {
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause'
    autoPauseDelay: 60
    minCapacity: json('0.5')
    maxSizeBytes: 34359738368
    requestedBackupStorageRedundancy: 'Local'
  }
}

// ---- Secrets ----

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: '${name}-kv'
  location: location
  properties: {
    tenantId: tenant().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true // access through role assignments (below), like the rest of Azure
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
  }
}

var keyVaultSecretsUser = '4633458b-17de-408a-b874-0445c86b69e6'
var keyVaultSecretsOfficer = 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7'

// The web app may read secrets...
resource siteReadsSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: vault
  name: guid(vault.id, site.id, keyVaultSecretsUser)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUser)
    principalId: site.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// ...and the administrator may store them (the Google key).
resource adminManagesSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: vault
  name: guid(vault.id, adminObjectId, keyVaultSecretsOfficer)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsOfficer)
    principalId: adminObjectId
    principalType: 'User'
  }
}

// ---- Email ----

resource emailService 'Microsoft.Communication/emailServices@2023-04-01' = {
  name: '${name}-email'
  location: 'global'
  properties: {
    dataLocation: 'UK'
  }
}

// An Azure-managed sending domain (xxxx.azurecomm.net): no DNS to set up. Its sending limits are low but ample
// for password resets.
resource emailDomain 'Microsoft.Communication/emailServices/domains@2023-04-01' = {
  parent: emailService
  name: 'AzureManagedDomain'
  location: 'global'
  properties: {
    domainManagement: 'AzureManaged'
    userEngagementTracking: 'Disabled'
  }
}

resource communication 'Microsoft.Communication/communicationServices@2023-04-01' = {
  name: '${name}-acs'
  location: 'global'
  properties: {
    dataLocation: 'UK'
    linkedDomains: [emailDomain.id]
  }
}

// ---- Deploying from GitHub ----

// An identity for the GitHub workflow. It trusts tokens that GitHub issues to this repository's "production"
// environment (OpenID Connect), so no Azure password or key is stored in GitHub.
resource deployIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${name}-github'
  location: location
}

resource githubTrust 'Microsoft.ManagedIdentity/userAssignedIdentities/federatedIdentityCredentials@2023-01-31' = {
  parent: deployIdentity
  name: 'github-production'
  properties: {
    issuer: 'https://token.actions.githubusercontent.com'
    subject: '${githubSubjectPrefix}:environment:production'
    audiences: ['api://AzureADTokenExchange']
  }
}

var websiteContributor = 'de139f84-1756-47ae-9be6-808fbbe84772'

// It can publish to this web app and nothing else.
resource deployerPublishes 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: site
  name: guid(site.id, deployIdentity.id, websiteContributor)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', websiteContributor)
    principalId: deployIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// ---- Outputs (used by deploy.ps1) ----

output siteName string = site.name
output siteUrl string = 'https://${site.properties.defaultHostName}'
output sitePrincipalName string = site.name // the database user is named after the app's identity
output sqlServerName string = sqlServer.name
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output databaseName string = database.name
output keyVaultName string = vault.name
output deployClientId string = deployIdentity.properties.clientId
