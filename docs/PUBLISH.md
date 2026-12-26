# Paradox Mods 게시 (Windows PC)

**2026-12-25 최초 업로드 성공**: Mod ID `174023`. [Paradox Mods 항목](https://mods.paradoxplaza.com/mods/174023/Windows). 공개 페이지에서 0.1.0 공개 및 구독을 확인했습니다. 최초 게시 절차는 기록용입니다. 새 버전에는 절대 `Publish`를 다시 실행하지 않습니다.

현재 배포 후보 버전 0.2.1 / 대상 게임 1.7.0f1 (2026-12-02 [공식 Steam 패치 노트](https://store.steampowered.com/news/app/949230/view/704412002724873322)). 게임 메인 메뉴의 실제 버전도 확인하세요. 모드 의존성은 없습니다. 모드 코드와 UI, 언어는 하나의 패키지로 배포합니다.

## 1. 소스 및 썸네일 확인

게임을 종료하고 PowerShell에서 순서대로 실행합니다. 오류가 나면 중단합니다.

```powershell
Set-Location C:\CS2Modding\Advanced_School_Tab
git switch main
git pull --ff-only origin main
git rev-parse --short HEAD
```

```powershell
[xml]$config = Get-Content .\Properties\PublishConfiguration.xml -Raw -Encoding UTF8
$config.Publish.ModId.Value
$config.Publish.ModVersion.Value
$config.Publish.GameVersion.Value
$config.Publish.Thumbnail.Value
Test-Path (Join-Path $PWD $config.Publish.Thumbnail.Value)
```

현재 ModId는 `174023`, ModVersion은 `0.2.1`이며, Thumbnail은 `Properties/Thumbnail.png`이며 Test-Path는 True여야 합니다. 승인된 512×512 RGB PNG (약 274 KB)는 저장소에 포함되어 있습니다. 별도 복사 불필요. XML의 썸네일 항목은 다음 형식입니다.

```xml
<Thumbnail Value="Properties/Thumbnail.png" />
```

ModPublisher가 상대경로를 찾지 못한다면 저장소 루트에서 실행했는지 확인하고, 필요할 때만 XML을 열어 절대경로로 변경합니다. 예: `C:\CS2Modding\Advanced_School_Tab\Properties\Thumbnail.png`. 게시 결과가 불확실한 경우 먼저 Paradox Mods의 내 모드를 확인하고 첫 게시 명령을 반복하지 않습니다.

## 2. Release 빌드와 UI

```powershell
dotnet build .\AdvancedSchoolTab.csproj -c Release --no-incremental
```

```powershell
$modsPath = $env:CSII_LOCALMODSPATH
if (-not $modsPath) { $modsPath = [Environment]::GetEnvironmentVariable('CSII_LOCALMODSPATH','User') }
if (-not $modsPath) { $modsPath = Join-Path $env:USERPROFILE 'AppData\LocalLow\Colossal Order\Cities Skylines II\Mods' }
$env:AST_UI_OUTPUT = Join-Path $modsPath 'AdvancedSchoolTab'
Set-Location .\UI
npm.cmd ci
npm.cmd test
```

```powershell
npm.cmd run build
Set-Location ..
Get-ChildItem -LiteralPath $env:AST_UI_OUTPUT -File | Select-Object Name,Length,LastWriteTime
```

처음 빌드하는 PC라면 UI 폴더에서 먼저 `npm.cmd ci`. AdvancedSchoolTab.dll, AdvancedSchoolTab.mjs, AdvancedSchoolTab.css가 모두 있고 이번 빌드 시각과 일치하는지 확인합니다. SDK가 생성한 추가 런타임 파일은 함께 유지합니다. C# 빌드가 UI 파일을 삭제할 수 있으므로 UI를 반드시 마지막에 빌드합니다. Release 결과물로 별도 복사 세이브에서 로드 및 학교 배치/저장된 옵션을 재확인하고 게임을 완전히 종료합니다.

## 3. 최초 게시 (완료된 기록 — 재실행 금지)

Paradox 계정 로그인 상태를 확인하고, 공개할 내용을 읽어 본 후에만 실행합니다. 이 명령은 Runway Skylines에서 사용한 직접 게시 방식입니다. `dotnet publish`를 다시 실행하지 않아 DLL과 함께 손수 빌드한 UI 파일이 삭제되는 위험을 피합니다.

```powershell
$publisher = [Environment]::GetEnvironmentVariable('CSII_MODPUBLISHERPATH','User')
if (-not $publisher) { $publisher = $env:CSII_MODPUBLISHERPATH }
if (-not $publisher -or -not (Test-Path -LiteralPath $publisher -PathType Leaf)) { throw 'ModPublisher 실행 파일을 찾지 못했습니다.' }
$content = $env:AST_UI_OUTPUT
foreach ($name in 'AdvancedSchoolTab.dll','AdvancedSchoolTab.mjs','AdvancedSchoolTab.css') {
    if (-not (Test-Path -LiteralPath (Join-Path $content $name) -PathType Leaf)) { throw "배포 파일 누락: $name" }
}
& $publisher Publish (Resolve-Path .\Properties\PublishConfiguration.xml).Path -c $content -v
```

## 4. 게시 결과 확인

- Paradox Mods의 내 모드에서 새 ModId, 이름, 썸네일, 버전, 한영 설명, 게임 버전, 공개 상태를 확인합니다. 숨김 상태이면 화면을 확인한 뒤 공개로 전환합니다.
- ModId `174023`은 XML과 GitHub에 반영했습니다. 이후 버전은 동일 ID에 `NewVersion` 방식으로 업로드하며 `Publish`를 반복하지 않습니다.
- 새 테스트 플레이셋에서 로컬 AST를 끄고 게시본만 구독하여 교육 탭, 라벨, 배치 막대, 재설정 옵션을 확인합니다.
- [공식 모딩 안내](https://www.paradoxinteractive.com/games/cities-skylines-ii/modding/dev-diary-3-code-modding) 및 [썸네일 필수 패치 노트](https://www.paradoxinteractive.com/games/cities-skylines-ii/news/patch-notes-spring-cleaning).

## 5. 향후 버전 업데이트

게임을 종료하고, XML의 ModVersion/ChangeLog/GameVersion을 해당 빌드에 맞춰 갱신하며 ModId는 174023으로 유지합니다. DLL 이후 UI를 빌드하고 결과를 확인한 다음, 저장소 루트에서 기존 항목에만 게시합니다.

```powershell
$publisher = [Environment]::GetEnvironmentVariable('CSII_MODPUBLISHERPATH','User')
if (-not $publisher) { $publisher = $env:CSII_MODPUBLISHERPATH }
$content = $env:AST_UI_OUTPUT
& $publisher NewVersion (Resolve-Path .\Properties\PublishConfiguration.xml).Path -c $content -v
```
