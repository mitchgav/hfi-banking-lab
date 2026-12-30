
[CmdletBinding(DefaultParameterSetName = "Submit")]
param(
    [Parameter(Mandatory, ParameterSetName = "Submit")]
    [string]$Message,

    [Parameter(ParameterSetName = "Submit")]
    [string]$Body = "",

    [Parameter(Mandatory, ParameterSetName = "Resume")]
    [switch]$Resume
)

. "$PSScriptRoot/workflow-common.ps1"

$branch = Get-CurrentBranch

if ($branch -notmatch '^feature/(\d+)-.+$') {
    throw "You must be on a feature branch."
}

$issueNumber = $Matches[1]

$existingPrJson = Invoke-Checked gh @(
    "pr", "list",
    "--head", $branch,
    "--base", "main",
    "--state", "open",
    "--json", "number,url"
)

$existingPrs = @(
    foreach ($pr in (ConvertFrom-Json -InputObject ($existingPrJson -join "`n"))) {
        if ($null -ne $pr -and $pr.number -gt 0 -and $pr.url) {
            $pr
        }
    }
)

if ($Resume) {
    if ($existingPrs.Count -ne 1) {
        throw "Expected exactly one open pull request for $branch."
    }

    $pr = $existingPrs[0]

    Write-Host "`nResuming CI monitoring." -ForegroundColor Cyan
    Write-Host "Pull request: $($pr.url)"

    Wait-PullRequestChecks -PullRequest "$($pr.number)"

    return
}

if ($existingPrs.Count -gt 0) {
    throw "An open pull request already exists. Use -Resume to monitor its checks."
}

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

Invoke-Checked git @(
    "status", "--short", "--untracked-files=all"
)

Invoke-Checked git @(
    "--no-pager", "diff", "--stat"
)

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

$prUrl = $prUrl.Trim()

Write-Host "`nPull request: $prUrl" -ForegroundColor Green

try {
    Wait-PullRequestChecks -PullRequest $prUrl
}
catch {
    Write-Host "`nPull request has been created." -ForegroundColor Yellow
    Write-Host "To resume CI monitoring, run:"
    Write-Host ".\scripts\submit-feature.ps1 -Resume" -ForegroundColor Cyan

    throw
}
