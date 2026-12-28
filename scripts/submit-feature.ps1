param(
    [Parameter(Mandatory)]
    [string]$Message,

    [string]$Body = ""
)

. "$PSScriptRoot/workflow-common.ps1"

$branch = Get-CurrentBranch

if ($branch -notmatch '^feature/(\d+)-.+$') {
    throw "You must be on a feature branch."
}

$issueNumber = $Matches[1]

Write-Host "`nRunning Release build..." -ForegroundColor Cyan

Invoke-Checked dotnet @(
    "build", "--configuration", "Release"
)

Write-Host "`nRunning automated tests..." -ForegroundColor Cyan

Invoke-Checked dotnet @(
    "test", "--configuration", "Release",
    "--no-build", "--no-restore"
)

Write-Host "`nReview your changes:" -ForegroundColor Cyan

Invoke-Checked git @("status", "--short", "--untracked-files=all")
Invoke-Checked git @("--no-pager", "diff", "--stat")

$confirmation = Read-Host "Stage all changes? (y/N)"

if ($confirmation -ne "y") {
    Write-Host "Submission cancelled."
    return
}

Invoke-Checked git @("add", "-A")

Invoke-Checked git @(
    "--no-pager", "diff", "--cached", "--stat"
)

$confirmation = Read-Host "Commit and push these changes? (y/N)"

if ($confirmation -ne "y") {
    Write-Host "Submission cancelled. Changes remain staged."
    return
}

Invoke-Checked git @("commit", "-m", $Message)

Invoke-Checked git @("push", "-u", "origin", $branch)

$prBody = "$Body`n`nCloses #$issueNumber"

$prUrl = Invoke-Checked gh @(
    "pr", "create",
    "--base", "main",
    "--head", $branch,
    "--title", $Message,
    "--body", $prBody
)

Write-Host "`nPull request: $prUrl" -ForegroundColor Green

Invoke-Checked gh @("pr", "checks", "--watch")

Write-Host "`nAll CI checks passed." -ForegroundColor Green