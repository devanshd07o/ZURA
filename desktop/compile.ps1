$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$b=Join-Path $root '.build'
$dest=Join-Path $b 'lite'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Path $dest -Force|Out-Null
& "$PSScriptRoot\engine.ps1"
Push-Location $PSScriptRoot
try {
  Copy-Item -LiteralPath "$root\LICENSE" -Destination "$dest\LICENSE.txt" -Force
  Copy-Item -LiteralPath 'README.txt','Lucide-LICENSE.txt' -Destination $dest -Force
  & "$fx\csc.exe" /nologo /target:winexe /win32icon:AeroCue.ico /platform:x64 /codepage:65001 /optimize+ "/out:$dest\AeroCue.exe" "/lib:$fx\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Speech.dll,System.Net.Http.dll,Microsoft.CSharp.dll /resource:Bar.xaml,Bar.xaml Dock.cs Bar.cs Voice.cs Actions.cs Companion.cs Glass.cs Online.cs AudioUi.cs Listen.cs Sites.cs Tasks.cs OpenBatch.cs Engine.cs
  if ($LASTEXITCODE -ne 0){throw 'AeroCue compilation failed'}
} finally {Pop-Location}