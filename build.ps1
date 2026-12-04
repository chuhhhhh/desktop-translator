$ErrorActionPreference = 'Stop'

$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET'
$compilers = @(
    (Join-Path $frameworkRoot 'Framework64\v4.0.30319\csc.exe')
    (Join-Path $frameworkRoot 'Framework\v4.0.30319\csc.exe')
)
$compiler = $compilers | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (!$compiler) {
    throw 'Install .NET Framework 4.8 to build Desktop Translator.'
}

$source = Join-Path $PSScriptRoot 'src'
$destination = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$executable = Join-Path $destination 'DesktopTranslator.exe'

$compilerArguments = @(
    '/nologo'
    '/target:winexe'
    '/optimize+'
    '/codepage:65001'
    "/out:$executable"
    ('/win32icon:' + (Join-Path $source 'DesktopTranslator.ico'))
    ('/win32manifest:' + (Join-Path $source 'DesktopTranslator.manifest'))
    '/r:System.Windows.Forms.dll'
    '/r:System.Drawing.dll'
    '/r:System.Net.Http.dll'
    '/r:System.Web.Extensions.dll'
    '/r:System.Security.dll'
    (Join-Path $source 'DesktopTranslator.cs')
    (Join-Path $source 'BaiduTranslation.cs')
    (Join-Path $source 'BaiduSettingsDialog.cs')
)

& $compiler @compilerArguments
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE."
}

Write-Output "Built $executable"
