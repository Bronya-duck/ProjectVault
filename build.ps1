#requires -Version 7.0
param([string]$Source,[switch]$LocalSign)
$ErrorActionPreference = 'Stop'
if (-not $IsWindows -or [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') { throw 'Windows x64 required.' }
function Invoke-ProjectVaultDotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet returned $LASTEXITCODE" }
}
$feed = @()
if ($Source) {
    $feed = @('--source', (Resolve-Path -LiteralPath $Source).Path, '-p:NuGetAudit=false')
}
Push-Location -LiteralPath $PSScriptRoot
try {
    $version = ([xml](Get-Content -Raw ProjectVault.csproj)).Project.PropertyGroup.Version
    $run = Join-Path $PSScriptRoot ('artifacts/' + [guid]::NewGuid().ToString('N'))
    $app = Join-Path $run "ProjectVault-$version-win-x64"
    $check = Join-Path $run "ProjectVault-$version-check-win-x64"
    $null = New-Item -ItemType Directory -Path $run
    $main = 'ProjectVault.csproj'
    $qa = 'tests/Smoke.csproj'
    foreach ($proj in @($qa,$main)) {
        $dest = if($proj -eq $qa){$check}else{$app}
        Invoke-ProjectVaultDotNet restore $proj --locked-mode @feed
        Invoke-ProjectVaultDotNet publish $proj --no-restore -c Release --self-contained true -o $dest '-p:DebugType=None' '-p:DebugSymbols=false' '-p:UseSharedCompilation=false'
    }
    $assets = Get-Content -Raw obj/project.assets.json | ConvertFrom-Json -AsHashtable
    $cache = $assets.project.restore.packagesPath
    $runtime = (Get-Content -Raw "$app/ProjectVault.runtimeconfig.json" | ConvertFrom-Json).runtimeOptions.includedFrameworks | Where-Object name -eq 'Microsoft.NETCore.App' | Select-Object -ExpandProperty version
    if (!$runtime -or $runtime -notlike '10.*') { throw 'Expected .NET 10 runtime.' }
    $core = Join-Path $cache "microsoft.netcore.app.runtime.win-x64/$runtime"
    $desktop = Join-Path $cache "microsoft.windowsdesktop.app.runtime.win-x64/$runtime"
    $wv = ($assets.libraries.Keys | Where-Object { $_ -like 'Microsoft.Web.WebView2/*' } | Select-Object -First 1)
    foreach ($dest in @($app,$check)) {
        Copy-Item -LiteralPath 'LICENSE' -Destination $dest
        Copy-Item -LiteralPath "$core/LICENSE.TXT" -Destination "$dest/DotNet-LICENSE.txt"
        Copy-Item -LiteralPath "$core/THIRD-PARTY-NOTICES.TXT" -Destination "$dest/DotNet-THIRD-PARTY-NOTICES.txt"
    }
    Copy-Item -LiteralPath "$desktop/LICENSE" -Destination "$app/WindowsDesktop-LICENSE.txt"
    Copy-Item -LiteralPath "$cache/$wv/NOTICE.txt" -Destination "$app/WebView2-NOTICE.txt"
    Copy-Item -LiteralPath 'docs/使用手册.md','CHANGELOG.md','快速开始.txt' -Destination $app
    Copy-Item -LiteralPath 'docs/异机自测.md' -Destination $check
    if ($LocalSign) {
        & "$PSScriptRoot/sign-local.ps1" -Files @("$app/ProjectVault.exe","$app/ProjectVault.dll","$check/ProjectVault.Check.exe","$check/ProjectVault.Check.dll")
    }
    Push-Location -LiteralPath $run
    try {
        & "$check/ProjectVault.Check.exe" --batch
        if ($LASTEXITCODE -ne 0) { throw 'Check failed.' }
    } finally { Pop-Location }
    foreach ($dest in @($app,$check)) {
        $zip = "$dest.zip"
        [IO.Compression.ZipFile]::CreateFromDirectory($dest,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
        Add-Content -LiteralPath "$run/SHA256SUMS.txt" -Value "$hash  $([IO.Path]::GetFileName($zip))" -Encoding ascii
        Write-Output "Package $zip"
    }
} finally { Pop-Location }

