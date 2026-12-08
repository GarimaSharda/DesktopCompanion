$ErrorActionPreference = 'Stop'
$payloadPath = Join-Path ([IO.Path]::GetTempPath()) ("Garima-" + [Guid]::NewGuid() + ".exe")
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output = Join-Path $PSScriptRoot 'GarimaSetup.exe'
try {
    $companion = & (Join-Path $PSScriptRoot 'Build.ps1') -OutputPath $payloadPath
    & $compiler /nologo /target:winexe /optimize+ /reference:Microsoft.CSharp.dll "/resource:$companion,Garima.exe" "/out:$output" (Join-Path $PSScriptRoot 'Setup.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Garima installer build failed.' }
} finally {
    if (Test-Path -LiteralPath $payloadPath) { Remove-Item -LiteralPath $payloadPath }
}
Write-Output $output
