# 첫 개발 후보 구현 및 검증 현황

## 구현 구조

- Core/SchoolPolicy.cs — 교육 단계 분류, 유형 필터, 포화 제외율(기본 100%), 숫자/색상용 비율, 도로 이름과 순번, 거리 음영.
- Core/DirectedNetwork.cs — 방향성 역그래프 다중 시작점 Dijkstra. 같은 차선 내부의 출발/도착 위치와 방향성, 단절 처리. 취소 가능.
- Game/SchoolRegistry.cs — SchoolData, Student 버퍼, UpgradeUtils 합산 정원, 가구/거주 건물 탐색, vanilla NameSystem 신규 학교 명명.
- Game/CoverageNetwork.cs — 실제 Road/Node의 SubLane 및 CarLane, PathNode ID, Curve.m_Length와 EdgeLane.m_EdgeDelta, Building.m_RoadEdge/m_CurvePosition 기반 차선 그래프/접근점 추정. 동일 좌표로 연결하지 않음. ECS 스냅샷은 프레임별 제한 분할, 계산은 관리 데이터 백그라운드 실행; 결과 변경 시에만 캐시 갱신.
- Game/AstUISystem.cs, AstOverlaySystem.cs — 읽기 기반 패시브 상태 전환, 세계 좌표 오버레이 및 화면 투영 라벨. 학교 배치 상태 우선. 네트워크 표시 자체는 변경하지 않음.
- Game/Setting.cs, Locale.cs 및 UI — 모드 옵션 슬라이더, 한국어/영어, 교육 탭 필터 및 정보 범례.

## 근거와 연동 검증

이 작업 환경에는 사용자의 실제 게임 SDK/Windows Game.dll이 없습니다. 다음은 기존 모드의 공개 소스 또는 커뮤니티 문서에서 확인한 API이며 바이너리 검증은 아닙니다.

- 기존 Metro Studio의 Mod.props/Mod.targets, SettingsUISlider, ValueBinding, UI 번들 빌드 선례: https://github.com/enversel/Metro-Studio
- 기존 InfoView 식별 및 UI 패널 확장 선례: https://github.com/Azsaidi/CS2Mod-SkylinesMaps/blob/master/Systems/TrafficInfoviewToggleSystem.cs 및 https://github.com/Azsaidi/CS2Mod-SkylinesMaps/blob/master/UI/src/index.tsx
- 학교 데이터/정원 및 거주지 읽기 방식 선례: https://github.com/aous-afk/skyplan/blob/main/Skyplan/Systems/ServiceCatchmentSystem.cs (원리만 참고, 독립 구현)
- SchoolLevel, UpgradeUtils, ObjectToolSystem, ToolSystem, Building, CarLane, Lane, PathNode, EdgeLane, SubLane, NameSystem: https://ps1ke.github.io/Cities-Skylines-2-Modding-Guide/Game/ 의 관련 타입 문서. 게임 버전별 필드와 시그니처는 실제 DLL에서 재확인.

## 검증 수준

- Core 독립 C# 테스트: 48개 (설정값 경계, 증축 유효 정원, 방향성, 동일 차선, 다중 소스, 끊긴 도로, 이름, 표시 상태, 취소).
- 차선 어댑터 fixture: 11개 (테스트 전용 모형 데이터로 실제 CoverageNetwork의 차선 분할, 연결, 정원 제외, 증축, 일방통행과 양방향 테스트). **SDK 컴파일이나 실게임 데이터 검증이 아님.**
- Roslyn C# 파서: Core/Game 9개 파일 구문 오류 0개(문법 검사만).
- UI TypeScript 타입검사, Node UI 정책 테스트 3개, 생산 Webpack 번들 빌드.
- 실제 CS2 SDK 빌드, 실게임 모드 로드, 라벨 및 네이티브 교육 범례 내 정확한 배치, 도로 거리 지도 검증: **미확인.**

## 명시적인 제한 및 검증 필요 지점

1. 현재 `Education` 내부 InfoView ID 및 `EducationInfoviewPanel` / `InfoviewLegend` export는 후보이다. 런타임에서 실제 prefab/export를 확인하고 일치하지 않으면 다른 탭을 수정하지 않는다. 실패 시 로그에 후보 확인을 요청하며 별도의 모드 메뉴로 우회하지 않는다.
2. 차량 차선 데이터는 전용 경로탐색과 동일하다고 가정하지 않는다. 경로 식별자를 이용해 중간 접속을 나누고 일반 차량 차선만 포함하며 차선 길이를 실제 Curve 값에 맞춘다. 건물의 실제 연결 도로와 커브 위치로 접점 후보를 선정하나, 주차장·출입구 접근 권한과 중앙분리대 진출입 등 개별 차량 AI의 모든 경로 조건은 구현되지 않았다. 양방향/일방통행/교차 연결은 실제 게임 데이터로 검증한다. 참조 불일치나 연결 자료 미확인 시 직선 거리로 대체하지 않는다.
3. 거리/거주지 음영은 자체 소유의 지면 원형 마커 방식으로 구현되어 있으며 실제 건물 전체 면 색칠과 동일하지 않다. 화면 범위 컬링, 대규모 겹침 시 거리 마커 합치기 및 라벨 중첩 제한이 적용된다. 지도 가독성은 실게임 스크린샷으로 확인한다.
4. 신규 명명은 로드 완료 이후 발견한 새 본체에만 적용하고 실제 도로 aggregate가 확인되지 않으면 이름을 변경하지 않는다. 실제 저장/로드 유지 및 모드 간 이름 변경 충돌 검증이 필요하다.
5. 원본 세이브 테스트, PDX 정식 게시는 보류. 완성 전 합격 여부는 BUILD.md 테스트 체크리스트 기준으로 보고한다.
