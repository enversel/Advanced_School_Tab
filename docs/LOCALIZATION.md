# Advanced School Tab 현지화 방향성 및 용어 조사

조사일: 2026-12-25 (KST). 지원 언어는 [Metro Studio의 현지화 문서](https://github.com/enversel/Metro-Studio/blob/main/docs/LOCALIZATION.md) 및 [등록 코드](https://github.com/enversel/Metro-Studio/blob/main/Localization.cs)와 동일한 10개 로케일이다.

**확인**은 공식 게임 개발사 자료 또는 현지 교육기관 문서로 확인된 개념, **적용 제안**은 AST 화면용 번역 선택을 뜻한다. 영어 공식 게임 학교급과 사용자 실게임 한국어 표기 외의 CS2 본편 현지화 문자열을 추출·대조한 것은 아니다. 각국 학제는 서로 정확히 대응하지 않으므로 현지 용어는 게임의 네 가지 고정 학교 유형을 알기 쉽게 구분하기 위한 표기다.

## 1. 게임의 구분을 유지한다

Paradox 공식 [City Services](https://www.paradoxinteractive.com/games/cities-skylines-ii/features/city-services-districts-policies)와 [Citizen Simulation & Lifepath](https://www.paradoxinteractive.com/games/cities-skylines-ii/features/citizen-simulation-lifepath)는 Elementary School, High School, College, University를 별개 건물 유형으로 설명한다. UNESCO의 [ISCED 국제 교육 분류](https://www.uis.unesco.org/en/methods-and-tools/isced)는 언어권 간 학제의 차이를 설명하기 위한 기준이다. AST에서 학교 유형 ID, 도로망 계산, 학생의 교육 단계는 번역과 무관하다. College와 University는 아이콘 및 필터를 공유하지만 실제 통학 접근성 및 수용 인원 계산에서는 별도 유형으로 유지한다.

## 2. 학교와 모드 용어 대조표

| 로케일 (지역) | Elementary | High School | College | University | 접근성 |
|---|---|---|---|---|---|
| en-US 미국 | Elementary School | High School | College | University | Coverage / accessibility |
| ko-KR 대한민국 | 초등학교 | 고등학교 | 전문대학 | 대학교 | 학교 접근성 |
| de-DE 독일 | Grundschule | Weiterführende Schule | Fachhochschule | Universität | Schulerreichbarkeit |
| es-ES 스페인 | Escuela primaria | Instituto de secundaria | Centro de estudios superiores | Universidad | Accesibilidad a centros |
| fr-FR 프랑스 | École primaire | Lycée | Établissement supérieur | Université | Accessibilité des établissements |
| ja-JP 일본 | 小学校 | 高校 | 短期大学 | 大学 | 学校へのアクセス |
| pl-PL 폴란드 | Szkoła podstawowa | Szkoła średnia | Kolegium | Uniwersytet | Dostępność szkół |
| pt-BR 브라질 | Escola de ensino fundamental | Escola de ensino médio | Faculdade | Universidade | Acessibilidade às escolas |
| ru-RU 러시아 | Начальная школа | Средняя школа | Колледж | Университет | Доступность учебных заведений |
| zh-HANS 중국 본토 | 小学 | 高中 | 专科院校 | 大学 | 学校可达性 |

- **en-US:** 공식 영문 네 유형을 그대로 유지. “Enrolled / capacity”는 실제 등록자/업그레이드 포함 정원. “Seat shortage”는 모드가 추산하는 부족분으로 실제 게임의 배정 실패를 단정하지 않는다.
- **ko-KR:** 사용자 실게임 한국어 화면(초등학교·고등학교·전문 대학·대학교)과 기획안의 기존 말투/구조를 유지한다. 모드 표기는 “전문대학”, “학교 접근성”. 체크박스는 “초등학교 표시”, “고등학교 표시”, “대학교 표시”로 고정하며 마지막 항목은 전문대학도 포함한다. 도로 이름의 끝 “ 거리”·“ 도로”만 제거하는 기존 명명 규칙 보존.
- **de-DE:** 독일 KMK의 [교육 경로와 졸업 자격](https://www.kmk.org/bildungsministerkonferenz/bildungsthemen/bildungswege-und-abschluesse.html) 및 [Sekundarstufe I](https://www.kmk.org/bildungsministerkonferenz/vertiefende-bildungsinhalte/bildungswege-und-schulabschluesse/sekundarstufe-i.html) 확인. Gymnasium만을 고등학교로 번역하면 특정 분기 학제로 좁아지므로 넓은 Weiterführende Schule를 채택한다. Fachhochschule는 College의 UI상 근사 대응이며 실제 대학 제도와 등가라는 뜻이 아니다. 긴 복합명사가 잘리지 않는지 확인.
- **es-ES:** 교육부 [교육 과정](https://educagob.educacionfpydeportes.gob.es/curriculo/curriculo-lomloe/menu-curriculos-basicos.html)과 [Bachillerato](https://educagob.educacionfpydeportes.gob.es/ensenanzas/bachillerato.html) 확인. Instituto de secundaria는 중등 교육시설을 나타낸다. Colegio를 College로 그대로 옮기면 초·중등 학교로 오해되기 쉬워 Centro de estudios superiores를 사용한다. Alumno, alumnado, matriculado와 plazas로 등록 및 정원을 표현한다.
- **fr-FR:** 교육부 [학교 조직](https://www.education.gouv.fr/organisation-de-l-ecole-12311)과 [lycée](https://www.education.gouv.fr/reussir-au-lycee/le-lycee-41642) 확인. Collège는 프랑스 하급 중등학교이므로 CS2 College에 쓰지 않는다. Établissement supérieur는 비대학 고등교육시설을 식별하기 위한 넓은 UI 용어다.
- **ja-JP:** 문부과학성 [학교 계통도](https://www.mext.go.jp/content/20240531-mxt_chousa01-000036236-20.pdf) 및 [短期大学](https://www.mext.go.jp/a_menu/koutou/tandai/) 확인. 高等学校의 짧은 표기 高校, 容量보다 定員, 学生만이 아닌 在籍者를 사용한다. 학교 수는 校, 번호는 第2.
- **pl-PL:** 폴란드 정부 [교육 체계 안내](https://www.gov.pl/attachment/5516d567-6883-4d63-8cc4-c79fe868cd99) 확인. Szkoła średnia로 liceum·technikum 등을 포괄한다. Kolegium은 게임 College의 기능적 이름이며 현실 학제와의 일대일 대응은 아니다. 집계 명사는 격변화를 피하도록 “2 · Szkoły średnie”처럼 개수와 항목 제목을 분리한다.
- **pt-BR:** 브라질 [교육기본법](https://www.planalto.gov.br/ccivil_03/leis/l9394compilado.htm) 및 [MEC 고등교육 FAQ](https://portal.mec.gov.br/secretaria-de-educacao-continuada-alfabetizacao-diversidade-e-inclusao/400-secretarias-112877938/seres-regulacao-e-supervisao-da-educacao-superio-1288707557/18540-perguntas-frequentes-seres) 확인. Ensino fundamental과 médio를 구분. Faculdade/Universidade, vagas, matrículas 같은 브라질 현지 표현 선택.
- **ru-RU:** 러시아 교육부 [중등 일반·직업 교육 설명](https://edu.gov.ru/press/11834/oficialnyy-kommentariy-minprosvescheniya-rossii) 확인. Начальная/Средняя школа와 Колледж/Университет로 구분한다. 정원은 места/вместимость, 거리 단위는 м. 수량은 “2 · Средние школы” 형태의 항목 제목 방식으로 복잡한 격변화를 회피한다.
- **zh-HANS:** 중국 교육부 [2025년 교육사업 발전 통계](https://www.moe.gov.cn/jyb_sjzl/sjzl_fztjgb/202607/t20260706_1442870.html)에서 小学, 普通高中, 高职（专科） 등 확인. 간체 표기 사용. 예상 정원 부족은 입학 가능 좌석 부족을 가리키는 入学名额不足으로 표기해 学位(학위)와 구분한다. 학교 수는 所.

## 3. 공통 적용 규칙

- 게임에 설정된 언어가 기준. 기존 이름과 직접 지은 이름은 그대로 유지하며 새 학교가 건설될 때만 도로 이름으로 자동 명명한다. 도로 자체의 고유명이나 건물 에셋 이름을 임의로 번역하지 않는다. 언어를 바꿔도 저장된 이름이 다시 변경되지 않는다.
- 집계 제목은 “고등학교 2개”, “高校 2校”, “高中 2 所”, 영어 및 유럽어는 “2 · Lycées”, “2 · Средние школы”, “2 · Szkoły średnie”처럼 숫자를 앞에 놓고 복수 명사 항목 제목과 분리한다. 좁은 카드에서 이름이 생략되어도 합산 학교 수가 유지되며, 폴란드어·러시아어의 수사에 따른 격변화도 피한다. 개별 학교에는 실제 학교 이름을 표시한다.
- 영문/한국어를 원문으로 하고, 나머지 8개는 의미 보존을 우선한다. 자리표시자 {0}, {1}은 그대로 유지. 초록은 배치 예상 **증가분**, 빨간색 테두리는 재학생 정원 부족의 **추정치**, 파랑은 현재 거리 접근성. 포화 기준은 실제 학생 배정을 바꾸지 않는다.
- 숫자는 UI에서 게임 로케일 기반으로 포맷한다. Cohtml의 Intl 지원 여부 또는 PC 언어와 관계없이 정수 천 단위 구분자를 적용: en/ko/ja/zh는 쉼표, de/es/pt-BR은 점(스페인어 UI 일관성을 위해 네 자리도 그룹화), fr/pl/ru는 줄바꿈 없는 공백. 도넛에는 숫자만, legend의 % 표시는 언어권에 맞게 간격을 둔다. 거리는 현지 문구 안에서 m/м/米로 표기한다.
- 브랜드명 Advanced School Tab, 코드 및 로그 식별자는 유지한다. 지원하지 않는 로케일은 en-US로 폴백한다. zh-CN은 zh-HANS의 별칭으로 허용하되 zh-HANT 및 pt-PT는 이 번역을 강제하지 않는다.

### 번호 이름 예시 (모드 규칙, 현지 관행을 정확히 재현한다고 가정하지 않음)

| 언어 | 두 번째 학교 생성 예시 |
|---|---|
| en-US | Meridale Street Elementary School No. 2 |
| ko-KR | 메리데일 제2초등학교 |
| de-DE | Grundschule Lindenstraße Nr. 2 |
| es-ES | Escuela primaria Calle Mayor n.º 2 |
| fr-FR | École primaire Rue des Lilas n° 2 |
| ja-JP | 桜通り第2小学校 |
| pl-PL | Szkoła podstawowa ul. Lipowa nr 2 |
| pt-BR | Escola de ensino fundamental Rua das Flores nº 2 |
| ru-RU | Начальная школа ул. Садовая № 2 |
| zh-HANS | 学府路第2小学 |

## 4. 구현 및 검증

- `Core/LocaleCatalog.cs`: DLL에 내장된 10언어 문자열, 로케일 정규화 및 이름 생성. 별도 언어 파일의 배포 누락 위험이 없다.
- `Game/Locale.cs`: 기존 CS2 MemorySource 방식으로 UI의 `AdvancedSchoolTab.*` 및 게임 옵션의 `Options.SECTION/TAB/GROUP/OPTION/OPTION_DESCRIPTION` 키 등록. 초기화 버튼과 툴팁까지 포함.
- `Game/SchoolRegistry.cs`: 현재 게임 언어의 도로 이름 기반 학교 자동 명명.
- `UI/src/index.tsx`, `UI/src/policy.ts`: 게임 번역 키를 사용하고 해당 게임 언어의 숫자를 표시. 필터 행의 최소 높이를 유지하면서 긴 번역은 줄바꿈할 수 있다.
- `dotnet run --project Tests/Localization/Localization.csproj -c Release`: 10개 카탈로그의 모든 문자열, 자리표시자, 옵션 매핑, 영어 폴백, 중국어 별칭, 새 학교 명명 중복 방지 검증(모의 SDK).
- `npm --prefix UI test`, `npm --prefix UI run typecheck`, `npm --prefix UI run build`: 숫자 포맷, 실제 UI 컴포넌트의 로케일 연동 등 검증.
- 출시 전 실제 게임에서 각 언어로 전환하고 교육 정보 탭/학교 배치 미리보기/옵션 리셋의 문자열 및 글꼴, 줄바꿈/잘림을 점검한다. 도로에 새 학교를 같은 급으로 2개 배치하여 자동 명명도 검증한다. 모의 SDK 및 UI 테스트는 Windows 게임 SDK 컴파일이나 각 언어의 실제 렌더링을 대체하지 않는다.
