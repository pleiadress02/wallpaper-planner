# 배경화면 플래너

윈도우 배경화면에 깔리는 월간 달력. 바탕화면 아이콘 뒤에 있고, 그 자리에서 날짜마다 할 일을 5개까지 적는다.

## 쓰는 법

1. 압축을 풀어 `WallpaperPlanner.exe`를 계속 둘 폴더에 옮기고 실행한다. 안내 창이 뜨고 달력은 바탕화면에 깔린다. 서명이 없는 파일이라 경고가 뜨면 "추가 정보 → 실행"을 누른다.
2. 날짜 칸의 빈 곳을 더블클릭하거나 Ctrl+Alt+P를 누르면 편집이 시작된다.
3. 날짜 칸을 누르면 새 할 일, Enter로 다음 할 일, 체크박스로 완료, ×나 빈 칸에서 Backspace로 삭제.
4. Esc나 바깥 클릭으로 끝낸다.

밝은 테마, 시작할 때 실행, 종료는 작업 표시줄 오른쪽 달력 아이콘을 우클릭하면 나온다.

## 저장 위치

`%APPDATA%\WallpaperPlanner\planner.json`. 직전 내용은 `planner.json.bak`에 있다. 적은 내용은 인터넷으로 보내지 않는다. 인터넷은 새 버전을 확인하고 받을 때만 쓴다.

지우려면 트레이 메뉴에서 "윈도우 시작할 때 실행"을 끄고 종료한 뒤 exe와 위 폴더, `%LOCALAPPDATA%\WallpaperPlanner`를 지운다.

## 업데이트

켜질 때와 3시간마다 이 저장소의 [최신 배포본](https://github.com/pleiadress02/wallpaper-planner/releases/latest)을 확인해서 스스로 바뀐다. 바로 바꾸려면 트레이 메뉴의 "업데이트 확인"을 누른다.

배포하려면 `src/Planner.App/Planner.App.csproj`의 `<Version>`을 올려 main에 올린다. 나머지는 `.github/workflows/release.yml`이 한다.

## 개발

```bash
dotnet test
```
```bash
node --test tests/ui/*.test.mjs
```
```bash
dotnet publish src/Planner.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist
```

글꼴은 Pretendard(SIL OFL 1.1, `src/ui/fonts/LICENSE.txt`).
