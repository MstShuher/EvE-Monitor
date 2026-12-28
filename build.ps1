# Сборка EvE Monitor: остановить запущенную программу, собрать все .cs из папки src, запустить.
# Нужен только .NET Framework 4 (уже есть в Windows 10/11), Visual Studio не нужна.
$ErrorActionPreference = 'Stop'
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $dir 'src'
$exe = Join-Path $dir 'EvE Monitor.exe'
Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -eq $exe } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
Start-Sleep -Milliseconds 800
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$speech = Get-ChildItem 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Speech' -Recurse -Filter System.Speech.dll | Select-Object -First 1 -ExpandProperty FullName
$files = (Get-ChildItem $src -Filter *.cs).FullName
& $csc /nologo /target:winexe /optimize /codepage:65001 "/win32icon:$src\radar.ico" "/out:$exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.dll /r:System.Web.Extensions.dll "/r:$speech" $files
if ($LASTEXITCODE -ne 0) { Write-Host ''; Write-Host 'ОШИБКА СБОРКИ' -ForegroundColor Red; Read-Host 'Enter - закрыть'; exit 1 }
Write-Host 'Собрано: EvE Monitor.exe' -ForegroundColor Green
if (-not (Test-Path (Join-Path $dir 'tesseract\tesseract.exe'))) { Write-Host 'Нет папки tesseract - сначала запустите setup-tesseract.bat' -ForegroundColor Yellow; Read-Host 'Enter - закрыть'; exit 0 }
Start-Process -FilePath $exe -WorkingDirectory $dir