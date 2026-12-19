$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force .research,Slate-v0.7.2 | Out-Null
function Get-PanelPackage($name,$folder,$url,$hash) {
    $file = ".research/$name.zip"
    if (!(Test-Path $file)) { Invoke-WebRequest -Uri $url -OutFile $file -MaximumRedirection 8 }
    if ((Get-FileHash $file).Hash -ne $hash) { throw "SHA256 mismatch: $file" }
    if (!(Test-Path ".research/$folder")) { Expand-Archive $file ".research/$folder" }
}
Get-PanelPackage web wv https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.3537.50/microsoft.web.webview2.1.0.3537.50.nupkg 5EA526BBD728ADDA0DA4D31219267E96460494A427E4894C4E09D9F320F4B9AA
Get-PanelPackage modules mod https://github.com/namazso/PawnIO.Modules/releases/download/0.2.12/release_0_2_12.zip 09698897CE19B92F1043A2E322CFCF0B1FE823E0B576971B178A65244FB0AF9D
Copy-Item .research/wv/lib/net462/*Core.dll,.research/wv/lib/net462/*WinForms.dll,.research/wv/runtimes/win-x64/native/WebView2Loader.dll,.research/wv/LICENSE.txt,.research/wv/NOTICE.txt,.research/mod/COPYING,.research/mod/IntelMSR.bin,.research/mod/LpcACPIEC.bin,tools/mcp_server.py,LICENSE,THIRD_PARTY.md,README.md,README.en.md,RELEASE-v0.7.2.md,ARCHITECTURE.md Slate-v0.7.2\
Copy-Item -Recurse -Force docs Slate-v0.7.2/
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
./tools/icon.ps1
& $csc /nologo /main:Slate /win32manifest:src\Slate.manifest /win32icon:.research\Slate.ico /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:Slate-v0.7.2\Slate.exe /r:Microsoft.CSharp.dll,System.Management.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll,Slate-v0.7.2\Microsoft.Web.WebView2.Core.dll,Slate-v0.7.2\Microsoft.Web.WebView2.WinForms.dll /resource:src\index.html,index /resource:src\style.css,style /resource:src\app.js,app /resource:src\editor.js,editor /resource:src\cpu.js,cpu /resource:src\settings.js,settings src\*.cs
if ($LASTEXITCODE) { throw "Build failed" }




& $csc /nologo /target:winexe /codepage:65001 /out:Slate-v0.7.2\Slate.Read.exe /platform:x64 src\Share.cs
if ($LASTEXITCODE) { throw "Reader compilation failed" }

