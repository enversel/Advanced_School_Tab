# Advanced School Tab (AST)

<img src="Properties/Thumbnail.png" width="144" alt="Advanced School Tab">

**Stop guessing where to build your next school. 🎓**

Cities: Skylines II · v0.1.0 · Windows · No required mods

[Paradox Mods (ID 174023)](https://mods.paradoxplaza.com/mods/174023/Windows) · [English](#english) · [한국어](#한국어)

## English

Open the **Education infoview** and see which schools are filling up, where students live, and where another school could make a difference. No extra toolbar button!

### What can you do?

- 🏫 **Find your schools:** type-specific icons, names, enrollment and capacity (including upgrades), with occupancy charts. Nearby schools of the same type group together as you zoom out.
- 🏷️ **Name schools automatically:** new schools take their street's name; duplicates get a number. Existing names stay intact.
- 👥 **See where students live:** select a school to view its enrolled students' residences.
- 📍 **Plan a new school:** move the building preview along a road and see the difference before you build.

| Map bar | Meaning |
| --- | --- |
| 🟦 Blue | Current road accessibility to schools of the same education tier |
| 🟩 Green | Predicted accessibility improvement at the preview location |
| 🟥 Red outline | Estimated shortage of seats |

**Make it yours:** filter school types in the Education infoview. Customize the capacity exclusion threshold for elementary/high schools (95% by default) and commute limits (4 / 4 / 8 km), or reset to defaults.

Accessibility uses the car-road network, not straight-line distance. Seat shortages are estimates based on known enrolled students; AST does not change the game's student assignments or routes. Back up important saves when testing mod compatibility.

---

## 한국어

**학교, 이제 감으로 짓지 마세요! 🎓**

교육 정보 탭을 열면 학교가 얼마나 찼는지, 학생들이 어디에 사는지, 새 학교는 어디에 지어야 할지 한눈에 알아볼 수 있어요. 별도의 모드 버튼도 필요 없습니다.

### 주요 기능

- 🏫 **학교 찾아보기:** 학교급별 아이콘, 이름, 재학생/정원(증축 포함), 포화도. 축소하면 가까운 같은 학교급끼리 합쳐집니다.
- 🏷️ **자동 이름:** 새 학교에 도로 이름과 순번을 붙입니다. 기존 이름은 유지합니다.
- 👥 **학생 거주지:** 학교를 선택하면 실제 재학생의 거주지를 확인할 수 있습니다.
- 📍 **새 학교 계획:** 도로에 학교를 미리 올려놓고 건설 전 기대 효과를 확인하세요.

| 막대 색상 | 의미 |
| --- | --- |
| 🟦 파랑 | 같은 학교급까지 현재 자동차도로 접근성 |
| 🟩 초록 | 해당 위치에 건설할 때 예상 개선분 |
| 🟥 빨간 테두리 | 예상 정원 부족 |

**내 도시 맞춤 설정:** 학교 유형 필터, 초·고등학교 포화 제외율(기본 95%), 통학 거리 한계(초등 4km / 고등 4km / 대학·전문대 8km), 기본값 재설정을 지원합니다.

접근성은 직선거리가 아닌 자동차도로 거리이며, 정원 부족은 확인된 재학생에 기반한 추정치입니다. 게임의 실제 학생 배정이나 통학 경로는 변경하지 않습니다. 호환성 확인 시 중요 세이브는 복사해서 사용하세요.

---

### Languages / 지원 언어

English · 한국어 · Deutsch · Español · Français · 日本語 · Polski · Português (Brasil) · Русский · 简体中文

### Feedback & License / 문의 및 라이선스

[Report a bug or suggest a feature](https://github.com/enversel/Advanced_School_Tab/issues) · [GPL-3.0](LICENSE)

### In development / 개발 중 (main)

A capacity-management test candidate is now in development: per-school ±100 seats (250–10,000), proportional service upkeep, and estimated capacity optimization based on observed enrollment requests and road accessibility. **This is not the published PDX v0.1.0.** Test on a duplicate save before using it on your city. Recommendations are not an exact waiting list; unverified/oversized schools are skipped by bulk optimization.

개별 정원 ±100명(250~10,000), 유지비 비례, 실제 입학 탐색자와 도로 접근성을 바탕으로 예상 정원을 제안/적용하는 기능은 main의 테스트 후보입니다. 공개 PDX 버전과 구분하며 반드시 복사본 세이브에서 검증하세요. 정확한 대기자 명단이 아닌 추정이며 불확실하거나 상한 초과인 학교는 일괄 변경하지 않습니다.

[Capacity feature design & validation](docs/CAPACITY_OPTIMIZATION.md) · [Build & test](BUILD.md) · [Publishing](docs/PUBLISH.md) · [Localization](docs/LOCALIZATION.md) · [Development plan](PLAN.md)
