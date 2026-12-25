$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path .\yt-dlp.exe)) {
    Invoke-WebRequest 'https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe' -OutFile .\yt-dlp.exe
}
if ((Get-FileHash .\yt-dlp.exe).Hash -ne '4ECF269CF8D492DF9A1E5C8B52658A2B531BB18CB7739045229707FA3D8C76B6') {throw 'Invalid engine checksum'}
$refs=@('/nologo','/codepage:65001','/optimize+','/platform:x64','/r:System.Web.dll','/r:System.Windows.Forms.dll','/r:System.Xaml.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll",'/resource:Main.xaml,ui','/resource:yt-dlp.exe,engine')

& "$fx\csc.exe" @refs /win32icon:Clipdock.ico /target:winexe /out:Clipdock.exe Clipdock.cs Engine.cs
if ($LASTEXITCODE) {throw 'Build failed'}
