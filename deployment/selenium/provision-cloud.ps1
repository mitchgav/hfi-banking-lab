<#
.SYNOPSIS
    Provision the on-demand Selenium job and its least-privilege identities.
.DESCRIPTION
    Run from the project root after the Linux worker workflow has succeeded
    for the commit being deployed. This script does NOT enable the public
    demonstration or launch a billable execution.
#>
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[a-f0-9]{40}$')]
    [string]$CommitSha
)

$ErrorActionPreference = "Stop"

function Invoke-Azure {
    param([string[]]$Arguments)
    $result = & az @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Azure CLI operation failed: $($Arguments[0]) $($Arguments[1])"
    }
    $result
}

$rg = "rg-hfi-banking-lab"
$environment = "cae-hfi-banking-lab"
$job = "job-hfi-bank-selenium"
$app = "hfi-banking-lab"
$subscription = (Invoke-Azure @("account", "show", "--query", "id", "-o", "tsv")).Trim()
$storage = "hfidemo" + $subscription.Replace("-", "").Substring(0, 12)
$image = "ghcr.io/mitchgav/hfi-banking-lab-selenium:$CommitSha"

# Ensure only an image that passed the real Linux browser test is deployed.
$runs = gh run list --commit $CommitSha --limit 20 --json workflowName,status,conclusion,headSha
if ($LASTEXITCODE -ne 0) { throw "Unable to verify the worker workflow." }
$passed = @($runs | ConvertFrom-Json | Where-Object {
    $_.workflowName -eq "Selenium Worker Image" -and
    $_.headSha -eq $CommitSha -and $_.conclusion -eq "success"
})
if ($passed.Count -eq 0) {
    throw "The Selenium Worker Image workflow has not passed for $CommitSha."
}

$environmentState = Invoke-Azure @("containerapp", "env", "show",
    "--resource-group", $rg, "--name", $environment,
    "--query", "properties.provisioningState", "-o", "tsv")

if ($environmentState -ne "Succeeded") {
    throw "Container Apps environment is not ready: $environmentState"
}

$storageId = (Invoke-Azure @("storage", "account", "show",
    "--name", $storage, "--resource-group", $rg, "--query", "id", "-o", "tsv")).Trim()
$artifactScope = "$storageId/blobServices/default/containers/demo-runs"
$controlScope = "$storageId/blobServices/default/containers/demo-control"

Write-Host "Applying automatic artifact expiration..." -ForegroundColor Cyan
$policyPath = Join-Path $PSScriptRoot "lifecycle-policy.json"
Invoke-Azure @("storage", "account", "management-policy", "create",
    "--account-name", $storage, "--resource-group", $rg,
    "--policy", "@$policyPath", "--output", "none")

Write-Host "Configuring consumption-only manual job..." -ForegroundColor Cyan
$jobs = Invoke-Azure @("containerapp", "job", "list", "--resource-group", $rg, "-o", "json")
$existing = @($jobs | ConvertFrom-Json | Where-Object { $_.name -eq $job })
if ($existing.Count -eq 0) {
    Invoke-Azure @("containerapp", "job", "create",
        "--name", $job, "--resource-group", $rg, "--environment", $environment,
        "--workload-profile-name", "Consumption", "--trigger-type", "Manual",
        "--replica-timeout", "180", "--replica-retry-limit", "0",
        "--replica-completion-count", "1", "--parallelism", "1",
        "--image", $image, "--container-name", "main",
        "--cpu", "1.0", "--memory", "2Gi",
        "--mi-system-assigned", "--output", "none")
}
else {
    # Updates preserve the existing approved job configuration and identity.
    Invoke-Azure @("containerapp", "job", "update", "--name", $job,
        "--resource-group", $rg, "--image", $image, "--output", "none")
}

$jobInfo = Invoke-Azure @("containerapp", "job", "show", "--name", $job,
    "--resource-group", $rg, "-o", "json") | ConvertFrom-Json
$jobId = $jobInfo.id
$workerPrincipal = $jobInfo.identity.principalId
if (-not $workerPrincipal) { throw "Worker managed identity is missing." }

# Verify the resource settings before granting the public portal launch rights.
$config = $jobInfo.properties.configuration
if ($config.triggerType -ne "Manual" -or
    $config.replicaTimeout -le 0 -or $config.replicaTimeout -gt 180 -or
    $config.replicaRetryLimit -ne 0 -or
    $config.manualTriggerConfig.parallelism -ne 1 -or
    $config.manualTriggerConfig.replicaCompletionCount -ne 1 -or
    $jobInfo.properties.workloadProfileName -ne "Consumption" -or
    @($jobInfo.properties.template.containers).Count -ne 1 -or
    $jobInfo.properties.template.containers[0].resources.cpu -ne 1 -or
    $jobInfo.properties.template.containers[0].resources.memory -ne "2Gi") {
    throw "Job configuration is outside the approved cost envelope."
}

Write-Host "Assigning managed identities..." -ForegroundColor Cyan
$portalPrincipal = (Invoke-Azure @("webapp", "identity", "assign",
    "--resource-group", $rg, "--name", $app, "--query", "principalId", "-o", "tsv")).Trim()
if (-not $portalPrincipal) { throw "Portal managed identity is missing." }

function Grant-Role([string]$PrincipalId, [string]$Role, [string]$Scope) {
    Invoke-Azure @("role", "assignment", "create",
        "--assignee-object-id", $PrincipalId,
        "--assignee-principal-type", "ServicePrincipal",
        "--role", $Role, "--scope", $Scope, "--output", "none")
}

# The worker can publish artifacts, but cannot modify quota state or launch jobs.
Grant-Role $workerPrincipal "Storage Blob Data Contributor" $artifactScope
# The portal can read artifacts and atomically update the launch ledger.
Grant-Role $portalPrincipal "Storage Blob Data Reader" $artifactScope
Grant-Role $portalPrincipal "Storage Blob Data Contributor" $controlScope

# A narrowly scoped custom role omits job updates, secret listing and stop.
$roleName = "HFI Demo Job Launcher"
$rgId = "/subscriptions/$subscription/resourceGroups/$rg"
$roleId = Invoke-Azure @("role", "definition", "list", "--name", $roleName,
    "--query", "[0].id", "-o", "tsv")
if (-not $roleId) {
    $roleFile = [System.IO.Path]::GetTempFileName()
    try {
        @{
            Name = $roleName
            IsCustom = $true
            Description = "Start and inspect only the scoped HFI demonstration job."
            Actions = @("Microsoft.App/jobs/read", "Microsoft.App/jobs/start/action",
                "Microsoft.App/jobs/executions/read")
            NotActions = @()
            DataActions = @()
            NotDataActions = @()
            AssignableScopes = @($rgId)
        } | ConvertTo-Json -Depth 5 | Set-Content -Path $roleFile -Encoding ASCII

        $roleId = Invoke-Azure @("role", "definition", "create",
            "--role-definition", $roleFile, "--query", "id", "-o", "tsv")
    }
    finally {
        Remove-Item $roleFile -ErrorAction SilentlyContinue
    }
}
Grant-Role $portalPrincipal $roleId.Trim() $jobId

# Keep production disabled until the PR passes and the App Service deploys.
Invoke-Azure @("webapp", "config", "appsettings", "set",
    "--resource-group", $rg, "--name", $app, "--settings",
    "Demo__StorageAccount=$storage", "Demo__JobResourceId=$jobId",
    "Demo__CloudEnabled=false", "--output", "none")

Write-Host "Cloud infrastructure configured. Public launch remains disabled." -ForegroundColor Green
Write-Host "Job: $job"
Write-Host "Worker image: $image"
Write-Host "Storage: $storage"
