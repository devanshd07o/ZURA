$ErrorActionPreference='Stop'
$base=Split-Path -Parent $PSScriptRoot
$build=Join-Path $base '.build'
$engine=Join-Path $build 'lite\engine'
$zip=Join-Path $build 'embed.zip'
New-Item -ItemType Directory -Path $engine -Force | Out-Null
if(!(Test-Path -LiteralPath $zip)){
    Invoke-WebRequest 'https://www.python.org/ftp/python/3.13.17/python-3.13.17-embed-amd64.zip' -OutFile $zip
}
if((Get-FileHash -LiteralPath $zip).Hash -ne '9E35319BFFEDAB8B36AD44D8F377CB4F1733BCEC257A0B6D04D94F01486DDB38'){throw 'Check the Python 3.13.17 embed archive'}
if(!(Test-Path "$engine\python313.dll")){Expand-Archive -LiteralPath $zip -DestinationPath $engine -Force}
@('python313.zip','.') | Set-Content -Path "$engine\python313._pth" -Encoding ascii
Copy-Item -LiteralPath "$PSScriptRoot\bridge.py" -Destination $engine -Force
foreach($part in @('__init__','_win32','instant','platforms','draw','open_links','tlds','commands','types','config','act/__init__','act/keys','act/mapping','act/events','act/windows','providers/__init__','providers/base','decide/__init__','decide/base','decide/local','safety/__init__','safety/gate','safety/killswitch','safety/terminal')){
    $out=Join-Path $engine "freefall\$part.py"
    New-Item -ItemType Directory -Path (Split-Path -Parent $out) -Force | Out-Null
    Copy-Item -LiteralPath "$base\src\freefall\$part.py" -Destination $out -Force
}
