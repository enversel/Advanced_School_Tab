# Advanced School Tab (AST)

**Cities: Skylines II · v0.1.0 · 첫 실게임 테스트 후보 / First in-game test candidate**

교육 정보 탭과 학교 배치 화면에 자동으로 나타나는 교육 정보 확장 모드입니다. 별도의 좌측 상단 모드 버튼은 만들지 않습니다.

- 교육 탭 학교 유형 체크박스: 초등학교 / 고등학교 / 전문대학·대학교.
- 학교별 유형, 재학생/최대 정원 및 포화도 색상. 유효 정원은 본체와 적용된 업그레이드를 합산합니다.
- 새 학교의 연결된 도로명 기반 기본 이름과 중복 순번. 기존 세이브의 학교 이름 및 사용자가 지정한 이름을 변경하지 않습니다.
- 선택한 학교 재학생의 실제 거주지 분포.
- 학교 배치 시 자동차도로 방향·연결·길이 기반 최단 거리 음영. 초·고등학교는 설정한 제외율 이상인 학교를 후보에서 제외합니다.
- 옵션 → Advanced School Tab → 음영 계산 시 학교 제외 기준: 1~100%, 기본 100%.

이 버전은 공개 배포본이 아닙니다. 실제 CS2 게임 DLL과 교육 패널 확장 위치, 차선 접속 판정 및 전체 지도 표시를 사용자 PC에서 검증해야 합니다. 미확인 데이터는 직선 거리로 대체하지 않습니다. 테스트는 복사한 세이브로 진행하세요.

## English

Passive education information and placement overlays for Cities: Skylines II. Filter school categories, inspect enrollment and **effective** capacity (including installed upgrades), automatically name newly built schools after their connected street, visualize actual student residences, and see road-distance coverage when placing a school. Elementary/high schools at or above the configurable capacity threshold are excluded from the coverage calculation.

The first test candidate has isolated algorithm/UI checks; actual game SDK compilation and in-game verification remain necessary. No independent top-left toolbar button or modification of the education assignment simulation.

- [PLAN.md](PLAN.md): requirements and design.
- [BUILD.md](BUILD.md): Windows build and test instructions.
- [Implementation and validation status](docs/V1_VALIDATION.md).

Korean and English UI; English fallback for other locales. No additional mod dependency is required by the current source. Do not publish before in-game validation.
