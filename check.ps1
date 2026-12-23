# Runs every check that a pull request needs. Stops at the first failure.
function Invoke-Step([string]$Name, [scriptblock]$Command) {
    Write-Host "== $Name" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) { Write-Host "FAILED: $Name" -ForegroundColor Red; exit 1 }
}

Set-Location $PSScriptRoot
Invoke-Step 'Backend build and tests' { dotnet test backend }
Set-Location frontend
if (-not (Test-Path node_modules)) { Invoke-Step 'Frontend packages' { npm ci } }
Invoke-Step 'Frontend lint' { npm run lint }
Invoke-Step 'Frontend build (strict TypeScript)' { npm run build }
Invoke-Step 'Frontend tests' { npm test }
Write-Host 'All checks passed.' -ForegroundColor Green
