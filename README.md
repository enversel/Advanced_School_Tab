# Advanced School Tab (AST)

**Cities: Skylines II · v0.1.0**

[한국어](#한국어) · [English](#english)

## 한국어

학교가 부족한 곳에 학교를 지어야 하는데, 정작 어느 학교가 포화 상태인지, 시민들이 얼마나 멀리 통학하는지 알기 어렵지 않으셨나요?

Advanced School Tab은 기존 교육 정보 탭과 학교 배치 화면에 학교별 정원 및 통학 접근성 정보를 추가하는 모드입니다. 별도의 모드 버튼 없이 게임의 기존 UI에서 바로 사용할 수 있습니다.

### 주요 기능

- **학교별 정보 표시:** 학교급별 육각형 픽토그램(초등학교 리본, 고등학교 넥타이, 전문대학·대학교 학사모), 학교 이름, 재학생/최대 정원 및 포화도 도넛. 증축으로 늘어난 정원도 반영합니다.
- **학교급 필터 및 자동 그룹화:** 교육 정보 탭에서 초등학교, 고등학교, 대학교(전문대학 포함)를 독립적으로 표시하거나 숨길 수 있습니다. 겹치는 같은 학교급의 라벨은 재학생과 정원을 합산하고, 확대하면 개별 라벨로 돌아갑니다.
- **자동 학교 이름:** 새로 건설한 학교는 연결된 도로명을 기본 이름에 사용하며, 같은 도로의 같은 학교급에는 중복을 피하도록 순번을 부여합니다. 기존 학교나 직접 이름을 정한 학교는 변경하지 않습니다.
- **실제 재학생 거주지:** 학교를 선택하면 해당 학교 재학생의 거주지 분포를 확인할 수 있습니다.
- **학교 접근성:** 새 학교 배치 시 주거 건물 위에 같은 교육 단계 학교까지의 자동차도로 거리 기반 파란색 막대를 표시합니다. 가까울수록 막대가 더 많이 채워집니다.
- **배치 예상 효과:** 새 학교를 도로에 연결한 채 미리보기만 해도 예상 접근성 개선분이 초록색으로 표시됩니다.
- **정원 부족 예측:** 동일 교육 단계의 재학생과 학교별 유효 정원을 바탕으로 가까운 거리부터 가상 배정하여 정원이 부족할 것으로 예상되는 거주지의 막대에 빨간색 테두리를 표시합니다.

### 이용 안내

1. 모드를 활성화한 뒤 도시를 불러옵니다.
2. 게임의 **교육 정보 탭**을 열어 학교 정보를 조회하거나 표시할 유형을 선택합니다.
3. 학교를 선택하여 재학생 거주지를 확인하거나, 새 학교 배치 화면에서 파란색(현재 접근성), 초록색(예상 개선분), 빨간색 테두리(예상 정원 부족)를 확인합니다.

모드 옵션에서는 접근성 계산에서 제외할 초등학교·고등학교의 포화도 기준(기본 **95%**)과 통학 거리 한계를 각각 설정할 수 있습니다. 통학 거리 한계는 초등학교 **4km**, 고등학교 **4km**, 전문대학·대학교 **8km**가 기본이며, 250m부터 10km까지 250m 단위로 조절할 수 있습니다. 거리 한계에서 접근성은 0%가 됩니다. **기본값으로 재설정**을 누르면 네 설정값이 모두 초기화됩니다.

- 접근성은 직선거리가 아닌 자동차도로의 연결과 방향, 차선 길이를 사용한 추정치입니다. 실제 게임의 경로 탐색과 결과가 완전히 일치하지 않을 수 있습니다.
- 빨간색 테두리는 확인된 재학생의 거주지와 학교 정원에 따른 가상 배정 결과입니다. 전체 인구나 아직 입학하지 않은 학생까지 포함한 수요 예측이 아니며, 실제 학생 배정이나 통학 경로를 변경하지 않습니다.
- 도로 또는 거주지 자료가 확인되지 않는 경우 수치를 임의로 추정하지 않습니다.
- 별도로 요구되는 모드는 없습니다. 다른 모드와의 모든 조합을 검증한 것은 아니므로 중요한 도시를 열기 전에 세이브 사본으로 확인하는 것을 권장합니다.
- 지원 언어: 한국어, 영어, 독일어, 스페인어(스페인), 프랑스어, 일본어, 폴란드어, 포르투갈어(브라질), 러시아어, 중국어(간체).

### 문의 및 라이선스

버그나 개선 의견은 [GitHub Issues](https://github.com/enversel/Advanced_School_Tab/issues)에 알려주세요. 게임 버전, 재현 방법 및 가능하면 스크린샷과 `AdvancedSchoolTab.Mod.log`를 함께 첨부해 주시면 도움이 됩니다.

이 프로젝트의 소스 코드는 [GNU General Public License v3.0 (GPL-3.0)](LICENSE)에 따라 배포됩니다.

---

## English

Have you ever tried to decide where to build the next school, only to find it difficult to tell which schools are already full or how far students travel?

Advanced School Tab adds school-level enrollment, capacity and road accessibility information to the existing Education infoview and school placement screen in Cities: Skylines II. There is no separate mod toolbar button.

### Features

- **School information:** Each school gets a type-specific hexagonal icon (ribbon for elementary, tie for high school, and graduation cap for college/university), its name, enrolled students, effective capacity including upgrades, and an occupancy donut chart.
- **Independent filters and automatic grouping:** Show or hide elementary schools, high schools, and colleges/universities independently. Overlapping cards of the same school tier show combined enrollment and capacity; zoom in to reveal individual labels again.
- **Automatic school names:** Newly built schools are named after their connected streets, with numbers to distinguish schools of the same tier on the same street. Existing and manually assigned names are preserved.
- **Student residences:** Select a school to see where its enrolled students live.
- **School accessibility:** While placing a school, blue bars above residential buildings indicate driving-road distance to existing schools of the selected education tier. Closer schools produce fuller bars.
- **Placement preview:** Connect a school preview to a road to see the predicted increase in accessibility in green, before committing to construction.
- **Capacity shortage estimate:** Red borders indicate residences where a nearest-first hypothetical allocation of known enrolled students and available school capacity predicts a seat shortage.

### How to use

1. Enable the mod and load a city.
2. Open the game's **Education infoview** to inspect schools or filter them by type.
3. Select a school to inspect student residences, or start placing a school to see blue bars (current accessibility), green segments (predicted improvement), and red borders (estimated seat shortage).

In the mod settings, set the capacity exclusion threshold for elementary and high schools (default **95%**) and individual commuting-distance limits: elementary **4 km**, high school **4 km**, and college/university **8 km**. Each distance can be adjusted from 250 m to 10 km in steps of 250 m. Accessibility reaches zero at the distance limit. Use **Reset to defaults** to restore all four values.

- Accessibility is estimated using connected, directed car-road lanes and their lengths, not straight-line distance. It may differ from the game's actual route calculation.
- Red borders are based on hypothetical allocation of known enrolled students and effective school capacity. They do not represent all residents or students who have not yet enrolled, and the mod does not alter actual school assignments or commuting routes.
- Unknown road or residence data is not replaced with invented estimates.
- No additional mod dependencies are required. Not every combination of mods has been tested; use a copy of an important save when testing compatibility.
- Supported languages: Korean, English (US), German, Spanish (Spain), French, Japanese, Polish, Portuguese (Brazil), Russian, and Simplified Chinese.

### Feedback and license

Please report bugs and suggestions through [GitHub Issues](https://github.com/enversel/Advanced_School_Tab/issues). Include your game version, reproduction steps, and, if possible, screenshots and `AdvancedSchoolTab.Mod.log`.

The source code is distributed under the [GNU General Public License v3.0 (GPL-3.0)](LICENSE).

### Development

- [Design and implementation plan](PLAN.md)
- [Windows build and test guide](BUILD.md)
- [Implementation and validation history](docs/V1_VALIDATION.md)
- [Localization research and conventions (10 languages)](docs/LOCALIZATION.md)
