#!/usr/bin/env pwsh
$ErrorActionPreference = "Stop"
$spec = Join-Path $PSScriptRoot "..\docs\openapi.yaml"
if (-not (Get-Command npx -ErrorAction SilentlyContinue)) {
    throw "Node.js/npm is required. Install Node.js, then rerun this script or validate docs/openapi.yaml in https://editor.swagger.io/."
}
npx --yes @redocly/cli lint $spec
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "OpenAPI specification validation passed."
