param(
    [string]$Owner = "mitchgav",

    [int]$ProjectNumber = 2
)

. "$PSScriptRoot/workflow-common.ps1"

Assert-CleanWorkingTree

$branch = Get-CurrentBranch

if ($branch -notmatch '^feature/(\d+)-.+$') {
    throw "You must be on a feature branch."
}

$issueNumber = $Matches[1]

$pr = Invoke-Checked gh @(
    "pr", "view", $branch,
    "--json", "number,title,url,state,baseRefName,headRefOid"
) | ConvertFrom-Json

if ($pr.state -ne "OPEN" -or $pr.baseRefName -ne "main") {
    throw "Expected an open pull request targeting main."
}

$localCommit = Invoke-Checked git @("rev-parse", "HEAD")

if ($localCommit -ne $pr.headRefOid) {
    throw "Local and remote commits do not match."
}

$issueUrl = Invoke-Checked gh @(
    "issue", "view", "$issueNumber",
    "--json", "url", "--jq", ".url"
)

Write-Host "`nVerifying CI checks..." -ForegroundColor Cyan

Invoke-Checked gh @(
    "pr", "checks", "$($pr.number)", "--watch"
)

Write-Host "`nReady to merge:" -ForegroundColor Cyan
Write-Host $pr.title
Write-Host $pr.url

$confirmation = Read-Host "Squash and merge this pull request? (y/N)"

if ($confirmation -ne "y") {
    Write-Host "Merge cancelled."
    return
}

Invoke-Checked gh @(
    "pr", "merge", "$($pr.number)",
    "--squash", "--delete-branch",
    "--match-head-commit", $pr.headRefOid
)

Invoke-Checked git @("switch", "main")
Invoke-Checked git @("pull", "--ff-only")

Set-ProjectStatus `
    -Owner $Owner `
    -ProjectNumber $ProjectNumber `
    -ItemUrl $issueUrl `
    -Status "Done"

Write-Host "`nFeature completed successfully." -ForegroundColor Green

Invoke-Checked git @("status", "--short")