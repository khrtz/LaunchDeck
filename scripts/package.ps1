param([Parameter(Mandatory)][string]$InnoCompiler)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'LaunchDeck.csproj'
$artifacts = Join-Path $root '.artifacts'
$setup = Join-Path $artifacts 'LaunchDeck-Setup-win-x64.exe'
$staging = Join-Path $artifacts ([guid]::NewGuid().ToString('N'))
$publish = Join-Path $staging 'win-x64'
$compiler = (Resolve-Path -LiteralPath $InnoCompiler).ProviderPath
$version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version

try {
    dotnet publish $project -c Release -r win-x64 --self-contained true -p:DebugType=none -o $publish
    if ($LASTEXITCODE -ne 0) { throw "Publish failed ($LASTEXITCODE)" }

    & $compiler "/DAppVersion=$version" "/DPublishDir=$publish" "/O$artifacts" (Join-Path $root 'installer\LaunchDeck.iss')
    if ($LASTEXITCODE -ne 0) { throw "Installer build failed ($LASTEXITCODE)" }

    $portable = Join-Path $artifacts 'LaunchDeck-Portable-win-x64.zip'
    Compress-Archive -Path (Join-Path $publish '*') -DestinationPath $portable -Force
    $hashes = foreach ($file in @($setup, $portable)) {
        $hash = Get-FileHash -LiteralPath $file -Algorithm SHA256
        '{0}  {1}' -f $hash.Hash.ToLowerInvariant(), (Split-Path -Leaf $file)
    }
    $hashes | Set-Content -LiteralPath (Join-Path $artifacts 'SHA256SUMS.txt') -Encoding ascii
}
finally {
    if (Test-Path -LiteralPath $staging) {
        $resolved = (Resolve-Path -LiteralPath $staging).ProviderPath
        if ($resolved -eq $staging -and $resolved.StartsWith($artifacts + '\', [StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
