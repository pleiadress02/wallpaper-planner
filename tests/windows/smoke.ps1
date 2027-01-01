# 실제 윈도우에서 exe를 켜고, 할 일을 적고, 새 버전으로 스스로 바뀌는지 본다.
param([string]$Exe, [string]$NextExe)
$ErrorActionPreference = 'Stop'
$data = "$env:APPDATA\WallpaperPlanner"
$log = "$data\planner.log"
$work = Join-Path ([IO.Path]::GetTempPath()) "smoke-$PID"
$site = "$work\site"
New-Item -ItemType Directory $site | Out-Null
$app = "$work\WallpaperPlanner.exe"
Copy-Item $Exe $app

function Read-Log { if (Test-Path $log) { Get-Content $log -Raw } else { '' } }
function Report($level, $title, $text) {
    $line = ($text -replace '%', '%25' -replace "`r", '' -replace "`n", '%0A')
    Write-Output "::$level title=$title::$line"
}
function Wait-For($what, [scriptblock]$test, $seconds) {
    $until = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $until) { if (& $test) { Write-Output "OK: $what"; return }; Start-Sleep -Milliseconds 500 }
    Report 'error' $what (Read-Log)
    throw "실패: $what"
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Mouse {
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, uint x, uint y, uint d, UIntPtr e);
    public static void DoubleClick(int x, int y) {
        SetCursorPos(x, y);
        for (int i = 0; i < 2; i++) { mouse_event(2, 0, 0, 0, UIntPtr.Zero); mouse_event(4, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(80); }
    }
}
'@

# 업데이트 확인은 켜지고 15초 뒤라서, 그동안 적기 시험을 하도록 새 버전은 나중에 올린다.
$server = Start-Process python -ArgumentList '-m', 'http.server', '8765', '--bind', '127.0.0.1', '--directory', $site -PassThru -WindowStyle Hidden
$env:WALLPAPER_PLANNER_UPDATE_URL = 'http://127.0.0.1:8765/'
try {
    (New-Object -ComObject Shell.Application).MinimizeAll()
    Start-Process $app -ArgumentList '--autostart'
    Wait-For '배경 화면이 뜬다' { (Read-Log) -match '화면 준비됨: wallpaper' } 60
    Wait-For '편집 화면이 준비된다' { (Read-Log) -match '화면 준비됨: edit' } 30
    Start-Sleep 2

    $area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    [Mouse]::DoubleClick($area.X + [int]($area.Width * 0.75), $area.Y + [int]($area.Height * 0.55))
    Wait-For '더블클릭하면 편집이 시작된다' { (Read-Log) -match '편집 시작' } 10
    Start-Sleep 1
    [System.Windows.Forms.SendKeys]::SendWait('first{ENTER}second')
    Start-Sleep 1
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    Wait-For 'Esc로 편집이 끝난다' { (Read-Log) -match '편집 끝' } 10
    Wait-For '적은 내용이 저장된다' {
        (Test-Path "$data\planner.json") -and ((Get-Content "$data\planner.json" -Raw) -match '"first".*"second"')
    } 10

    Copy-Item $NextExe "$site\WallpaperPlanner.exe"
    $hash = (Get-FileHash $NextExe -Algorithm SHA256).Hash
    Set-Content "$site\version.json" "{`"version`":`"99.0.0`",`"sha256`":`"$hash`"}"
    # 첫 확인을 이미 지나쳤을 수 있어서 다시 켠다.
    Report 'notice' '첫 실행 기록' (Read-Log)
    Get-Process WallpaperPlanner | Stop-Process -Force
    Start-Sleep 2
    Start-Process $app -ArgumentList '--autostart'
    Wait-For '새 버전으로 스스로 바뀐다' { (Read-Log) -match '버전 99\.0\.0 시작' } 90
    Wait-For '새 버전의 달력이 뜬다' { (Read-Log) -match '화면 준비됨: wallpaper' } 60
    if ((Get-Content "$data\planner.json" -Raw) -notmatch '"first".*"second"') { throw '업데이트 뒤 내용이 사라졌다' }
    Report 'notice' '업데이트 뒤 기록' (Read-Log)
}
finally {
    Get-Process WallpaperPlanner -ErrorAction SilentlyContinue | Stop-Process -Force
    Stop-Process $server -ErrorAction SilentlyContinue
}
