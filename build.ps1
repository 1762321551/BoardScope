param([switch]$Test,[switch]$RebuildNative)
$ErrorActionPreference = 'Stop'
$previous = @{}
$keys = 'APPDATA','LOCALAPPDATA','USERPROFILE','TEMP','TMP','DOTNET_CLI_HOME','NUGET_PACKAGES','DOTNET_NOLOGO','DOTNET_CLI_TELEMETRY_OPTOUT','DOTNET_ADD_GLOBAL_TOOLS_TO_PATH','DOTNET_GENERATE_ASPNET_CERTIFICATE'
foreach($key in $keys) { $previous[$key] = [Environment]::GetEnvironmentVariable($key, 'Process') }
$origin = Get-Location
try {
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.dot'
$env:NUGET_PACKAGES = Join-Path $PSScriptRoot '.nuget'
$env:DOTNET_NOLOGO = '1'
$env:APPDATA = Join-Path $PSScriptRoot '.dot\Roaming'
$env:LOCALAPPDATA = Join-Path $PSScriptRoot '.dot\Local'
$env:USERPROFILE = Join-Path $PSScriptRoot '.dot'
New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot '.tmp') -Force | Out-Null
$env:TEMP=Join-Path $PSScriptRoot '.tmp'
$env:TMP=$env:TEMP
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
if ($RebuildNative) {
    $python = (Get-Command python.exe -ErrorAction Stop).Source
    & $python (Join-Path $PSScriptRoot 'native_build.py')
    if ($LASTEXITCODE -ne 0) {throw 'Native rebuild failed. Check the UCRT64 toolchain or use the included library.'}
} else {
    $manifest = Get-Content -LiteralPath 'native\verified.json' -Encoding utf8 -Raw | ConvertFrom-Json
    if (!(Test-Path -LiteralPath 'bin\copper.dll') -or
        ((Get-FileHash -LiteralPath 'bin\copper.dll' -Algorithm SHA256).Hash -ne $manifest.binary) -or
        ((Get-FileHash -LiteralPath 'native\copper.cpp' -Algorithm SHA256).Hash -ne $manifest.source)) {
        throw 'The native binary or source has changed. Rebuild from source with -RebuildNative.'
    }
    Write-Output 'Verified native source and static library. GCC is not required for this build.'
}
dotnet restore app --configfile (Join-Path $PSScriptRoot 'NuGet.Config') -p:NuGetAudit=false
if ($LASTEXITCODE -ne 0){throw 'Offline restore failed'}
if ($Test) {
    dotnet build app --no-restore -c Release -p:DefineConstants=TEST -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) {throw 'Test build failed'}
    $exe = Join-Path $PSScriptRoot 'app\bin\Release\net9.0-windows\BoardScope.exe'
    $p = Start-Process -FilePath $exe -WorkingDirectory $PSScriptRoot -ArgumentList @('--test','test\checks') -WindowStyle Hidden -PassThru -Wait
    if ($p.ExitCode -ne 0) {throw 'Self-test failed. See probe-fail.txt'}
    Get-Content -LiteralPath 'test\checks\checks.txt'
}
dotnet publish app --no-restore -c Release --self-contained false -p:UseSharedCompilation=false -p:ContinuousIntegrationBuild=true -p:DebugType=None -p:DebugSymbols=false -o publish
if ($LASTEXITCODE -ne 0) {throw 'Publish failed'}
Copy-Item -LiteralPath 'THIRD-PARTY-NOTICES.txt' -Destination 'publish' -Force
if (Test-Path '使用说明.md'){Copy-Item -LiteralPath '使用说明.md' -Destination 'publish' -Force}
if (Test-Path -LiteralPath 'THIRD-PARTY.md'){Copy-Item -LiteralPath 'THIRD-PARTY.md' -Destination 'publish' -Force}
Get-Item -LiteralPath 'publish\BoardScope.exe'

} finally {
    foreach($key in $keys) { [Environment]::SetEnvironmentVariable($key,$previous[$key],'Process') }
    Set-Location -LiteralPath $origin.Path
}
