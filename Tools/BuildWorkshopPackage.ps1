[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $Destination,

    [switch] $Refresh
)

$ErrorActionPreference = 'Stop'

$source = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$destinationPath = [IO.Path]::GetFullPath($Destination)
$sourcePrefix = $source.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar

if ($destinationPath -eq $source -or $destinationPath.StartsWith($sourcePrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Destination must be outside the QudTweaker development directory.'
}

$preview = Join-Path $source 'preview.png'
if (-not (Test-Path -LiteralPath $preview -PathType Leaf)) {
    throw 'preview.png is required before building a Workshop package.'
}

$directories = @('Config', 'Profiles', 'Scripts', 'XML')
$files = @('manifest.json', 'README.md', 'preview.png')

if (Test-Path -LiteralPath $destinationPath) {
    $unexpected = @(Get-ChildItem -LiteralPath $destinationPath -Force | Where-Object {
        $_.Name -ne 'workshop.json' -and $directories -notcontains $_.Name -and $files -notcontains $_.Name
    })
    if ($unexpected.Count -gt 0) {
        throw ('Destination contains files outside the QudTweaker release allowlist: ' + (($unexpected.Name) -join ', '))
    }

    $existingReleaseContent = @(Get-ChildItem -LiteralPath $destinationPath -Force | Where-Object { $_.Name -ne 'workshop.json' })
    if ($existingReleaseContent.Count -gt 0 -and -not $Refresh) {
        throw 'Destination already contains a release. Pass -Refresh to replace only allowlisted release content while preserving workshop.json.'
    }

    if ($Refresh) {
        foreach ($name in $directories + $files) {
            $target = Join-Path $destinationPath $name
            if (Test-Path -LiteralPath $target) {
                Remove-Item -LiteralPath $target -Recurse -Force
            }
        }
    }
}
else {
    New-Item -ItemType Directory -Path $destinationPath | Out-Null
}

foreach ($name in $directories) {
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination (Join-Path $destinationPath $name) -Recurse
}
foreach ($name in $files) {
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination (Join-Path $destinationPath $name)
}

Write-Output ('Workshop package ready: ' + $destinationPath)
Write-Output 'Included: manifest.json, README.md, preview.png, Config, Profiles, Scripts, XML'
if (Test-Path -LiteralPath (Join-Path $destinationPath 'workshop.json')) {
    Write-Output 'Preserved: destination workshop.json'
}
else {
    Write-Output 'workshop.json is absent; let the game uploader create a new QudTweaker Workshop ID in this clean directory.'
}
