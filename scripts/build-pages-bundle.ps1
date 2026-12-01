$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot
$OutputDir = Join-Path $RootDir "docs\downloads"
$OutputZip = Join-Path $OutputDir "eccselection-full.zip"
$StagingDir = Join-Path $env:TEMP ("eccselection-stage-" + [Guid]::NewGuid().ToString("N"))

$BuiltInSrc = Join-Path $RootDir "src\ECCSELECTION.Web\BuiltInEcc"
$BuiltInDocs = Join-Path $RootDir "docs\builtin-ecc"

function Get-NormalizedRelativePath {
    param(
        [string]$BasePath,
        [string]$TargetPath
    )
    $baseFull = [System.IO.Path]::GetFullPath($BasePath).TrimEnd('\', '/')
    $targetFull = [System.IO.Path]::GetFullPath($TargetPath)
    return $targetFull.Substring($baseFull.Length + 1).Replace('\', '/')
}

if (Test-Path $BuiltInSrc) {
    Write-Host "Checking and syncing BuiltInEcc -> docs/builtin-ecc..." -ForegroundColor Cyan

    # Validate SKILL.md YAML frontmatter (name + description)
    Get-ChildItem -Path $BuiltInSrc -Recurse -File -Filter "SKILL.md" | ForEach-Object {
        $raw = [System.IO.File]::ReadAllText($_.FullName).TrimStart([char]0xFEFF) -replace "`r`n", "`n"
        $hasFrontmatter = $raw.StartsWith("---`n") -and ($raw.IndexOf("`n---", 3) -gt 0)
        $hasValidKeys = $false
        if ($hasFrontmatter) {
            $endIdx = $raw.IndexOf("`n---", 3)
            $fm = $raw.Substring(4, $endIdx - 4)
            $hasValidKeys = ($fm -match "(?im)^name\s*:\s*\S+") -and ($fm -match "(?im)^description\s*:\s*\S+")
        }
        if (-not $hasValidKeys) {
            $relSkill = Get-NormalizedRelativePath -BasePath $BuiltInSrc -TargetPath $_.FullName
            Write-Warning "BuiltInEcc SKILL.md '$relSkill' is missing required YAML frontmatter (name and description)."
        }
    }

    $srcFiles = @{}
    Get-ChildItem -Path $BuiltInSrc -Recurse -File | ForEach-Object {
        $rel = Get-NormalizedRelativePath -BasePath $BuiltInSrc -TargetPath $_.FullName
        $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $srcFiles[$rel] = @{ FullName = $_.FullName; Hash = $hash }
    }

    New-Item -ItemType Directory -Path $BuiltInDocs -Force | Out-Null
    $docsFiles = @{}
    Get-ChildItem -Path $BuiltInDocs -Recurse -File | ForEach-Object {
        $rel = Get-NormalizedRelativePath -BasePath $BuiltInDocs -TargetPath $_.FullName
        $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $docsFiles[$rel] = @{ FullName = $_.FullName; Hash = $hash }
    }

    $copiedCount = 0
    $removedCount = 0

    foreach ($rel in ($srcFiles.Keys | Sort-Object)) {
        $srcEntry = $srcFiles[$rel]
        $needsCopy = (-not $docsFiles.ContainsKey($rel)) -or ($docsFiles[$rel].Hash -ne $srcEntry.Hash)
        if ($needsCopy) {
            $destPath = Join-Path $BuiltInDocs ($rel -replace '/', [System.IO.Path]::DirectorySeparatorChar)
            $destParent = Split-Path -Parent $destPath
            if (-not (Test-Path $destParent)) {
                New-Item -ItemType Directory -Path $destParent -Force | Out-Null
            }
            Copy-Item -Path $srcEntry.FullName -Destination $destPath -Force
            $copiedCount++
        }
    }

    foreach ($rel in ($docsFiles.Keys | Sort-Object)) {
        if (-not $srcFiles.ContainsKey($rel)) {
            Remove-Item -Path $docsFiles[$rel].FullName -Force
            $removedCount++
        }
    }

    # Remove empty directories under docs/builtin-ecc
    Get-ChildItem -Path $BuiltInDocs -Recurse -Directory |
        Sort-Object { $_.FullName.Length } -Descending |
        Where-Object { -not (Get-ChildItem -Path $_.FullName -Force) } |
        Remove-Item -Force

    Write-Host "BuiltInEcc mirror sync complete: $copiedCount updated/added, $removedCount removed." -ForegroundColor Green
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
New-Item -ItemType Directory -Path $StagingDir -Force | Out-Null

try {
    $includeItems = @(
        "ECCSELECTION.slnx",
        "AGENTS.md",
        "SPEC_ECCSELECTION.md",
        "DEVELOPMENT_STATUS.md",
        "README.md",
        "src",
        "tests",
        "scripts",
        ".ecc",
        ".agents"
    )

    foreach ($item in $includeItems) {
        $srcPath = Join-Path $RootDir $item
        if (Test-Path $srcPath) {
            Copy-Item -Path $srcPath -Destination (Join-Path $StagingDir $item) -Recurse -Force
        }
    }

    # Remove build artifacts and local secret files from staging
    Get-ChildItem -Path $StagingDir -Recurse -Directory -Include bin, obj, TestResults | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    Get-ChildItem -Path $StagingDir -Recurse -File -Filter "appsettings.Development.local.json" | Remove-Item -Force -ErrorAction SilentlyContinue

    if (Test-Path $OutputZip) {
        Remove-Item $OutputZip -Force
    }

    Compress-Archive -Path (Join-Path $StagingDir "*") -DestinationPath $OutputZip -CompressionLevel Optimal
    Write-Host "Built full edition package: $OutputZip" -ForegroundColor Green
}
finally {
    if (Test-Path $StagingDir) {
        Remove-Item $StagingDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
