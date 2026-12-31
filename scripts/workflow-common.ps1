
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

        $missingRequired = @(
            $RequiredSuccessChecks | Where-Object {
                $_ -notin $workflowChecks.name
            }
        )

        $missingExpected = @(
            $ExpectedChecks | Where-Object {
                $_ -notin $workflowChecks.name
            }
        )

        if (-not $completionTimer) {
            if ($missingRequired.Count -gt 0) {
                if ($registrationTimer.Elapsed.TotalSeconds -ge
                    $RegistrationTimeoutSeconds) {
                    throw "CI registration timed out. Missing: $($missingRequired -join ', ')"
                }

                Write-Host "Waiting for registration: $($missingRequired -join ', ')" `
                    -ForegroundColor Yellow

                Start-Sleep -Seconds $PollIntervalSeconds
                continue
            }

            $completionTimer = [System.Diagnostics.Stopwatch]::StartNew()

            Write-Host "Required CI checks registered." `
                -ForegroundColor Cyan
        }

        if ($missingRequired.Count -gt 0) {
            throw "Previously registered required CI checks are no longer visible."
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

        if (
            $pending.Count -eq 0 -and
            $missingExpected.Count -eq 0
        ) {
            Write-Host "`nAll expected CI checks passed." `
                -ForegroundColor Green

            return
        }

        if ($completionTimer.Elapsed.TotalSeconds -ge
            $CompletionTimeoutSeconds) {
            throw "Timed out waiting for CI check completion. Missing: $($missingExpected -join ', ')"
        }

        if ($missingExpected.Count -gt 0) {
            Write-Host "Waiting for dependent checks: $($missingExpected -join ', ')" `
                -ForegroundColor Yellow
        }

        if ($pending.Count -gt 0) {
            Write-Host "$($pending.Count) CI check(s) pending..."
        }

        Start-Sleep -Seconds $PollIntervalSeconds
    }
}
