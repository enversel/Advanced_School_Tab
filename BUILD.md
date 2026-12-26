# AST Windows 개발 테스트

**현재 버전은 v0.2.0 배포 후보입니다.** CS2 게임을 종료하고 새 테스트 세이브 사본을 준비합니다. CS2 모딩 툴체인은 게임 옵션의 Modding에서 설치되어 있어야 합니다. .NET 8 SDK(독립 테스트), 게임 툴체인이 지원하는 .NET SDK(실제 모드), Node.js 18 이상이 필요합니다. 각 명령은 순서대로 실행하고 오류 발생 시 그 단계에서 멈춥니다.

## 1. 소스 준비

최초:

```powershell
Set-Location C:\CS2Modding
git clone https://github.com/enversel/Advanced_School_Tab.git
Set-Location .\Advanced_School_Tab
```

이미 복제한 경우:

```powershell
Set-Location C:\CS2Modding\Advanced_School_Tab
git pull --ff-only origin main
```

```powershell
git rev-parse --short HEAD
```

## 2. 게임 DLL 없이 독립 검증

```powershell
dotnet run --project .\Tests\AstTests.csproj -c Release
```

```powershell
dotnet run --project .\Tests\AdapterFixtures\AdapterFixtures.csproj -c Release
```

```powershell
dotnet run --project .\Tests\Localization\Localization.csproj -c Release
```

Localization 테스트는 10개 언어 카탈로그, 옵션/오버레이 키, 자리표시자, 신규 이름 및 폴백을 확인합니다(모형 SDK).

AdapterFixtures는 직접 만든 작은 API 모형에 실제 차선 스냅샷 변환/거리 계산 코드를 연결합니다. **Game.dll의 실제 API, 차선 데이터 의미, 게임 성능 검증을 대체하지 않습니다.**

## 3. 실제 게임 SDK 빌드

```powershell
$toolPath = $env:CSII_TOOLPATH
if (-not $toolPath) { $toolPath = [Environment]::GetEnvironmentVariable('CSII_TOOLPATH','User') }
Test-Path (Join-Path $toolPath 'Mod.props')
```

False 또는 오류면 게임 모딩 툴체인을 먼저 확인하세요. True이면:

```powershell
dotnet build .\AdvancedSchoolTab.csproj -c Debug --no-incremental
```

SDK 레퍼런스/컴파일 오류가 있으면 오류 전체를 기록하세요. 이 빌드 단계는 개발 환경 밖의 실제 설치 Game.dll에 대한 최초 검증입니다.

## 4. UI 빌드 (C# 배포 뒤 실행)

```powershell
Set-Location .\UI
npm.cmd ci
```

```powershell
npm.cmd run typecheck
npm.cmd test
```

```powershell
$modsPath = $env:CSII_LOCALMODSPATH
if (-not $modsPath) { $modsPath = [Environment]::GetEnvironmentVariable('CSII_LOCALMODSPATH','User') }
if (-not $modsPath) { $modsPath = Join-Path $env:USERPROFILE 'AppData\LocalLow\Colossal Order\Cities Skylines II\Mods' }
$env:AST_UI_OUTPUT = Join-Path $modsPath 'AdvancedSchoolTab'
npm.cmd run build
```

```powershell
Get-ChildItem $env:AST_UI_OUTPUT -File | Select-Object Name,Length,LastWriteTime
```

확인 대상: AdvancedSchoolTab.dll, AdvancedSchoolTab.mjs, AdvancedSchoolTab.css. DLL이 보이지 않으면 SDK가 실제 배포한 폴더를 확인하고, UI를 같은 폴더에 빌드합니다. 오래된 DLL과 새 UI를 섞지 않습니다.

## 5. 복사 세이브 실게임 테스트 (앞 단계 통과 후)

1. AST 활성화 후 테스트 세이브 복사본 로드. 일반 화면/다른 정보 탭에서 AST 라벨 및 접근성 막대가 없는지 확인. 교육 탭 클릭 시 유형 필터가 자동 나타나는지 확인(별도 모드 버튼 없음).
2. 초·고등학교·대학을 각각 배치/조회. 체크박스 기본값 일괄 ON, 각각만 ON, 복수, 모두 OFF를 테스트. 학교 유형과 숫자 표시, 네트워크 표시의 기존 동작도 확인. 다른 모드와 함께 사용하기 전 AST 단독으로 시험.
3. 학교 상세 패널의 재학생/정원과 라벨 일치 확인. 실제 정원을 증가시키는 증축 모듈 설치/제거 및 활성 여부 변경: 최대 정원, 색상, 접근성 후보 갱신 확인.
4. 기존 학교 이름 그대로 유지되는지 확인. 같은 이름을 가진 도로 한 곳에 새 초등학교 2개를 배치하고 자동 이름/번호 확인. 다른 타입 독립 명명, 직접 이름 수정, 저장/로드 후 유지 확인.
5. 학교 선택 → 해당 학교 재학생의 거주지 표시. 다른 학교 선택, 유형 OFF, 선택 해제 확인.
6. 배치 화면: 가까운 학교 A와 먼 B를 같은 유형으로 미리 건설. 기준 95%에서 A가 기준 이상이면 B까지 거리, 모든 학교 제외 시 빈 파란 막대 확인. 옵션 80%에서 400/500 제외, 증축 400/600 포함 확인. 네트워크 표시를 켠 상태에서 주거 건물 지붕 위 막대가 읽기 쉬운지, 기본 초·고등 4km / 대학 8km 이상 비어 있음, 초등→고등 전환 시 후보와 막대 갱신 확인. 실제 학생 수는 조작하지 말고 테스트에 적절한 세이브로 확인. 대학에는 제외율이 적용되지 않아야 함.
7. 직선은 가깝지만 교량 우회가 필요한 경우, 단방향 도로, 단절 도로, 고가와 아랫길 평면 교차 테스트. 차선/접속 데이터 부족 시 미확인 표시, 직선 거리 대체 금지. 도로 접속 정확성과 차량 제한은 별도 검증 필요.
8. 마우스로 배치 미리보기 움직이기, 다른 건물로 전환, Esc 취소, 세이브 재로드, 대도시 성능 확인. 계산은 화면 이동마다 재시작하지 않아야 하며, 로드/탭 전환 시 잔상이 없어야 함.

## 6. 로그

```powershell
$log = Join-Path $env:USERPROFILE 'AppData\LocalLow\Colossal Order\Cities Skylines II\Logs\AdvancedSchoolTab.Mod.log'
Get-Content $log -Tail 250
```

확인할 항목: AST 로드/바인딩, Education prefab ID 또는 사용 가능한 실제 ID, native Education UI extension mount/missing, 상태 전환, 정원에 따른 후보 수, road owner/arc 수, 미확인 도로 및 연결되지 않은 가구 수. UI 브라우저 콘솔의 `[AST]` 로그도 필요한 경우 기록합니다.

**자동 PDX 게시 명령은 포함하지 않습니다.** 실제 빌드·게임 검증 합격 후에만 게시 준비를 진행합니다.

### 4차 학교 카드/접근성 회귀 테스트

- 같은 학교급 두 카드가 겹치면 합산 수치와 도넛이 정확한지 확인 (277/1000 + 660/1600 = 937/2600, 36). 확대 시 개별 이름과 수치로 복귀. 다른 학교급은 합치지 않음.
- 교육 탭/배치 중 기본 육각 학사모가 사라지고, 닫으면 복원되는지 확인. 전기·하수도 등 다른 일반 경고 아이콘은 유지.
- 배치 도구에서 주거 건물 지붕 막대, 파란색 채움, 가까운 학교와 먼 학교, 포화 제외율, 같은 교육 단계만 계산, 확대/축소 시 분리, 일반 화면 복귀 시 막대 즉시 제거. 선택 학교 재학생 거주지 원은 유지.
- 로그의 `AST coverage bars: N/M visible residences`, 학교 마커 억제/복원 및 오류를 확인.

### 5차 시험

- 다른 학교급(초등·고등·전문대·대학교)이 밀집해도 상세/작은 타입 표시가 유지되는지, 줌인 후 개별 이름과 정원 복귀 확인.
- 피칸우드 초등학교와 같은 도로에 학교를 클릭하지 않고 미리보기만 놓아 초록 막대 예상 개선분 확인. 다른 도로에 옮기거나 도로에서 떼기, 다른 유형으로 전환, Esc 시 초록색 갱신/제거. 실제 설치 후 파란 기존 거리로 바뀌는지 확인.
- 실제 재학생 거주지 집계 완료 후 정원 부족 빨간 테두리 표시. 충분한 새 학교 예상 배치 후 테두리 변화 확인. 도로 거리 밖 또는 연결 없음은 빈 막대이며 정원 부족과 구별.
- 옵션 초기화 시 95%, 초등 4,000m/고등 4,000m/대학교 8,000m. 세 값 각각 250~10,000m/250m 단계, 독립 저장/재로드, 실제 배치 막대·정원 추정 갱신 확인. 기존 저장된 사용자 포화율 변경 없음.
- 로그: `AST placement preview: resolved temporary school road connection`, `AST placement forecast: ... improved homes, ... shortage homes`, `AST student demand: tier=..., actual enrolled ...`. 미리보기 도로를 인식하지 못할 경우 probe 로그 전달.

### 최종 배포 전 회귀 테스트

- 옵션 네 값을 기본값과 다르게 바꾸고 하단의 기본값으로 재설정 버튼 클릭: 95 / 4000 / 4000 / 8000이 즉시 표시되는지 및 설정 재진입·게임 재시작 후 저장되는지 확인. 교육 건물 배치 범례와 거리 막대도 기본값에 맞춰 갱신되어야 한다.
- 한국어·영어로 교육 탭, 3개 필터, 학교 라벨, 배치 범례, 옵션 및 새 학교 자동 명명을 확인. 다른 8개 언어에서도 옵션·레이블·범례·번호 문법이 현지화되고 길거나 비라틴 문자가 잘리지 않는지 확인. 언어 변경 시 기존 저장된 학교 이름은 유지한다.
- b524e72는 사용자 실게임 5개 항목 통과. 이 배포 후보의 새 버튼과 현지화는 별도 게임 검증이 필요하다.

## Capacity optimization test candidate (main)

User in-game tests of f356287 passed in Korean and English on 2026-12-25: manual capacity and upkeep, bulk/individual optimization, save/reload and hover. Prepare v0.2.0 on the existing PDX ID using [docs/PUBLISH.md](docs/PUBLISH.md). Close the game and use a copied save.

After pulling main, run these additional independent fixtures before the actual
Windows SDK build. They exercise the routing and capacity adapter against
deliberately limited, test-only SDK shapes; passing does not certify runtime
compatibility.

```powershell
dotnet run --project .\Tests\Optimization\OptimizationTests.csproj -c Release
dotnet run --project .\Tests\CapacityAdapterFixtures\CapacityAdapterFixtures.csproj -c Release
```

Build the actual mod using the existing commands (C# first, UI last), then
test same-prefab school isolation, upkeep changes in the native game info
panel/actual budget, and save/reload before bulk optimization. A paused map can also compute local demand; wait for the estimate status to become ready before bulk optimization.

## Camera / on-demand capacity optimization candidate

This additional test branch is based on published v0.2.0; it is **not** a PDX release. Close CS2 and use a copied save. Disable the subscribed AST package in the test playset if it would otherwise duplicate the local Debug package; leave other required mods unchanged. Stop at the first command failure.

```powershell
Set-Location C:\CS2Modding\Advanced_School_Tab
git fetch origin
git switch fix/camera-projection-on-demand
git pull --ff-only origin fix/camera-projection-on-demand
git rev-parse --short HEAD
```

Run the independent fixtures in sections 2 and Capacity optimization and the added projection fixture below, then the actual Windows SDK build (section 3), then UI typecheck/test/build (section 4). Rebuild DLL first and UI last into the same local mod directory. Keep the old published package untouched.

```powershell
dotnet run --project .\Tests\ProjectionFixtures\ProjectionFixtures.csproj -c Release
```

Acceptance in a copied save:

1. Open education, zoom/pan/rotate across the city and through other camera modes, including edge-on and far-out views. Labels locate schools whether buildings obscure them; clustered same-type schools have no individual +/- controls. Distinct types remain available. Close/open education, select a school, and enter/exit placement; verify resident marks and road-access bars.
2. Leave ordinary education overview open 60 seconds (running and paused). School labels continue updating; there should be no new capacity estimation job or citizen/road optimization scan until clicking an optimization control. Placement access calculations are separate and should still work.
3. Click all-school optimization. Confirm a loading state, a fresh estimate, then the existing confirmation and save warning. Cancel once and verify no change; repeat, confirm once and verify only the intended adjustments. No continuous re-estimation after leaving the optimization flow. Check individual toggle, hover recommendation/click, cancel, stale snapshot/timeout, then re-open. Manual +/- buttons and proportional upkeep should still work when not optimizing.
4. With alternate camera/mod combinations in a copied test playset, compare actual camera source, projected coordinates and counts from the new log. Do not change or save an existing valuable city when disabling other content. If AST cannot provide usable labels check that vanilla school markers return rather than disappearing indefinitely. Deliberately all-off filters remain distinct from a failed projection.
5. Save/reload and verify manual capacity/upkeep, localization, restoration of vanilla markers when leaving education and no autonomous optimization request on load.

Diagnostic collection:

```powershell
$log = Join-Path $env:USERPROFILE 'AppData\LocalLow\Colossal Order\Cities Skylines II\Logs\AdvancedSchoolTab.Mod.log'
Get-Content $log -Tail 300
```

If the same issue occurs, record one screenshot and the AST log after opening Education, zooming/panning once, selecting a school, and waiting a few seconds. Include whether vanilla markers return. The log should distinguish camera/projection, UI layout, marker lifecycle and optimization state without requesting the entire playset as the first step.
