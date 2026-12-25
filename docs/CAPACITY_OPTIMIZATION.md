# AST v0.2 개발 계획 · 분석 · 설계 (test candidate)

## 목표와 UI
- 교육 정보 탭의 개별 학교 라벨에 작은 `− / +` 버튼을 추가한다. 클릭 1회는 현재 합산 정원의 100명 변화이고 끝점은 250–10,000명으로 제한한다. 기존 정원이 범위를 벗어나면 범위 안으로 향하는 첫 클릭에서 100명 증감 후 범위로 제한한다. 그룹 라벨은 여러 학교를 대표하므로 조정 금지.
- 화면 1시(우상단, 기본 툴바 아래)에 모든 학교 인원 최적화 및 개별 학교 인원 최적화 버튼을 추가한다. 모든 학교 변경 전에 붉은 저장 경고와 명시적 확인. 학교 배치 중에는 변경 금지.
- 개별 모드: 귀여운 학교 선택 커서 / 화면에 투영된 개별 학교 핀 또는 라벨에 마우스 오버 → 예상 정원 및 유지비 비율, 좌클릭 적용. 다른 게임 UI의 포인터/클릭은 가리지 않는다. ESC/모드 토글/교육 탭 종료 시 취소.
- 기존 10개 언어, 설치된 학교 업그레이드, 학교 필터, 접근성 색상과 기존 게임 학사모 복원 유지.

## 실제 게임 API 분석 (1.7.0f1 설치본 Game.dll 읽기 전용 메타데이터)
- `Game.Buildings.School`에는 인스턴스 정원 필드가 없다. `Game.Prefabs.SchoolData.m_StudentCapacity`는 공유 프리팹 정원. 모든 학교에 영향을 주는 공유 프리팹 수정 금지.
- `Game.Buildings.InstalledUpgrade.m_Upgrade/m_OptionMask`, `PrefabRef.m_Prefab`, `UpgradeUtils.TryGetCombinedComponent/CombineStats`를 확인. 정원은 `SchoolData.Combine`에서 부호 있는 정수 덧셈, 나머지 필드는 합산/교육 단계 최대값이다.
- `CityServiceUpkeepSystem.GetUpkeepModifierData`는 설치 업그레이드의 `UpkeepModifierData`를 합성한다. `m_Resource/m_Multiplier`로 게임의 유지비 항목 자체에 비례 배율 적용. 인건비 등 게임이 별도로 계산하는 비용은 별도이며 유틸리티 소비/건설비는 손대지 않음.
- `UpgradesSection.OnProcess`는 설치 업그레이드 프리팹의 `UIObjectData`가 있을 때만 목록에 추가하므로 데이터 전용 보정 엔티티는 일반 건설/Upgrade UI에 광고하지 않는다.
- `InstalledUpgrade`는 런타임 버퍼이고 `Game.Serialization.InstalledUpgradeSystem`이 실제 업그레이드의 Owner 등을 사용해 로드 시 복구한다. 보정 엔티티는 실제 건물, Owner, ServiceUpgrade, UIObjectData, PrefabData 없이 Disabled로 생성하고 저장 전에 분리/파괴한다. 학교 본체와 원본 PrefabRef는 변경하지 않는다. 직렬화는 학교에 부착한 정수 오프셋 ISerializable 컴포넌트만. 게임 SerializerSystem.SetDirty 및 BeginPrefabSerializationSystem 이전 훅 사용. 저장 종료 후 재생성. 이전·철거·업그레이드 도구 활성 중에는 임시 보정을 분리하고 종료 시 다시 적용한다. 다른 세이브로 넘어가기 전과 모드 종료에도 정리. 복사본 세이브에서 실제 확인 필요.
- 현재 재학생은 `Game.Citizens.Student`, 학교 Student 버퍼로 파악 가능. `HasSchoolSeeker.m_Seeker` → `SchoolSeeker.m_Level`로 실제 입학 탐색자를 관찰; 정부 지원/재학 선호 확률, 배정 실패로 인해 정확한 만석 학교의 대기명단은 존재한다고 단정할 수 없다. 실제 탐색자 관찰과 자동차 도로망을 사용한 추정이며 게임의 통학 경로 재현은 아니다.

## 구현 구조
1. `CapacityAdjustmentPolicy`: 범위/100 단위, 정원 offset, 유지비 비율, 자동 적용의 현재 재학생 보존. 업그레이드 포함 바닐라 정원이 100%; 물리 업그레이드 변경 시 기존 offset을 보존하여 새 정원 반영, 범위 제한.
2. `AstCapacitySystem`: 실학교/버퍼/프리팹/기존 재학생 검증. 각 학교마다 독립 런타임 보정 요소 하나. 실제 합산된 정원을 재조회하여 검증 실패 시 되돌리고 변경 기능 중지. 기존 학생 이탈/삭제를 직접 수행하지 않는다. 수동 감소시 게임 자체의 과포화 동작은 발생할 수 있다. 자동 최적화는 재학생 수 아래로 감소하지 않는다(재학생 10,000명 초과 학교는 보존).
3. `CapacityOptimizer`: 교육 단계별 실재 학생 및 최근 고유 SchoolSeeker, 거주지와 동일한 단계의 도로망 가상 배분. 추천값에 10% 여유, 상한과 정원 보존, 불완전 데이터 fail closed. 단일 학교 추천은 저장 직전/클릭 직전에 재검증. 전체 적용은 충분히 관찰된 스냅샷의 계산 가능한 학교에만 적용하고 나머지는 유지(개수 표시/두 번 클릭 확인). 사용자가 설정한 단계별 통학 거리 한계를 준수.
4. 기존 UI 문자열/바인딩: 현재 기준 정원, 예상 정원, 유지비 비율, 적용 가능 여부. 로딩/배치/정보 부족/그룹/다른 도시에서 전달된 오래된 Entity Index:Version의 버튼은 무시.
5. 실제 인게임 검증: 복사한 세이브(원본 보존)에서 동일 프리팹 학교 A/B 격리, 업그레이드 전후 기본과 비용 변화, 250/10000 경계, 100단위 증감, 학교 배치와 학생 거주지, 필터/집계, 개별 호버·클릭/ESC, 전체 확인, 일시정지/가동, 다른 도시 로딩, 저장→재실행, 모드 비활성 후 원본 학교 유지, 철거/이전/업그레이드, 비용 패널과 실제 예산, 로그 오류 없음. 검증 전 배포 또는 모드 제거 호환성 보장 금지.

## 참고
- https://ps1ke.github.io/Cities-Skylines-2-Modding-Guide/Game/Prefabs/UpgradeUtils/
- https://ps1ke.github.io/Cities-Skylines-2-Modding-Guide/Game/Simulation/CityServiceUpkeepSystem/
- https://ps1ke.github.io/Cities-Skylines-2-Modding-Guide/Game/Simulation/FindSchoolSystem/
- https://www.paradoxinteractive.com/games/cities-skylines-ii/features/citizen-simulation-lifepath

## 후보 검증 결과

- 기존 Core (99), 기존 도로/설정 adapter fixture (26), 현지화 mock (1,548), 최적화 Core/adapter fixture (265), capacity adapter fixture (58) 및 UI (29) 테스트. 모형 ECS/SDK는 실제 게임 바이너리와 런타임 검증을 대체하지 않는다.
- TypeScript 타입 검사 및 production UI bundle 통과. 실제 Windows 모드 SDK 빌드와 게임 내 저장/불러오기, 설치 업그레이드 및 실제 예산 변화는 아직 미검증. PDX는 기존 0.1.0으로 유지한다.
- 전체 최적화는 적어도 8,192 simulation frames와 세 번 이상 관찰 완료 후 작동. 이보다 이전에는 관측 근거가 있는 증원만 개별 추천할 수 있다. 계산 불가·상한 초과 학교는 그대로 유지.
- 개별 학교 마우스 오버 판정은 실제 학교 위치와 옥상 라벨의 화면 투영을 이용한 제한된 영역이다(전체 건물 mesh raycast 아님). 포인터가 게임 UI를 가리지 않도록 클릭 영역과 입력 전달은 반드시 인게임에서 확인.

### 후속 UI 시안 (컴팩트 라벨 · 웃는 화살표)
- 개별 라벨 최소 194rem, 일반/통합 라벨 최소 168rem. 이름/인원 텍스트 추정 길이에 따라 각각 150%까지 확대, 끝에는 말줄임. 높이 64rem, 개별 +/- 버튼 22rem. 기존 그룹 조건은 유지하며 통합 라벨은 조작 버튼을 생성하지 않는다.
- 밝은 하늘색 반투명 유리 느낌과 흰 테두리, 둥근 오른쪽 화살표, 눈 두 개와 미소. 투명 PNG를 사용해 Gameface 호환성을 우선하고 화면의 포인터와 둥근 화살표 끝을 맞춘다. 클릭 가능한 학교 대상에서만 기본 커서를 숨기며 게임 전체 클릭 레이어는 만들지 않는다.
- UI 회귀 30개, TypeScript 검사 및 Webpack 빌드 통과(실게임 입력/렌더링은 별도 검증).
