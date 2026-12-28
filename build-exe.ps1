$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

Write-Host "Restoring NuGet packages..." -ForegroundColor Cyan
dotnet restore .\FortniteOptimizer2.csproj --disable-parallel

Write-Host "Publishing self-contained Windows x64 EXE..." -ForegroundColor Cyan
dotnet publish .\FortniteOptimizer2.csproj `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  --output .\publish `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None `
  -p:DebugSymbols=false

Write-Host "Done. EXE: $PSScriptRoot\publish\FortniteOptimizer2.exe" -ForegroundColor Green
