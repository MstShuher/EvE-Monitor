# Подготовка папки tesseract рядом с программой.
# 1) Копирует установленный Tesseract 5.x (установщик UB Mannheim) в .\tesseract
# 2) Скачивает языковые модели: rus (tessdata_best), rusf / eng / engf (tessdata_fast)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$dst = Join-Path $dir 'tesseract'
$inst = @("$env:ProgramFiles\Tesseract-OCR", "${env:ProgramFiles(x86)}\Tesseract-OCR", "$env:LOCALAPPDATA\Programs\Tesseract-OCR") | Where-Object { Test-Path (Join-Path $_ 'tesseract.exe') } | Select-Object -First 1
if (-not (Test-Path (Join-Path $dst 'tesseract.exe'))) {
    if (-not $inst) {
        Write-Host 'Tesseract не установлен.' -ForegroundColor Yellow
        Write-Host 'Скачайте установщик Windows (64 bit) отсюда и установите, потом запустите этот скрипт снова:'
        Write-Host '  https://github.com/UB-Mannheim/tesseract/wiki'
        Start-Process 'https://github.com/UB-Mannheim/tesseract/wiki'
        Read-Host 'Enter - закрыть'; exit 1
    }
    Write-Host "Копирую $inst -> $dst"
    New-Item $dst -ItemType Directory -Force | Out-Null
    Copy-Item (Join-Path $inst '*') $dst -Recurse -Force
}
$td = Join-Path $dst 'tessdata'; New-Item $td -ItemType Directory -Force | Out-Null
$models = [ordered]@{
    'rus.traineddata'  = 'https://github.com/tesseract-ocr/tessdata_best/raw/main/rus.traineddata'
    'rusf.traineddata' = 'https://github.com/tesseract-ocr/tessdata_fast/raw/main/rus.traineddata'
    'eng.traineddata'  = 'https://github.com/tesseract-ocr/tessdata_fast/raw/main/eng.traineddata'
    'engf.traineddata' = 'https://github.com/tesseract-ocr/tessdata_fast/raw/main/eng.traineddata'
}
foreach ($m in $models.Keys) {
    $f = Join-Path $td $m
    if (Test-Path $f) { Write-Host "есть: $m"; continue }
    Write-Host "скачиваю: $m"
    Invoke-WebRequest $models[$m] -OutFile $f -UseBasicParsing
}
Write-Host 'Готово. Теперь запустите build.bat' -ForegroundColor Green
Read-Host 'Enter - закрыть'