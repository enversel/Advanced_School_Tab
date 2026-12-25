# AST v0.2 개발 계획 · 분석 · 설계 (test candidate)

## 목표와 UI
- 교육 정보 탭의 개별 학교 라벨에 작은 `− / +` 버튼을 추가한다. 클릭 1회는 현재 합산 정원의 100명 변화이고 끝점은 250–10,000명으로 제한한다. 기존 정원이 범위를 벗어나면 범위 안으로 향하는 첫 클릭에서 100명 증감 후 범위로 제한한다. 그룹 라벨은 여러 학교를 대표하므로 조정 금지.
- 화면 1시(우상단, 기본 툴바 아래)에 모든 학교 인원 최적화 및 개별 학교 인원 최적화 버튼을 추가한다. 모든 학교 변경 전에 붉은 저장 경고와 명시적 확인. 학교 배치 중에는 변경 금지.
- 개별 모드: 기본 게임 커서 유지. 활성화 시 토글 버튼 분홍색 및 “학교에 마우스를 올려주세요”. 개별 학교 핀 또는 라벨에 마우스 오버 → 예상 지역 통학 수요·정원 부족·추천 정원·유지비 비율 또는 계산 불가 사유. 추천이 안전하게 계산된 경우만 클릭 적용. ESC/모드 토글/교육 탭 종료 시 취소.
- 기존 10개 언어, 설치된 학교 업그레이드, 학교 필터, 접근성 색상과 기존 게임 학사모 복원 유지.

## 실제 게임 API 분석 (1.7.0f1 설치본 Game.dll 읽기 전용 메타데이터)
- `Game.Buildings.School`에는 인스턴스 정원 필드가 없다. `Game.Prefabs.SchoolData.m_StudentCapacity`는 공유 프리팹 정원. 모든 학교에 영향을 주는 공유 프리팹 수정 금지.
- `Game.Buildings.InstalledUpgrade.m_Upgrade/m_OptionMask`, `PrefabRef.m_Prefab`, `UpgradeUtils.TryGetCombinedComponent/CombineStats`를 확인. 정원은 `SchoolData.Combine`에서 부호 있는 정수 덧셈, 나머지 필드는 합산/교육 단계 최대값이다.
- `CityServiceUpkeepSystem.GetUpkeepModifierData`는 설치 업그레이드의 `UpkeepModifierData`를 합성한다. `m_Resource/m_Multiplier`로 게임의 유지비 항목 자체에 비례 배율 적용. 인건비 등 게임이 별도로 계산하는 비용은 별도이며 유틸리티 소비/건설비는 손대지 않음.
- `UpgradesSection.OnProcess`는 설치 업그레이드 프리팹의 `UIObjectData`가 있을 때만 목록에 추가하므로 데이터 전용 보정 엔티티는 일반 건설/Upgrade UI에 광고하지 않는다.
- `InstalledUpgrade`는 런타임 버퍼이고 `Game.Serialization.InstalledUpgradeSystem`이 실제 업그레이드의 Owner 등을 사용해 로드 시 복구한다. 보정 엔티티는 실제 건물, Owner, ServiceUpgrade, UIObjectData, PrefabData 없이 Disabled로 생성하고 저장 전에 분리/파괴한다. 학교 본체와 원본 PrefabRef는 변경하지 않는다. 직렬화는 학교에 부착한 정수 오프셋 ISerializable 컴포넌트만. 게임 SerializerSystem.SetDirty 및 BeginPrefabSerializationSystem 이전 훅 사용. 저장 종료 후 재생성. 이전·철거·업그레이드 도구 활성 중에는 임시 보정을 분리하고 종료 시 다시 적용한다. 다른 세이브로 넘어가기 전과 모드 종료에도 정리. 복사본 세이브에서 실제 확인 필요.
- 현재 재학생은 `Game.Citizens.Student`, 학교 Student 버퍼로 파악 가능. `HasSchoolSeeker.m_Seeker` → `SchoolSeeker.m_Level`로 실제 입학 탐색자를 관찰한다. 다만 짧게 존재하는 검색 엔티티만 사용하면 일시정지·이미 배치된 학생·만석으로 검색이 끝난 시민을 놓친다. 1차 실게임 로그에서 12분 동안 관측 탐색자 0명, 부분 결과 34/43개 학교가 반복됨. 후속 수정은 교육 정보 패널의 네이티브 `UpdateEligibilityJob` 조건 및 입학 확률을 이용한 거주 시민 수요 스냅샷으로 전환하고, 실제 학생 거주지도 함께 배분한다. 이는 정확한 대기명단 또는 실제 통학 경로 재현이 아닌 계획용 추정치다.

## 구현 구조
1. `CapacityAdjustmentPolicy`: 범위/100 단위, 정원 offset, 유지비 비율, 자동 적용의 현재 재학생 보존. 업그레이드 포함 바닐라 정원이 100%; 물리 업그레이드 변경 시 기존 offset을 보존하여 새 정원 반영, 범위 제한.
2. `AstCapacitySystem`: 실학교/버퍼/프리팹/기존 재학생 검증. 각 학교마다 독립 런타임 보정 요소 하나. 실제 합산된 정원을 재조회하여 검증 실패 시 되돌리고 변경 기능 중지. 기존 학생 이탈/삭제를 직접 수행하지 않는다. 수동 감소시 게임 자체의 과포화 동작은 발생할 수 있다. 자동 최적화는 재학생 수 아래로 감소하지 않는다(재학생 10,000명 초과 학교는 보존).
3. `CapacityOptimizer`: 교육 단계별 실제 재학생 거주지 및 네이티브 적합 조건/입학 확률을 반영한 미재학생의 기대 수요(실제 SchoolSeeker는 중복 없이 1명). 자동차도로 기준 사용자가 설정한 통학 한계(기본 초·고교 4km, 전문대·대학 8km) 안에서 가상 배분. 만석 학교를 포함하며 실제 통학 학교는 변경하지 않는다. 추천은 원본 정원(물리 증축 포함)을 기준으로 가까운 순서대로 좌석을 배정하고, 남은 학생을 가장 가까운 거리 내 학교에 한 번만 귀속시킨 뒤 (배정 + 잔여) × 1.1을 올림한다. 기존 실제 재학생 수보다 낮지 않도록 250–10,000명 범위/100명 단위를 적용한다. AST에서 바꾼 정원을 추천 계산의 입력으로 재사용하지 않아 반복 적용으로 정원이 불어나지 않는다. 현재 유효 정원을 기준으로 별도로 동일한 가까운 순서 배정을 실행해 거리 내 잔여 학생을 예상 정원 부족으로 표시한다(기존 빨간 테두리 계산은 재학생만, 최적화는 예상 미재학 수요 추가). 거리 내 통학 가능한 학교가 없는 학생은 정원 증설만으로 해결할 수 없어 별도 집계. 불완전·미계산 학교는 안전한 값만 적용하고 나머지는 유지. 단일 학교 클릭 직전에 재검증, 전체 적용은 개수 표시·두 번 클릭 확인 및 성공/실패/변경 없음 상태 표시.
4. 기존 UI 문자열/바인딩: 현재 기준 정원, 예상 정원, 유지비 비율, 적용 가능 여부. 로딩/배치/정보 부족/그룹/다른 도시에서 전달된 오래된 Entity Index:Version의 버튼은 무시.
5. 실제 인게임 검증: 복사한 세이브(원본 보존)에서 동일 프리팹 학교 A/B 격리, 업그레이드 전후 기본과 비용 변화, 250/10000 경계, 100단위 증감, 학교 배치와 학생 거주지, 필터/집계, 개별 호버·클릭/ESC, 전체 확인, 일시정지/가동, 다른 도시 로딩, 저장→재실행, 모드 비활성 후 원본 학교 유지, 철거/이전/업그레이드, 비용 패널과 실제 예산, 로그 오류 없음. 검증 전 배포 또는 모드 제거 호환성 보장 금지.

## 참고
- https://ps1ke.github.io/Cities-Skylines-2-Modding-Guide/Game/Prefabs/UpgradeUtils/
- https://ps1ke.github.io/Cities-Skylines-2-Modding-Guide/Game/Simulation/CityServiceUpkeepSystem/
- https://ps1ke.github.io/Cities-Skylines-2-Modding-Guide/Game/Simulation/FindSchoolSystem/
- https://www.paradoxinteractive.com/games/cities-skylines-ii/features/citizen-simulation-lifepath

## 후보 검증 결과

- 기존 Core (99), 기존 도로/설정 adapter fixture (26), 현지화 mock (1,548), 최적화 Core/adapter fixture (282), capacity adapter fixture (58) 및 UI (37) 테스트. 모형 ECS/SDK는 실제 게임 바이너리와 런타임 검증을 대체하지 않는다.
- TypeScript 타입 검사 및 production UI bundle 통과. 1차 Windows SDK 빌드 및 게임 내 수동 정원/유지비·저장/불러오기 통과(사용자 테스트). 후속 수요 계산/최적화 UI 후보의 Windows SDK 및 실제 게임 검증은 아직 필요. PDX는 기존 0.1.0으로 유지한다.
- 기존 8,192 simulation frames 대기 방식은 폐기. 네이티브 적합 인구 스냅샷을 프레임 분할로 수집하므로 일시정지 중에도 계산 가능. 불완전 수요·상한 초과 학교는 안전하지 않은 변경을 적용하지 않고 사유를 표시.
- 개별 학교 마우스 오버 판정은 실제 학교 위치와 옥상 라벨의 화면 투영을 이용한 제한된 영역이다(전체 건물 mesh raycast 아님). 포인터가 게임 UI를 가리지 않도록 클릭 영역과 입력 전달은 반드시 인게임에서 확인.

### 후속 UI (컴팩트 라벨 · 기본 커서 유지)
- 개별 라벨 최소 194rem, 일반/통합 라벨 최소 168rem. 이름/인원 텍스트 추정 길이에 따라 각각 150%까지 확대, 끝에는 말줄임. 높이 64rem, 개별 +/- 버튼 22rem. 기존 그룹 조건은 유지하며 통합 라벨은 조작 버튼을 생성하지 않는다.
- 1차 게임 검증에서 웃는 화살표가 네이티브 커서를 대체하지 못하고 따라다니는 현상 확인. 사용자 요청에 따라 인공 커서와 관련 이미지 코드를 제거하고 분홍색 개별 최적화 토글로 변경.
- 1차 실제 게임 테스트: 수동 ±100/정원 범위/유지비 비례, 그룹 라벨 조정 버튼 미표시, 저장·다시 불러오기 통과. 전체 최적화와 실제 수요 기반 추천은 후속 후보로 재검증 필요.
