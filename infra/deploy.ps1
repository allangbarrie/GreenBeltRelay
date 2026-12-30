<#
.SYNOPSIS
  Creates or updates the site's Azure resources, gives the web app access to its database, and tells GitHub
  where to deploy. Safe to run again: each step leaves alone what is already right.

.DESCRIPTION
  Needs the Azure CLI (signed in with `az login`) and, for the last step, the GitHub CLI (signed in with
  `gh auth login`). Nothing personal is stored in the repository: the organiser's email address is a parameter,
  and the database administrator is whoever is signed in to the Azure CLI.

  Steps:
    1. Resource group.
    2. Everything in main.bicep (web app, database, Key Vault, email, deploy identity).
    3. A database user for the web app's identity (Bicep can't run SQL, so this connects and runs it).
    4. GitHub: the "production" environment and the variables the deploy workflow reads.

.EXAMPLE
  ./infra/deploy.ps1 -AdminEmail organiser@example.com
.EXAMPLE
  ./infra/deploy.ps1 -AdminEmail organiser@example.com -GoogleSheetsKeyInVault   # after storing the Google key
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $AdminEmail,
    [string] $ResourceGroup = 'rg-greenbeltrelay',
    [string] $Location = 'uksouth',
    [string] $Name = 'greenbeltrelay',
    # F1 is free and fine outside race weekend; scale up for the race (docs/production.md, "Race weekend"). Running
    # this script sets the plan to -Sku, so pass -Sku B1 if you run it while the site is scaled up.
    [ValidateSet('F1', 'B1', 'B2')] [string] $Sku = 'F1',
    [string] $GitHubRepo = 'allangbarrie/GreenBeltRelay',
    [switch] $GoogleSheetsKeyInVault,
    [switch] $SkipGitHub
)

$ErrorActionPreference = 'Stop'

function Invoke-Az {
    # Runs the Azure CLI and stops the script if it fails (PowerShell doesn't do that for programs by itself).
    $out = & az @args
    if ($LASTEXITCODE -ne 0) { throw "az $($args -join ' ') failed (exit $LASTEXITCODE)" }
    $out
}

function Write-Step([string] $text) { Write-Host "`n== $text" -ForegroundColor Cyan }

Write-Step 'Who is signed in'
$account = Invoke-Az account show --query '{subscription:name, subscriptionId:id, tenantId:tenantId}' -o json | ConvertFrom-Json
$me = Invoke-Az ad signed-in-user show --query '{id:id, upn:userPrincipalName}' -o json | ConvertFrom-Json
Write-Host "Subscription: $($account.subscription)"

Write-Step "1. Resource group $ResourceGroup ($Location)"
Invoke-Az group create --name $ResourceGroup --location $Location --tags app=greenbeltrelay -o none

Write-Step '2. Resources from main.bicep (a few minutes the first time)'
# The name GitHub puts in this repository's deploy tokens, which Azure must match exactly. Newer repositories use an
# "immutable" form with ID numbers (repo:owner@123/name@456), so ask GitHub rather than guess.
$subjectPrefix = "repo:$GitHubRepo"
if (-not $SkipGitHub) {
    $prefix = & gh api "repos/$GitHubRepo/actions/oidc/customization/sub" --jq '.sub_claim_prefix // empty'
    if ($LASTEXITCODE -eq 0 -and $prefix) { $subjectPrefix = $prefix.Trim() }
}
Write-Host "GitHub deploy tokens name this repository: $subjectPrefix"
$outputs = Invoke-Az deployment group create `
    --resource-group $ResourceGroup `
    --name "greenbeltrelay-$(Get-Date -Format yyyyMMdd-HHmmss)" `
    --template-file "$PSScriptRoot/main.bicep" `
    --parameters name=$Name appServiceSku=$Sku githubRepo=$GitHubRepo githubSubjectPrefix=$subjectPrefix `
        adminObjectId=$($me.id) adminLogin=$($me.upn) bootstrapAdminEmail=$AdminEmail `
        googleSheetsKeyInVault=$($GoogleSheetsKeyInVault.IsPresent.ToString().ToLower()) `
    --query properties.outputs -o json | ConvertFrom-Json
Write-Host "Site: $($outputs.siteUrl.value)"

Write-Step '3. Database user for the web app'
# This computer needs a firewall opening to reach the database for this one step; it's removed afterwards.
$myIp = (Invoke-RestMethod -Uri 'https://api.ipify.org').Trim()
$ruleName = 'deploy-script-temporary'
Invoke-Az sql server firewall-rule create --resource-group $ResourceGroup --server $outputs.sqlServerName.value `
    --name $ruleName --start-ip-address $myIp --end-ip-address $myIp -o none
try {
    $token = Invoke-Az account get-access-token --resource 'https://database.windows.net/' --query accessToken -o tsv
    $user = $outputs.sitePrincipalName.value
    # The app creates and changes tables (migrations) and reads and writes data; it doesn't manage other users.
    $sql = @"
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$user')
    CREATE USER [$user] FROM EXTERNAL PROVIDER;
ALTER ROLE db_ddladmin ADD MEMBER [$user];
ALTER ROLE db_datareader ADD MEMBER [$user];
ALTER ROLE db_datawriter ADD MEMBER [$user];
"@
    # A paused free database wakes on the first connection, which can fail while it does: try a few times.
    for ($attempt = 1; ; $attempt++) {
        $conn = New-Object System.Data.SqlClient.SqlConnection "Server=tcp:$($outputs.sqlServerFqdn.value),1433;Database=$($outputs.databaseName.value);Encrypt=True;Connect Timeout=60"
        $conn.AccessToken = $token
        try {
            $conn.Open()
            $cmd = $conn.CreateCommand()
            $cmd.CommandText = $sql
            [void] $cmd.ExecuteNonQuery()
            Write-Host "Database user [$user] is ready."
            break
        }
        catch {
            if ($attempt -ge 5) { throw }
            Write-Host "Database not ready yet (attempt $attempt): waiting 20 seconds..."
            Start-Sleep -Seconds 20
        }
        finally { $conn.Dispose() }
    }
}
finally {
    Invoke-Az sql server firewall-rule delete --resource-group $ResourceGroup --server $outputs.sqlServerName.value `
        --name $ruleName -o none
}

if ($SkipGitHub) {
    Write-Host "`nSkipped GitHub. Done."
    return
}

Write-Step "4. GitHub settings for $GitHubRepo"
# None of these are secrets: they say *which* identity to use, and only GitHub's signed token for this
# repository's production environment can act as it.
& gh api --method PUT "repos/$GitHubRepo/environments/production" --silent
if ($LASTEXITCODE -ne 0) { throw 'Creating the GitHub environment failed' }
$variables = [ordered]@{
    AZURE_CLIENT_ID       = $outputs.deployClientId.value
    AZURE_TENANT_ID       = $account.tenantId
    AZURE_SUBSCRIPTION_ID = $account.subscriptionId
    AZURE_WEBAPP_NAME     = $outputs.siteName.value
}
foreach ($v in $variables.GetEnumerator()) {
    & gh variable set $v.Key --repo $GitHubRepo --body $v.Value
    if ($LASTEXITCODE -ne 0) { throw "Setting $($v.Key) failed" }
}

Write-Host "`nDone. The next push to main (or 'Run workflow' on the Deploy workflow) publishes the app to $($outputs.siteUrl.value)."
