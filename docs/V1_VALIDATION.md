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

## 2026-12-25 사용자 실게임 테스트 및 UI 개정

- Windows 실제 SDK 빌드, 배포, Education 프리팹 감지, 네이티브 체크박스 렌더링, 새 학교 자동 명명(애쉬리지 초등학교) 확인.
- 배치 화면 로그에서 Ready, 대상 초등학교 14/18, 32,797 차선 구간, 도로 2,388개, 거주지 2,252개, 미확인/단절 0건. 계산 결과는 생성됐으나 화면에 음영이 없었음.
- UI 개정: 실제 학교 이름 + 학교급별 색의 육각형(리본/넥타이/학사모) + 도넛 안 정수 백분율(기호 없음) + 재학생/정원. 과밀도는 도넛 링만 빨갛게, 포화율 계산은 그대로. 네이티브 영역(필터 부모 패널 실제 크기와 기본 UI 보수적 제외 구역) 및 카드 간 충돌 회피. 밀집 시 아이콘만 표시 후 확대하면 상세 카드로 복귀.
- 기본 학교 위치 마커: School BuildingMarkerData와 NotificationIconData가 함께 붙은 프리팹만 대상으로 표시 컴포넌트 비활성화. 교육/배치 문맥 종료·로드·모드 종료 시 원상 복귀. 다른 경고 및 알림은 변경하지 않음. 프리팹 표시 제어의 실제 효과는 재검증 대상.
- 히트맵 렌더러를 UIUpdate 단계로 이동, 실제 지름(반경×2), 투영 스타일 명시, 가까운 곳 밝은 회색/먼 곳 검은색으로 조정하여 야간 대비 확보, 첫 렌더 시 가시 거주지 수 기록. 계산과 달리 실제 화면의 투영 렌더 여부는 재검증 대상.
- 회귀 검증: UI 9개 및 생산 번들, 타입 검사. Game.dll 변경 API는 Windows에서 다시 빌드할 것.

## 3차 실게임 결과 및 4차 개정

- 사용자 확인: 새 학교 카드, 색상, 도넛 숫자와 게임 기본 UI 가림 방지 통과. 같은 도로에 새로 배치한 학교가 애쉬리지 초등학교와 애쉬리지 제2초등학교로 자동 명명되어 추가 확인. 기본 학사모는 여전히 보임. 로그에서는 정확한 School 프리팹 표시 플래그 억제 및 종료 시 복원 확인.
- 도로 계산 14/18, 32,797 차선 구간, 주거 건물 2,252개 결과 생성. 지면 원이 나오지만 네트워크 표시를 켠 상태에서는 거의 보이지 않아 사용자 요청에 따라 배치 시 지면 원을 제거.
- 새 거리 UI: 실제 주거 건물 지붕 위 불투명한 파란 채움 막대. 250m 이내 100%, 4km 이상 0%, 중간 선형. 실제 자동차 도로의 같은 교육 단계 후보(초/고등 포화 제외는 이전과 동일)만 사용. 데이터를 확인할 수 없는 건물은 표시하지 않고, 실제 단절/후보 학교 없음은 빈 막대. 지도 확대/축소에 따라 막대 간 충돌을 줄이며 기본 UI와 학교 카드 보호.
- 학교 라벨 합산: 실제 렌더링 rem 스케일을 측정하여 같은 교육 단계의 화면상 카드가 겹치면 합치고 학생 수·유효 정원 총합 및 가중 포화율 표시. 확대하면 원본 개별 카드 복귀. 미확인 수치는 0으로 가정하지 않음.
- 기본 아이콘: 표시 플래그만 바꿔도 클러스터가 남는 것으로 추정. NotificationsToggler (MIT) 공개 소스의 RefreshIcons에서 확인한 IconClusterSystem.RecalculateClusters 및 NotificationIconRenderSystem.DisplayDataUpdated를 함께 호출하는 방식을 적용. 다른 경고 플래그는 변경하지 않음. https://github.com/dragonofmercy/NotificationsToggler/blob/main/UI/NotificationsTogglerUISystem.cs
- 4차 실제 SDK 빌드 및 실게임 확인은 신규 커밋 테스트 필요.

- 4차 회귀: Core 51개, Adapter fixture 13개(모형 SDK), UI 13개, TS 타입 검사 및 생산 번들 성공.

## 4차 실게임 결과 및 5차 개정

- 기본 학사모 제거/복원, 학교급 구분, 네이티브 패널 우선순위, 파란 지붕 막대 가독성 사용자 통과. 90% 옵션에서 초등학교 0/18 제외 후 피칸우드 초등학교 설치로 1/19, 라크스퍼 초등학교 설치로 2/20, 고등학교 4/21→5/22. 로그상 32,797 차선 구간/2,388 도로/2,252 주거 건물, 기존 후보 거리 계산 동작.
- 동일 학교급 합산은 성공했으나 서로 다른 학교급 표시가 너무 빨리 사라짐. 완전 연결 방식의 제한적 동일 유형 그룹, 개별 타입 핀 먼저 확보, 제한된 범위에서 상세 카드 위치 이동 및 연결선, 그룹 핀에는 개수.
- 새 학교 예측: 실제 Temp building/PrefabRef와 Building.m_RoadEdge/m_CurvePosition, 임시 도로의 original 확인 시에만 미리보기 계산. 기존 차선 그래프/거리 캐시와 별도의 단일 소스 워커. 기존 파란 막대 이후 늘어난 부분만 초록색. 실제 SDK/Temp 연결 런타임은 신규 검증 필요.
- 정원 부족 예측: 선택 교육 단계의 학교 Student 버퍼를 프레임별 최대 800명/약 3ms 분할 읽기, 중복 시민 제거, 거주 건물 집계. 전체 같은 단계 학교의 유효 정원과 실제 차량도로 거리 기반 가상 배정, 포화 제외율은 접근성 막대에만 적용. 미확인 학교 정원·도로 데이터가 있으면 부족 표시 보류. 범위 내 학교가 있고 실제 확인된 재학생 중 남는 수요가 있을 때만 빨간 테두리. 실제 게임 학생 배정과 다름.
- 기본 포화 제외율 95%, 거리 한계 슬라이더 초등 4km/고등 4km/대학교(전문대 포함) 8km, 250~10,000m 250m 단위, 0% 접근성과 통학 예측 범위에 동일 적용, 변경 시 캐시 재계산. 기존 저장 설정 보존.

- 5차 회귀: Core 84개, Adapter fixtures 22개(모형 SDK), UI 18개 통과. TypeScript 타입 검사 및 생산 번들 성공. Core/Game C# 11개 소스 구문 오류 0개(실제 Game.dll 참조 빌드 아님).
