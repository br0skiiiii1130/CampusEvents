// CEMS Lesson 10 candidate infrastructure (Lesson 10 listing; runtime default adapted to net10.0).
// Targets ONE existing resource group: Windows Free F1 plan, HTTPS-only Web App (TLS 1.2, FTPS off),
// Azure SQL logical server and a FREE-OFFER serverless database that auto-pauses when the monthly
// allowance is exhausted. Deliberately omits paid monitoring, private endpoints and ANY firewall rule:
// SQL firewall rules (operator client IP + Web App outbound IPs only) are added by a human operator.
// Never remove the useFreeLimit guard to make a deployment pass. Outputs contain no secrets.
param location string = resourceGroup().location
param appName string
param sqlServerName string
param sqlAdminName string
@secure()
param sqlAdminPassword string
param databaseName string = 'cemsdb'
@description('Windows App Service .NET runtime matching the project TargetFramework (net10.0 -> v10.0).')
param windowsRuntime string = 'v10.0'

resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
	name: '${appName}-plan'
	location: location
	sku: {
		name: 'F1'
		tier: 'Free'
	}
	properties: {
		reserved: false
	}
}

resource app 'Microsoft.Web/sites@2023-12-01' = {
	name: appName
	location: location
	properties: {
		serverFarmId: plan.id
		httpsOnly: true
		siteConfig: {
			netFrameworkVersion: windowsRuntime
			minTlsVersion: '1.2'
			ftpsState: 'Disabled'
			alwaysOn: false
		}
	}
}

resource sql 'Microsoft.Sql/servers@2023-08-01' = {
	name: sqlServerName
	location: location
	properties: {
		administratorLogin: sqlAdminName
		administratorLoginPassword: sqlAdminPassword
		minimalTlsVersion: '1.2'
		publicNetworkAccess: 'Enabled'
	}
}

resource db 'Microsoft.Sql/servers/databases@2024-05-01-preview' = {
	parent: sql
	name: databaseName
	location: location
	sku: {
		name: 'GP_S_Gen5'
		tier: 'GeneralPurpose'
		capacity: 2
	}
	properties: {
		useFreeLimit: true
		freeLimitExhaustionBehavior: 'AutoPause'
		minCapacity: json('0.5')
		autoPauseDelay: 60
		maxSizeBytes: 34359738368
		requestedBackupStorageRedundancy: 'Local'
	}
}

output webAppName string = app.name
output sqlHost string = sql.properties.fullyQualifiedDomainName
output databaseNameResult string = db.name
