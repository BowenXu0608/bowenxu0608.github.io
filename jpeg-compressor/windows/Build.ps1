[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $EncoderSource,
    [Parameter(Mandatory)] [string] $WixRoot,
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [string] $MingwCompiler
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $EncoderSource).Path
$wix = (Resolve-Path -LiteralPath $WixRoot).Path
$output = [System.IO.Path]::GetFullPath($OutputDirectory)
$payload = Join-Path $output 'payload'
New-Item -ItemType Directory -Path $payload -Force | Out-Null

function Invoke-BuildTool([string] $Tool, [string[]] $Arguments) {
    & $Tool @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Tool failed with exit code $LASTEXITCODE" }
}

$csc = Join-Path ([System.Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
}

$encoder = Join-Path $payload 'JpegEncoder.exe'
$application = Join-Path $payload 'JPEGCompressor.exe'
$object = Join-Path $output 'encoder.obj'
$license = Join-Path $payload 'LICENSE.txt'
$licenseRtf = Join-Path $output 'license.rtf'
$wixObject = Join-Path $output 'setup.wixobj'
$installer = Join-Path $output 'BMP-to-JPEG-Compressor-Setup-1.0.0-x64.msi'

$encoderSourceFile = Join-Path $source 'main.cpp'
if ($MingwCompiler) {
    $compiler = (Resolve-Path -LiteralPath $MingwCompiler).Path
    Invoke-BuildTool $compiler @('-O2', '-std=c++17', '-static', $encoderSourceFile, '-o', $encoder)
} else {
    if ($env:VSCMD_ARG_TGT_ARCH -notin @('x64', 'amd64')) {
        throw 'Run this script from an x64 Visual Studio Developer PowerShell.'
    }
    $cl = (Get-Command cl.exe).Source
    Invoke-BuildTool $cl @('/nologo', '/EHsc', '/O2', '/MT', '/source-charset:.936', "/Fo:$object", "/Fe:$encoder", $encoderSourceFile)
}
Invoke-BuildTool $csc @('/nologo', '/codepage:65001', '/target:winexe', '/platform:x64', '/optimize+',
    '/reference:System.Windows.Forms.dll', '/reference:System.Drawing.dll', "/out:$application", (Join-Path $PSScriptRoot 'DesktopCompressor.cs'))

Copy-Item -LiteralPath (Join-Path $source 'LICENSE') -Destination $license
$rtfText = (Get-Content -LiteralPath $license -Raw).Replace('\', '\\').Replace('{', '\{').Replace('}', '\}')
$rtfText = $rtfText -replace '\r?\n', '\par '
Set-Content -LiteralPath $licenseRtf -Encoding Ascii -Value ('{\rtf1\ansi ' + $rtfText + '}')
Invoke-BuildTool (Join-Path $wix 'candle.exe') @('-nologo', '-arch', 'x64', "-dPayload=$payload", "-dLicenseRtf=$licenseRtf",
    '-out', $wixObject, (Join-Path $PSScriptRoot 'Setup.wxs'))
Invoke-BuildTool (Join-Path $wix 'light.exe') @('-nologo', '-ext', 'WixUIExtension', '-cultures:en-us',
    '-out', $installer, $wixObject)
Get-Item -LiteralPath $installer
