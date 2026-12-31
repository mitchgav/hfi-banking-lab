
BeforeAll {
    . "$PSScriptRoot/../../scripts/workflow-common.ps1"

    function New-Check {
        param(
            [string]$Name,
            [string]$Status = "COMPLETED",
            [string]$Conclusion = "SUCCESS"
        )

        [PSCustomObject]@{
            __typename   = "CheckRun"
            name         = $Name
            status       = $Status
            conclusion   = $Conclusion
            workflowName = "Continuous Integration and Deployment"
        }
    }

    function New-CheckResponse {
        param([object[]]$Checks)

        @{
            statusCheckRollup = @($Checks)
        } | ConvertTo-Json -Depth 10 -Compress
    }
}

Describe "Wait-PullRequestChecks" {

    BeforeEach {
        $script:pollCount = 0

        $script:buildSuccess = New-Check `
            -Name "Build and Test"

        $script:deploySkipped = New-Check `
            -Name "Deploy to Azure" `
            -Conclusion "SKIPPED"

        Mock Write-Host {}
    }

    It "Accepts a successful build and skipped deployment" {
        Mock Invoke-Checked {
            New-CheckResponse -Checks @(
                $script:buildSuccess
                $script:deploySkipped
            )
        }

        {
            Wait-PullRequestChecks -PullRequest "1"
        } | Should -Not -Throw

        Should -Invoke Invoke-Checked -Times 1 -Exactly
    }

    It "Waits when no checks have registered" {
        Mock Start-Sleep {}

        Mock Invoke-Checked {
            $script:pollCount++

            if ($script:pollCount -eq 1) {
                return '{"statusCheckRollup":[]}'
            }

            New-CheckResponse -Checks @(
                $script:buildSuccess
                $script:deploySkipped
            )
        }

        {
            Wait-PullRequestChecks -PullRequest "1"
        } | Should -Not -Throw

        Should -Invoke Invoke-Checked -Times 2 -Exactly
        Should -Invoke Start-Sleep -Times 1 -Exactly
    }

    It "Waits for all expected checks to register" {
        Mock Start-Sleep {}

        Mock Invoke-Checked {
            $script:pollCount++

            if ($script:pollCount -eq 1) {
                return New-CheckResponse -Checks @(
                    $script:buildSuccess
                )
            }

            New-CheckResponse -Checks @(
                $script:buildSuccess
                $script:deploySkipped
            )
        }

        {
            Wait-PullRequestChecks -PullRequest "1"
        } | Should -Not -Throw

        Should -Invoke Invoke-Checked -Times 2 -Exactly
    }

    It "Waits for pending checks to complete" {
        Mock Start-Sleep {}

        Mock Invoke-Checked {
            $script:pollCount++

            if ($script:pollCount -eq 1) {
                $pendingBuild = New-Check `
                    -Name "Build and Test" `
                    -Status "IN_PROGRESS" `
                    -Conclusion ""

                return New-CheckResponse -Checks @(
                    $pendingBuild
                    $script:deploySkipped
                )
            }

            New-CheckResponse -Checks @(
                $script:buildSuccess
                $script:deploySkipped
            )
        }

        {
            Wait-PullRequestChecks -PullRequest "1"
        } | Should -Not -Throw

        Should -Invoke Invoke-Checked -Times 2 -Exactly
    }

    It "Rejects a failed build" {
        Mock Invoke-Checked {
            $failedBuild = New-Check `
                -Name "Build and Test" `
                -Conclusion "FAILURE"

            New-CheckResponse -Checks @(
                $failedBuild
                $script:deploySkipped
            )
        }

        {
            Wait-PullRequestChecks -PullRequest "1"
        } | Should -Throw "*CI checks failed*"
    }

    It "Rejects a skipped required build" {
        Mock Invoke-Checked {
            $skippedBuild = New-Check `
                -Name "Build and Test" `
                -Conclusion "SKIPPED"

            New-CheckResponse -Checks @(
                $skippedBuild
                $script:deploySkipped
            )
        }

        {
            Wait-PullRequestChecks -PullRequest "1"
        } | Should -Throw "*CI checks failed*"
    }

    It "Times out when checks never register" {
        Mock Invoke-Checked {
            '{"statusCheckRollup":[]}'
        }

        {
            Wait-PullRequestChecks `
                -PullRequest "1" `
                -RegistrationTimeoutSeconds 1 `
                -PollIntervalSeconds 1
        } | Should -Throw "*registration timed out*"
    }

    It "Times out when checks never complete" {
        Mock Invoke-Checked {
            $pendingBuild = New-Check `
                -Name "Build and Test" `
                -Status "IN_PROGRESS" `
                -Conclusion ""

            New-CheckResponse -Checks @(
                $pendingBuild
                $script:deploySkipped
            )
        }

        {
            Wait-PullRequestChecks `
                -PullRequest "1" `
                -CompletionTimeoutSeconds 1 `
                -PollIntervalSeconds 1
        } | Should -Throw "*waiting for CI check completion*"
    }
}

Describe "Submit feature resume mode" {

    BeforeEach {
        Mock Write-Host {}

        Mock Get-CurrentBranch {
            "feature/20-fix-ci-check-registration"
        }

        Mock Wait-PullRequestChecks {}

        Mock Invoke-Checked {
            throw "Unexpected external command."
        }
    }

    It "Rejects an empty pull request array" {
        Mock Invoke-Checked {
            '[]'
        } -ParameterFilter {
            $Command -eq "gh" -and
            $Arguments[0] -eq "pr" -and
            $Arguments[1] -eq "list"
        }

        {
            & "$PSScriptRoot/../../scripts/submit-feature.ps1" -Resume
        } | Should -Throw "*Expected exactly one open pull request*"

        Should -Invoke Wait-PullRequestChecks -Times 0 -Exactly
    }

    It "Resumes monitoring an existing pull request" {
        Mock Invoke-Checked {
            '[{"number":21,"url":"https://github.com/example/repo/pull/21"}]'
        } -ParameterFilter {
            $Command -eq "gh" -and
            $Arguments[0] -eq "pr" -and
            $Arguments[1] -eq "list"
        }

        {
            & "$PSScriptRoot/../../scripts/submit-feature.ps1" -Resume
        } | Should -Not -Throw

        Should -Invoke Wait-PullRequestChecks -Times 1 -Exactly `
            -ParameterFilter {
                $PullRequest -eq "21"
            }

        Should -Invoke Invoke-Checked -Times 1 -Exactly
    }
}

Describe "Delayed dependent check registration" {

    BeforeEach {
        $script:pollCount = 0

        Mock Write-Host {}
    }

    It "Allows dependent checks to register after the initial registration timeout" {

        Mock Invoke-Checked {
            $script:pollCount++

            if ($script:pollCount -le 2) {
                $queuedBuild = New-Check `
                    -Name "Build and Test" `
                    -Status "QUEUED" `
                    -Conclusion ""

                return New-CheckResponse -Checks @(
                    $queuedBuild
                )
            }

            $buildSuccess = New-Check `
                -Name "Build and Test"

            $deploySkipped = New-Check `
                -Name "Deploy to Azure" `
                -Conclusion "SKIPPED"

            New-CheckResponse -Checks @(
                $buildSuccess
                $deploySkipped
            )
        }

        {
            Wait-PullRequestChecks `
                -PullRequest "21" `
                -RegistrationTimeoutSeconds 1 `
                -CompletionTimeoutSeconds 10 `
                -PollIntervalSeconds 1
        } | Should -Not -Throw

        Should -Invoke Invoke-Checked -Times 3 -Exactly
    }
}
