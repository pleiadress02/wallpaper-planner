# 배경화면 플래너 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

> **2027-01-02 변경:** 시험판 확인 뒤 화면이 월간 달력으로 바뀌었다. Task 1은 끝났고 Task 2~6은 아래로 대신한다. 동작은 설계 문서가 기준이다.
>
> - **A 달력 규칙** `src/ui/model.js`: `MAX_TODOS=5`, `dateKey(date)`, `monthGrid(year, month)`, `todos(doc,key)`, `insertTodo`, `setText`, `toggle`, `removeTodo`, `clean(doc)`. 문서는 `{version:1, days:{"2027-01-02":[{id,text,done}]}}`.
> - **B 달력 화면** `src/ui/{index.html,style.css,view.js}`. 메시지: 화면→호스트 `ready`, `save{doc}`, `endEdit`. 호스트→화면 `init{mode,doc,theme,panel}`, `state{doc}`, `layout{panel}`, `theme{theme}`, `beginEdit{x,y}`, `ended`. 좌표는 실제 픽셀이고 화면이 `devicePixelRatio`로 나눈다.
> - **C 저장** `PlannerStore`, `PlannerSettings`, `DocumentHub`. 테스트는 아래 Task 4, 5의 값 그대로.
> - **D 아이콘 자리** `PanelLayout.ReservedWidth(icons, spacingX, workArea)`, `IconWatcher`.
> - **E 연결** `AppController`, 트레이, 복구. 시험판 파일은 지운다.

**Goal:** 바탕화면 아이콘 뒤에 깔리고 그 자리에서 수정되는 윈도우 플래너를 exe 하나로 만든다.

**Architecture:** 배경 창은 아이콘 뒤에 계속 붙어 있고, 편집 창은 플래너 영역에만 겹쳐 뜬다. 두 창이 같은 HTML 화면을 쓰고, C# 쪽이 문서 원본을 들고 저장과 동기화를 맡는다. 플래너 규칙은 화면과 분리된 순수 함수로 둔다.

**Tech Stack:** .NET 10 WinForms, Microsoft.Web.WebView2, 프레임워크 없는 HTML/CSS/JS, xUnit, node:test, Playwright(미리 설치된 것)

**Spec:** `docs/superpowers/specs/2027-01-01-wallpaper-planner-design.md`

## Global Constraints

- 윈도우 10 22H2 이상, 윈도우 11, x64. 관리자 권한을 요구하지 않는다.
- 탐색기 프로세스의 메모리를 읽거나 쓰지 않는다 (`VirtualAllocEx`, `ReadProcessMemory` 금지).
- 프로그램은 네트워크 요청을 하지 않는다. 글꼴도 시스템 글꼴을 쓴다.
- 저장 위치는 `%APPDATA%\WallpaperPlanner\`, 단축키는 Ctrl+Alt+P, 저장 지연은 300ms.
- 시간표는 08~22시, 한 주는 월요일 시작.
- 화면 문구는 한국어.

## Review Focus

1. 한글 조합 중 Enter/Esc: 할 일이 두 번 추가되거나 편집이 닫히면 안 된다. (Task 3)
2. PC를 며칠 껐다 켜거나 절전에서 깨어남: 밀린 할 일이 한 번만, 빠짐없이 오늘로 온다. (Task 2)
3. 저장 파일이 깨짐: 백업으로 열리고 깨진 파일도 남는다. (Task 4)
4. 편집 중 탐색기 재시작이나 해상도 변경: 입력하던 글이 남는다. (Task 5)
5. 할 일 30개나 아주 긴 글: 다른 영역을 밀어내지 않는다. (Task 3)

## 파일 구조

```
src/Planner.Core/        윈도우 없이 테스트되는 C# 코드 (net10.0)
  PlannerStore.cs          문서 저장, 백업, 복구
  PlannerSettings.cs       배경, 아이콘 자리, 자동 실행 설정
  DoubleClickDetector.cs   마우스 누름 두 번을 더블클릭으로 판정
  PanelLayout.cs           편집 창 위치 계산
src/Planner.App/         윈도우 전용 (net10.0-windows)
  NativeMethods.cs         Win32 선언
  DesktopLayer.cs          아이콘 뒤에 붙이기
  DesktopClickWatcher.cs   바탕화면 빈 곳 더블클릭 감지
  PlannerWebView.cs        WebView2 준비, 메시지 주고받기
  WallpaperForm.cs  EditForm.cs  TrayMenu.cs  FullscreenWatcher.cs
  AppController.cs         전체 흐름, 문서 원본 보관
  Program.cs
src/ui/                  index.html  style.css  model.js  view.js  bridge.js
tests/Planner.Core.Tests/    tests/ui/model.test.mjs    tests/ui/view.test.mjs
```

---

### Task 1: 배경에 붙는 시험판

가장 불확실한 부분이라 먼저 만든다. 화면은 날짜와 입력칸 하나뿐이다.

**Files:** Create `WallpaperPlanner.sln`, 두 csproj, `NativeMethods.cs`, `DesktopLayer.cs`, `DesktopClickWatcher.cs`, `WallpaperForm.cs`, `EditForm.cs`, `Program.cs`, `DoubleClickDetector.cs`, `PanelLayout.cs`; Test `tests/Planner.Core.Tests/{DoubleClickDetectorTests,PanelLayoutTests}.cs`

**Interfaces — Produces:**
- `DesktopLayer.Attach(IntPtr hwnd, Rectangle screenBounds) : bool`
- `DesktopClickWatcher : IDisposable`, `event Action<Point> EmptyDesktopDoubleClicked` (화면 좌표)
- `DoubleClickDetector(int maxMs, int maxDx, int maxDy)`, `bool OnDown(int x, int y, long timeMs)`
- `PanelLayout.PanelBounds(Rectangle workArea, int iconColumns, double scale) : Rectangle`
- `EditForm.BeginEdit(Rectangle monitor, Rectangle panel, Point? at)`, `event Action EditEnded`

- [ ] **Step 1:** `apt-get install -y dotnet-sdk-10.0`, 솔루션과 프로젝트 생성. App csproj에 `EnableWindowsTargeting=true`, `ApplicationHighDpiMode=PerMonitorV2`.
- [ ] **Step 2: 실패하는 테스트 작성**

```csharp
var d = new DoubleClickDetector(500, 4, 4);
Assert.False(d.OnDown(100, 100, 0));
Assert.True(d.OnDown(102, 101, 300));
Assert.False(d.OnDown(102, 101, 400));   // 세 번째 누름은 새로 센다
// 501ms 뒤, 또는 5px 떨어진 두 번째 누름은 False

// 아이콘 한 줄 = 배율 1.0에서 100px, 아이콘 자리가 있으면 여백 10px 추가
Assert.Equal(new Rectangle(110, 0, 1810, 1040),
    PanelLayout.PanelBounds(new Rectangle(0, 0, 1920, 1040), 1, 1.0));
Assert.Equal(new Rectangle(0, 0, 1920, 1040),
    PanelLayout.PanelBounds(new Rectangle(0, 0, 1920, 1040), 0, 1.0));
Assert.Equal(new Rectangle(315, 0, 2245, 1400),
    PanelLayout.PanelBounds(new Rectangle(0, 0, 2560, 1400), 2, 1.5));
```

- [ ] **Step 3:** `dotnet test` 실행, 컴파일 실패 확인. 두 클래스를 구현하고 다시 실행해 통과 확인.
- [ ] **Step 4: `DesktopLayer.Attach` 구현.** 순서가 정해져 있다.
  1. `Progman`을 찾아 `SendMessageTimeout(progman, 0x052C, 0xD, 0x1, SMTO_NORMAL, 1000)`.
  2. `Progman`에 `WS_EX_NOREDIRECTIONBITMAP`(0x00200000)이 있으면 새 구조다. 창에 `WS_CHILD`와 `WS_EX_LAYERED`(알파 255)를 준 뒤 `SetParent(hwnd, progman)`, Z 순서는 `SHELLDLL_DefView` 바로 아래. `Progman`의 자식 `WorkerW`는 맨 아래로 보낸다.
  3. 없으면 옛 구조다. `SHELLDLL_DefView`를 자식으로 둔 최상위 창의 다음 `WorkerW`에 `SetParent`.
  4. 화면 좌표를 부모 기준으로 바꿔 배치한다 (`MapWindowPoints`). 왼쪽에 보조 모니터가 있으면 좌표가 음수라 필요하다.
- [ ] **Step 5: `DesktopClickWatcher` 구현.** `WH_MOUSE_LL` 훅에서 누름을 감지기에 넘긴다. 더블클릭이면 훅 밖에서(`BeginInvoke`) `WindowFromPoint`의 클래스가 `SysListView32`이고 부모가 `SHELLDLL_DefView`인지, `LVM_GETSELECTEDCOUNT`(0x1032)가 0인지 확인한다. 둘 다 맞으면 빈 곳이다.
- [ ] **Step 6: 두 창 구현.** `EditForm`은 `WS_EX_TOOLWINDOW`, 작업 표시줄에 안 뜬다. 창 크기는 panel, 안쪽 WebView2는 모니터 전체 크기에 위치는 `(monitor.X - panel.X, monitor.Y - panel.Y)`. 이러면 두 창의 그림이 픽셀 단위로 겹친다. `Deactivate`와 Esc에서 `EditEnded`.
- [ ] **Step 7:** `dotnet publish src/Planner.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist`. `dist/WallpaperPlanner.exe`가 생기면 성공.
- [ ] **Step 8:** 커밋 후 사용자에게 exe를 보내 확인받는다: 아이콘 뒤에 깔리는가, 아이콘이 눌리는가, 빈 곳 더블클릭으로 편집되는가, 한글이 써지는가, 전환할 때 튀는가, 종료하면 원래 배경이 돌아오는가. 윈도우 버전(`winver`)도 받는다. 답을 기다리는 동안 Task 2~4를 진행한다.

### Task 2: 플래너 규칙

**Files:** Create `src/ui/model.js`; Test `tests/ui/model.test.mjs`

**Interfaces — Produces:** 모든 함수는 새 문서를 돌려주고 원본을 바꾸지 않는다.
- 문서: `{version:1, days:{"2027-01-01":{todos:[{id,text,done}], schedule:{"9":"팀플"}}}, weekly:{"5":{"9":"수업"}}, memo:""}` (weekly 키는 `Date.getDay()` 값)
- `emptyDoc()`, `dateKey(date)` (현지 시간), `weekOf(key) → string[7]`, `remaining(doc,key) → number`
- `addTodo(doc,key,text)`, `updateTodo(doc,key,id,{text?,done?})`, `rollover(doc,todayKey)`
- `slots(doc,key) → [{hour,text,weekly}]`, `setSlot(doc,key,hour,text,weekly)`, `setMemo(doc,text)`

- [ ] **Step 1: 실패하는 테스트 작성**

```js
// rollover: 12-29 [A 미완, B 완료], 12-31 [C 미완], 01-01 [D], 01-03 [E]
const r = rollover(doc, "2027-01-01");
assert.deepEqual(texts(r, "2027-01-01"), ["A", "C", "D"]);
assert.deepEqual(texts(r, "2026-12-29"), ["B"]);
assert.deepEqual(texts(r, "2027-01-03"), ["E"]);
assert.deepEqual(rollover(r, "2027-01-01"), r);          // 두 번 돌려도 같다

assert.equal(dateKey(new Date(2027, 0, 1, 0, 5)), "2027-01-01");
assert.deepEqual(weekOf("2027-01-01").slice(0, 1), ["2026-12-28"]);
// addTodo: 공백만 있으면 문서 그대로. updateTodo: text가 공백이면 삭제
// setSlot(…, 9, "수업", true): 2027-01-08에도 보이고 2027-01-02에는 안 보인다
// 그 칸을 weekly=false로 바꾸면 01-01에만 남는다. 빈 글이면 그 칸을 지운다
// slots: 길이 15, 첫 hour 8, 마지막 hour 22. 하루짜리 글이 반복보다 먼저다
```

- [ ] **Step 2:** `node --test tests/ui/model.test.mjs` 실패 확인, 구현, 통과 확인, 커밋.

### Task 3: 플래너 화면

**Files:** Create `src/ui/{index.html,style.css,view.js,bridge.js}`; Test `tests/ui/view.test.mjs`

**Interfaces:**
- Consumes: Task 2의 함수 전부
- Produces: 호스트와 주고받는 JSON 메시지
  - 화면 → 호스트: `{type:"ready"}`, `{type:"save",doc}`, `{type:"endEdit"}`
  - 호스트 → 화면: `{type:"init",mode:"wallpaper"|"edit",doc,settings,panel}`, `{type:"state",doc}`, `{type:"beginEdit",x,y}`, `{type:"settings",settings,panel}`. 좌표와 panel은 CSS px, `beginEdit`의 x, y는 없을 수 있다.
  - `settings`: `{color, imageUrl|null, iconColumns}`

- [ ] **Step 1: 실패하는 Playwright 테스트 작성.** `window.chrome.webview`를 가짜로 넣는다. 테스트 이름과 기대값:
  - `Enter로 할 일 추가`: 목록 1개, `save` 메시지의 문서에 그 글.
  - `한글 조합 중 Enter는 추가하지 않음`: `isComposing:true`인 Enter 뒤 0개, 이어진 일반 Enter 뒤 1개.
  - `한글 조합 중 Esc는 편집을 끝내지 않음`: `endEdit` 0번, 일반 Esc에서 1번. `endEdit` 전에 마지막 `save`가 나간다.
  - `beginEdit 위치의 항목에 커서`: 그 좌표의 입력칸이 `document.activeElement`.
  - `할 일 30개`: 배경 상태에서 "외 n개"가 보이고, 보이는 수 + n = 30. 메모 영역 위치는 할 일 1개일 때와 같다.
  - `띄어쓰기 없는 500자`: `scrollWidth`가 화면 폭을 넘지 않는다.
  - `자정 넘김`: Playwright 시계를 23:59:50에서 20초 진행하면 날짜가 바뀌고 미완료가 옮겨진다. 입력칸에 커서가 있으면 커서가 빠진 뒤 옮겨진다.
  - `꺼진 사이 날짜가 바뀜`: 사흘 전 문서로 `init`을 보내면 미완료가 오늘로 온다.
  - `다른 날짜 보기`: 일요일을 누르고 추가한 할 일이 그 날짜에 저장된다.
- [ ] **Step 2:** `node --test tests/ui/view.test.mjs` 실패 확인 후 구현. 날짜 넘김은 배경 화면만 실행하고, 편집 중에는 편집 화면이 맡는다. 시각 확인은 10초 간격.
- [ ] **Step 3:** 통과 확인. 1920×1080과 2560×1440에서 단색, 밝은 사진, 어두운 사진 배경으로 스크린샷을 찍어 글자가 읽히는지 본다. 커밋.

### Task 4: 저장과 설정

**Files:** Create `PlannerStore.cs`, `PlannerSettings.cs`; Test `tests/Planner.Core.Tests/PlannerStoreTests.cs`

**Interfaces — Produces:**
- `PlannerStore(string folder)`, `string? Load()` (JSON, 없으면 null), `void Save(string json)`
- `PlannerSettings { string Color; string? ImageFile; int IconColumns; bool AutoStart; }`, `static Load(string folder)`, `void Save(string folder)`. 기본값 `#20242c`, null, 1, true.

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
store.Save("{\"v\":1}"); store.Save("{\"v\":2}");
Assert.Equal("{\"v\":2}", store.Load());
File.WriteAllText(main, "{\"v\":");                 // 쓰다가 꺼진 파일
Assert.Equal("{\"v\":1}", store.Load());
Assert.Single(Directory.GetFiles(folder, "planner.corrupt-*.json"));
// 본 파일과 백업이 모두 깨짐: null, 깨진 파일 둘 다 남는다
// Save("not json")은 ArgumentException, 기존 파일은 그대로
// 설정 파일이 깨졌으면 기본값
```

- [ ] **Step 2:** 실패 확인, 구현, 통과 확인, 커밋. 저장은 `planner.json.tmp`에 쓰고 디스크에 내린 뒤 `File.Replace`로 바꾼다.

### Task 5: 모두 연결

**Files:** Create `PlannerWebView.cs`, `AppController.cs`, `TrayMenu.cs`, `FullscreenWatcher.cs`; Modify `WallpaperForm.cs`, `EditForm.cs`, `Program.cs`; Create `tests/Planner.Core.Tests/DocumentHubTests.cs`, `src/Planner.Core/DocumentHub.cs`

**Interfaces:**
- Consumes: Task 1~4의 공개 이름과 메시지
- Produces: `DocumentHub(PlannerStore store, TimeProvider time)`, `string? Current`, `void Update(string json)`, `void Flush()`, `event Action<string> Changed`

- [ ] **Step 1: 실패하는 테스트 작성.** `Update` 직후 `Current`가 새 값이고 파일은 그대로, 300ms 뒤 저장. 연달아 세 번 `Update`하면 마지막 값으로 한 번 저장. `Flush`는 바로 저장. 저장이 `IOException`으로 실패하면 `Current`가 남고 다음 지연 때 다시 시도.
- [ ] **Step 2:** 실패 확인, `DocumentHub` 구현, 통과 확인.
- [ ] **Step 3: 연결.** UI 파일은 exe에 넣고 `WebResourceRequested`로 `https://planner.local/`에서 내준다. 그 밖의 주소는 막는다. 고른 사진은 설정 폴더로 복사해서 같은 방식으로 내준다. 개발자 도구, 우클릭 메뉴, 확대는 끈다.
- [ ] **Step 4: 흐름.** 편집 화면의 `save` → `Hub.Update` → 배경 화면에 `state`. `endEdit`와 바깥 클릭 → `Flush` → 편집 창 숨김. 종료와 윈도우 로그오프에서도 `Flush`.
- [ ] **Step 5: 복구.** `TaskbarCreated` 메시지를 받으면 배경 창을 새로 만들어 붙이고 `Hub.Current`로 채운다. 편집 창은 그대로 둔다. `DisplaySettingsChanged`와 DPI 변경에서는 다시 배치하고 `settings`를 보낸다. 편집 화면은 `settings`를 받아도 입력 중인 칸을 다시 그리지 않는다. `tests/ui/view.test.mjs`에 `편집 중 settings를 받아도 입력하던 글 유지` 추가.
- [ ] **Step 6: 나머지.** 트레이 메뉴 6개. 자동 실행은 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. 단축키는 `RegisterHotKey`, 이미 쓰이면 트레이 알림으로 알린다. 전체 화면은 `SHQueryUserNotificationState`를 2초마다 보고 값이 2, 3, 4면 재운다. 중복 실행은 Mutex로 막는다. WebView2 런타임이 없으면 안내 창을 띄우고 끝낸다.
- [ ] **Step 7:** 전체 테스트와 Task 1의 publish 명령 실행, 경고 0개 확인, 커밋.

### Task 6: 실제 PC 확인과 사용법

**Files:** Create `README.md`

- [ ] **Step 1:** README에 실행 방법, SmartScreen 안내, 단축키, 저장 위치, 끄는 법을 쓴다.
- [ ] **Step 2:** exe와 함께 확인 목록을 보낸다: 재부팅 후 자동 실행, 입력 직후 작업 관리자로 강제 종료하고 다시 켜기, 편집 중 탐색기 재시작, 배율 변경, 전체 화면 영상, 배경 사진 변경, 아이콘 더블클릭.
- [ ] **Step 3:** 나온 문제를 고치고 다시 보낸다. 사용자가 확인한 항목만 확인됨으로 적는다.
