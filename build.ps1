param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$libs=@('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object {"/r:$fx\WPF\$_.dll"}
$extra=@('/r:System.Xaml.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Security.dll','/r:System.Runtime.Serialization.dll','/r:System.Net.Http.dll','/r:System.Web.Extensions.dll')
if ($Test) { $build=@('/target:exe','/define:TEST','/out:Check.exe','Check.cs','/main:Check') }
else { $build=@('/target:winexe','/out:QingDan.exe','/win32icon:app.ico') }
& "$fx\csc.exe" /nologo /utf8output /codepage:65001 /optimize+ /platform:anycpu @libs @extra @build /resource:Style.xaml,Style.xaml Core.cs UI.cs App.cs Editor.cs Paper.cs Sections.cs Journal.cs Favorites.cs Desktop.cs
if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
if ($Test) {& ".\Check.exe"; exit $LASTEXITCODE}
