
$ErrorActionPreference = "Stop"

function Invoke-Checked {
    param(
        [Parameter(Mandatory)]
        [string]$Command,

        [string[]]$Arguments
    )

    & $Command @Arguments

    if ($LASTEXITCODE -ne 0) {
        throw "$Command failed with exit code $LASTEXITCODE"
    }
}

function Assert-CleanWorkingTree {
    $changes = Invoke-Checked git @("status", "--porcelain")

    if ($changes) {
        throw "Working tree contains uncommitted changes."
    }
}

function Get-CurrentBranch {
    return (Invoke-Checked git @(
        "branch", "--show-current"
    )).Trim()
}

function Set-ProjectStatus {
    param(
        [string]$Owner,
        [int]$ProjectNumber,
        [string]$ItemUrl,
        [string]$Status
    )

    $project = Invoke-Checked gh @(
        "project", "view", "$ProjectNumber",
        "--owner", $Owner,
        "--format", "json"
    ) | ConvertFrom-Json

    $fields = Invoke-Checked gh @(
        "project", "field-list", "$ProjectNumber",
        "--owner", $Owner,
        "--format", "json"
    ) | ConvertFrom-Json

    $statusField = $fields.fields |
        Where-Object { $_.name -eq "Status" }

    $option = $statusField.options |
        Where-Object { $_.name -eq $Status }

    if (-not $statusField -or -not $option) {
        throw "Project status '$Status' was not found."
    }

    $item = Invoke-Checked gh @(
        "project", "item-add", "$ProjectNumber",
        "--owner", $Owner,
        "--url", $ItemUrl,
        "--format", "json"
    ) | ConvertFrom-Json

    Invoke-Checked gh @(
        "project", "item-edit",
        "--id", $item.id,
        "--project-id", $project.id,
        "--field-id", $statusField.id,
        "--single-select-option-id", $option.id
    )
}


function Wait-PullRequestChecks {
    param(
        [Parameter(Mandatory)]
        [string]$PullRequest,

        [string[]]$ExpectedChecks = @(
            "Build and Test",
            "Deploy to Azure"
        ),

        [string[]]$RequiredSuccessChecks = @(
            "Build and Test"
        ),

        [string]$WorkflowName = "Continuous Integration and Deployment",

        [ValidateRange(1, 3600)]
        [int]$RegistrationTimeoutSeconds = 120,

        [ValidateRange(1, 7200)]
        [int]$CompletionTimeoutSeconds = 900,

        [ValidateRange(1, 60)]
        [int]$PollIntervalSeconds = 5
    )

    $registrationTimer = [System.Diagnostics.Stopwatch]::StartNew()
    $completionTimer = $null

    Write-Host "`nWaiting for CI checks..." -ForegroundColor Cyan

    while ($true) {
        $prJson = Invoke-Checked gh @(
            "pr", "view", $PullRequest,
            "--json", "statusCheckRollup"
        )

        $pr = $prJson | ConvertFrom-Json

        $checks = @(
            $pr.statusCheckRollup |
                Where-Object { $null -ne $_ }
        )

        $workflowChecks = @(
            $checks | Where-Object {
                $_.__typename -eq "CheckRun" -and
                $_.workflowName -eq $WorkflowName
            }
        )

        $missing = @(
            $ExpectedChecks | Where-Object {
                $_ -notin $workflowChecks.name
            }
        )

        if ($missing.Count -gt 0) {
            if ($completionTimer) {
                throw "Previously registered CI checks are no longer visible."
            }

            if ($registrationTimer.Elapsed.TotalSeconds -ge
                $RegistrationTimeoutSeconds) {
                throw "CI registration timed out. Missing: $($missing -join ', ')"
            }

            Write-Host "Waiting for registration: $($missing -join ', ')" `
                -ForegroundColor Yellow
        }
        else {
            if (-not $completionTimer) {
                $completionTimer = [System.Diagnostics.Stopwatch]::StartNew()

                Write-Host "All expected CI checks registered." `
                    -ForegroundColor Cyan
            }

            $failed = @()
            $pending = @()

            foreach ($check in $checks) {
                if ($check.__typename -eq "CheckRun") {
                    if ($check.status -ne "COMPLETED") {
                        $pending += $check
                    }
                    elseif (
                        $check.workflowName -eq $WorkflowName -and
                        $check.name -in $RequiredSuccessChecks
                    ) {
                        if ($check.conclusion -ne "SUCCESS") {
                            $failed += $check
                        }
                    }
                    elseif ($check.conclusion -notin @(
                        "SUCCESS", "SKIPPED", "NEUTRAL"
                    )) {
                        $failed += $check
                    }
                }
                elseif ($check.__typename -eq "StatusContext") {
                    switch ($check.state) {
                        "SUCCESS" {}
                        "PENDING" { $pending += $check }
                        "EXPECTED" { $pending += $check }
                        default { $failed += $check }
                    }
                }
                else {
                    throw "Unrecognized CI check type."
                }
            }

            if ($failed.Count -gt 0) {
                $failed | Format-Table `
                    name, context, status, conclusion, state |
                    Out-Host

                throw "One or more CI checks failed."
            }

            if ($pending.Count -eq 0) {
                Write-Host "`nAll expected CI checks passed." `
                    -ForegroundColor Green

                return
            }

            if ($completionTimer.Elapsed.TotalSeconds -ge
                $CompletionTimeoutSeconds) {
                throw "Timed out waiting for CI check completion."
            }

            Write-Host "$($pending.Count) CI check(s) pending..."
        }

        Start-Sleep -Seconds $PollIntervalSeconds
    }
}
