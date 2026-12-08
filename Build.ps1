param([string]$OutputPath = (Join-Path $PSScriptRoot 'DesktopCompanion.exe'))
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$output = $OutputPath
$references = @(
    (Join-Path $wpf 'PresentationCore.dll')
    (Join-Path $wpf 'PresentationFramework.dll')
    (Join-Path $wpf 'WindowsBase.dll')
    (Join-Path $framework 'System.Xaml.dll')
    (Join-Path $framework 'System.Windows.Forms.dll')
    (Join-Path $framework 'System.Drawing.dll')
)
$arguments = $references | ForEach-Object { "/reference:$_" }
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /optimize+ "/out:$output" @arguments (Join-Path $PSScriptRoot 'Companion.cs')
if ($LASTEXITCODE -ne 0) { throw 'Companion build failed.' }
Write-Output $output
