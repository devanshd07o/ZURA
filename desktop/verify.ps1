$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$b=Join-Path $root '.build'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
Push-Location $PSScriptRoot
try {
    & "$PSScriptRoot\package.ps1"
    & "$fx\csc.exe" /nologo /codepage:65001 "/out:$b\NetworkTest.exe" /r:System.Web.Extensions.dll,System.Net.Http.dll,Microsoft.CSharp.dll Online.cs TestOnline.cs
    if($LASTEXITCODE){throw 'Online test compilation failed'}
    & "$b\NetworkTest.exe"
    if($LASTEXITCODE){throw 'Online tests failed'}
    & "$fx\csc.exe" /nologo /codepage:65001 "/out:$b\Check.exe" "/lib:$fx\WPF" /r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll Actions.cs Sites.cs OpenBatch.cs Voice.cs TestActions.cs
    if($LASTEXITCODE){throw 'Action test compilation failed'}
    & "$b\Check.exe" $b
    if($LASTEXITCODE){throw 'Action tests failed'}
    $test=(& "$b\AeroCue-Lite-Setup.exe" --verify-package $b | Out-String).Trim()
    if($LASTEXITCODE -or !$test){throw 'Test extraction failed'}
    if((Get-FileHash "$test\AeroCue.exe").Hash -ne (Get-FileHash "$b\lite\AeroCue.exe").Hash){throw 'Package mismatch'}
    foreach($arg in @('--ui-check','--speech-check','--motion-check','--engine-check')){
        & "$test\AeroCue.exe" $arg 2>&1 | Out-String
        if($LASTEXITCODE){throw "$arg failed"}
        Write-Output "$arg passed"
    }
    & "$test\AeroCue.exe" --test-render $b 2>&1 | Out-String
    if($LASTEXITCODE){throw 'Screen rendering failed'}
    Write-Output "Passed. Extracted at $test"
} finally {Pop-Location}
