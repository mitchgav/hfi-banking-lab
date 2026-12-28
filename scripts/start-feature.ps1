param(
    [Parameter(Mandatory)]
    [string]$Title,

    [Parameter(Mandatory)]
    [string]$Slug,

    [string]$Body = "",

    [string]$Owner = "mitchgav",

    [int]$ProjectNumber = 2
)

. "$PSScriptRoot/workflow-common.ps1"

Assert-CleanWorkingTree

if ((Get-CurrentBranch) -ne "main") {
    throw "Start from the main branch."
}

if ($Slug -notmatch '^[a-z0-9]+(-[a-z0-9]+)*$') {
    throw "Use a lowercase, hyphen-separated slug."
}

Invoke-Checked git @("pull", "--ff-only")

Write-Host "Creating GitHub issue..." -ForegroundColor Cyan

$issueUrl = Invoke-Checked gh @(
    "issue", "create",
    "--title", $Title,
    "--body", $Body
)

$issueNumber = ($issueUrl.Trim() -split "/")[-1]

$branch = "feature/$issueNumber-$Slug"

Set-ProjectStatus `
    -Owner $Owner `
    -ProjectNumber $ProjectNumber `
    -ItemUrl $issueUrl `
    -Status "In Progress"

Invoke-Checked git @("switch", "-c", $branch)

Write-Host ""
Write-Host "Feature initialized successfully." -ForegroundColor Green
Write-Host "Issue:  $issueUrl"
Write-Host "Branch: $branch"