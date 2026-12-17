$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$b=Join-Path $root '.build'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$PSScriptRoot\compile.ps1"
$zip="$b\AeroCue-Portable.zip"
Compress-Archive -LiteralPath "$b\lite\AeroCue.exe","$b\lite\LICENSE.txt","$b\lite\Lucide-LICENSE.txt","$b\lite\README.txt","$b\lite\engine" -DestinationPath $zip -Force
(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash | Set-Content "$b\lite-hash.txt" -Encoding ascii
& "$fx\csc.exe" /nologo /target:winexe "/win32icon:$PSScriptRoot\AeroCue.ico" /platform:x64 /codepage:65001 /optimize+ "/out:$b\AeroCue-Lite-Setup.exe" /r:System.IO.Compression.dll,System.Windows.Forms.dll,Microsoft.CSharp.dll "/resource:$zip,payload.zip" "/resource:$b\lite-hash.txt,sha256" "$PSScriptRoot\Setup.cs"
if ($LASTEXITCODE -ne 0){throw 'Setup compilation failed'}