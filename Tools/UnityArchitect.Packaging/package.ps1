[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('export', 'verify', 'bump-beta', 'inspect-consumer', 'validate-catalog')]
    [string]$Action,

    [Parameter(Position = 1)]
    [string]$Package,

    [string]$ExpectedVersion,
    [string]$Project
)

$ErrorActionPreference = 'Stop'
$toolRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$packageDirectory = Join-Path $toolRoot 'packages'
$packageConfigs = Get-ChildItem `
    -LiteralPath $packageDirectory `
    -Filter '*.json' `
    -File
$selectedConfig = $null
if ($Action -ne 'validate-catalog') {
    if (-not $Package) {
        throw "$Action requires a package name."
    }
    $selectedConfig = $packageConfigs |
        Where-Object { $_.BaseName -eq $Package } |
        Select-Object -First 1
}

if ($Action -ne 'validate-catalog' -and -not $selectedConfig) {
    $availablePackages = $packageConfigs |
        ForEach-Object { $_.BaseName } |
        Sort-Object

    throw "Unknown package '$Package'. Available packages: $($availablePackages -join ', ')."
}

$config = $selectedConfig.FullName

function Resolve-PythonRuntime {
    if ($env:UNITY_ARCHITECT_PYTHON) {
        if (-not (Test-Path -LiteralPath $env:UNITY_ARCHITECT_PYTHON -PathType Leaf)) {
            throw "UNITY_ARCHITECT_PYTHON does not point to a file."
        }
        return [PSCustomObject]@{
            Executable = $env:UNITY_ARCHITECT_PYTHON
            Prefix = @()
        }
    }

    $python = Get-Command python -ErrorAction SilentlyContinue
    if ($python) {
        try {
            & $python.Source --version *> $null
            if ($LASTEXITCODE -eq 0) {
                return [PSCustomObject]@{
                    Executable = $python.Source
                    Prefix = @()
                }
            }
        } catch {
            # Microsoft Store shims can exist without a usable Python
            # runtime. Continue to the launcher and bundled fallback.
        }
    }

    $launcher = Get-Command py -ErrorAction SilentlyContinue
    if ($launcher) {
        try {
            & $launcher.Source -3 --version *> $null
            if ($LASTEXITCODE -eq 0) {
                return [PSCustomObject]@{
                    Executable = $launcher.Source
                    Prefix = @('-3')
                }
            }
        } catch {
            # Continue to the bundled runtime.
        }
    }

    if ($env:USERPROFILE) {
        $bundled = Join-Path $env:USERPROFILE '.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe'
        if (Test-Path -LiteralPath $bundled -PathType Leaf) {
            return [PSCustomObject]@{
                Executable = $bundled
                Prefix = @()
            }
        }
    }

    throw 'Python 3 was not found. Set UNITY_ARCHITECT_PYTHON to a Python 3 executable.'
}

function Invoke-PythonTool {
    param(
        [Parameter(Mandatory = $true)] [string]$Script,
        [Parameter()] [string[]]$Arguments = @()
    )
    $runtime = Resolve-PythonRuntime
    $executable = $runtime.Executable
    $prefix = @($runtime.Prefix)
    & $executable @prefix $Script @Arguments
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

switch ($Action) {
    'export' {
        Invoke-PythonTool -Script (Join-Path $toolRoot 'audit_package_boundaries.py')
        Invoke-PythonTool -Script (Join-Path $toolRoot 'export_local_packages.py') `
            -Arguments @('--config', "packages/$Package.json")
    }
    'verify' {
        Invoke-PythonTool -Script (Join-Path $toolRoot 'export_local_packages.py') `
            -Arguments @('--config', "packages/$Package.json", '--verify-only')
    }
    'bump-beta' {
        if (-not $ExpectedVersion) {
            throw 'bump-beta requires -ExpectedVersion.'
        }
        Invoke-PythonTool -Script (Join-Path $toolRoot 'audit_package_boundaries.py')
        Invoke-PythonTool -Script (Join-Path $toolRoot 'export_local_packages.py') `
            -Arguments @(
                '--config', "packages/$Package.json",
                '--bump-beta',
                '--expected-version', $ExpectedVersion
            )
    }
    'inspect-consumer' {
        if (-not $Project) {
            throw 'inspect-consumer requires -Project.'
        }
        Invoke-PythonTool -Script (Join-Path $toolRoot 'inspect_consumer_package.py') `
            -Arguments @('--project', $Project, '--package-config', $config)
    }
    'validate-catalog' {
        Invoke-PythonTool -Script (Join-Path $toolRoot 'validate_package_catalog.py')
        Invoke-PythonTool -Script (Join-Path $toolRoot 'audit_package_boundaries.py')
    }
}
