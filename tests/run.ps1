param([switch]$UI)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
./build.ps1
New-Item -ItemType Directory -Force .research/test | Out-Null
Copy-Item -Recurse -Force Slate-v0.7.1/* .research/test
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /define:TEST_BUILD /target:winexe /codepage:65001 /out:.research\test\Slate.Read.exe /platform:x64 src\Share.cs
if ($LASTEXITCODE) { throw "Reader compilation failed" }
& $csc /nologo /define:TEST_BUILD /main:Slate /win32icon:.research\Slate.ico /codepage:65001 /target:winexe /platform:x64 /out:.research\test\Preview.exe /r:Microsoft.CSharp.dll,System.Management.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll,.research\test\Microsoft.Web.WebView2.Core.dll,.research\test\Microsoft.Web.WebView2.WinForms.dll /resource:src\index.html,index /resource:src\style.css,style /resource:src\app.js,app /resource:src\editor.js,editor /resource:src\cpu.js,cpu /resource:src\settings.js,settings src\*.cs tests\Preview.cs
if ($LASTEXITCODE) { throw "Preview compilation failed" }

& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:exe /platform:x64 /define:TEST_BUILD /main:Checks /out:.research\test\Checks.exe /r:Microsoft.CSharp.dll,System.Management.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll,.research\test\Microsoft.Web.WebView2.Core.dll,.research\test\Microsoft.Web.WebView2.WinForms.dll src\*.cs tests\Preview.cs tests\Checks.cs
if ($LASTEXITCODE) { throw "Test compilation failed" }
try {
    ./.research\test/Checks.exe
    if ($LASTEXITCODE) { throw "Checks failed" }
} finally { Remove-Item -LiteralPath ./.research\test/Checks.exe }
node tests/curves.js
if ($LASTEXITCODE) { throw "Curve tests failed" }


if ($UI) {
    $work = (New-Item -ItemType Directory -Force ".research/test/run-$([Guid]::NewGuid())").FullName
    $p = Start-Process -FilePath (Resolve-Path .research/test/Preview.exe) -ArgumentList "--tray" -WorkingDirectory $work -PassThru -WindowStyle Hidden
    if (!$p.WaitForExit(120000)) { throw "Preview timed out" }
    if (Test-Path "$work/smoke.error") { throw (Get-Content "$work/smoke.error" -Raw) }
    $lines = Get-Content "$work/smoke.log"
    $lines
    if (@($lines | Where-Object { $_.StartsWith('[') -and $_.EndsWith(',0,[]]') }).Count -ne 7 -or
        @($lines | Where-Object { $_.StartsWith('English [') -and $_.EndsWith(',[],0,[]]') }).Count -ne 7 -or
        $lines -notcontains 'tray sampled without window' -or
        $lines -notcontains 'dialog [true,true,true] true true' -or
        $lines -notcontains 'languages [true,true,true,true]' -or
        $lines -notcontains 'battery [true,true]' -or
        $lines -notcontains 'boot [true,true,true]' -or
        $lines -notcontains 'restart true true' -or
        $lines -notcontains 'compatibility true' -or
        $lines -notcontains 'profiles [true,true,true,true,true,true,true]' -or
        $lines -notcontains 'startup [true,true,true]' -or
        $lines -notcontains 'editor [true,true,true,true,true,true]' -or
        $lines -notcontains 'power [true,true,true,true]' -or
        !($lines -match '^reconnected ([2-9]|[1-9][0-9]+)$')) { throw "Preview checks failed" }
    Write-Output "Screenshots in $work"
}
