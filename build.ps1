$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$dotnet=Join-Path $PSScriptRoot 'tools/dotnet/dotnet.exe'
if (!(Test-Path $dotnet)) { $dotnet=(Get-Command dotnet -ErrorAction Stop).Source }
$runtimeRoot=Split-Path $dotnet
& $dotnet publish AutoClick/AutoClick.csproj -c Release --self-contained false -p:AppHostDotNetSearch=AppLocal -o dist/AutoClick
if($LASTEXITCODE -ne 0){throw '发布失败'}
# 应用目录携带官方私有运行时，不依赖系统安装的 .NET。
New-Item -ItemType Directory -Force dist/AutoClick/host,dist/AutoClick/shared | Out-Null
Copy-Item "$runtimeRoot/host/fxr" dist/AutoClick/host -Recurse -Force
Copy-Item (Get-ChildItem "$runtimeRoot/host/fxr/*/hostfxr.dll" | Select-Object -Last 1).FullName dist/AutoClick/hostfxr.dll -Force
foreach($framework in @('Microsoft.NETCore.App','Microsoft.WindowsDesktop.App')){
 Copy-Item "$runtimeRoot/shared/$framework" dist/AutoClick/shared -Recurse -Force
}
Copy-Item AutoClick/app.ico dist/AutoClick/app.ico -Force
Copy-Item README.md dist/AutoClick/README.md -Force
Get-ChildItem "$runtimeRoot/*" -Include LICENSE.txt,ThirdPartyNotices.txt | Copy-Item -Destination dist/AutoClick -Force
Remove-Item dist/AutoClick/self-test.txt -ErrorAction SilentlyContinue
$test=Start-Process -FilePath "$PWD/dist/AutoClick/AutoClick.exe" -ArgumentList '--self-test' -Wait -PassThru -WindowStyle Hidden
if($test.ExitCode -ne 0 -or !(Test-Path dist/AutoClick/self-test.txt)){throw '发布程序自检失败'}
if($LASTEXITCODE -ne 0){throw '自检失败'}
$iscc=Join-Path $PSScriptRoot 'tools/inno/ISCC.exe'
if(!(Test-Path $iscc)){$iscc=(Get-Command ISCC.exe -ErrorAction Stop).Source}
& $iscc /Q tools/installer.iss
if($LASTEXITCODE -ne 0){throw '安装包构建失败'}
Compress-Archive -Path dist/AutoClick/* -DestinationPath dist/AutoClick-Portable.zip -Force




