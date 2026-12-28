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