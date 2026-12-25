using System;
using System.Collections.Generic;
using System.Globalization;
using Colossal;
using Colossal.Localization;
using Game.SceneFlow;

namespace AdvancedSchoolTab
{
    internal static class Locale
    {
        private static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            { "Elementary", new[] {"Elementary School", "초등학교"} },
            { "HighSchool", new[] {"High School", "고등학교"} },
            { "College", new[] {"College", "전문대학"} },
            { "University", new[] {"University", "대학교"} },
            { "ElementaryGroup", new[] {"Elementary schools: {0}", "초등학교 {0}개"} },
            { "HighSchoolGroup", new[] {"High schools: {0}", "고등학교 {0}개"} },
            { "CollegeGroup", new[] {"Colleges: {0}", "전문대학 {0}개"} },
            { "UniversityGroup", new[] {"Universities: {0}", "대학교 {0}개"} },
            { "PreviewGain", new[] {"Green: predicted improvement", "초록: 배치 예상 개선분"} },
            { "PreviewCalculating", new[] {"Calculating placement preview…", "배치 예상 효과 계산 중…"} },
            { "PreviewRoad", new[] {"Connect preview to a road to estimate", "미리보기 학교를 도로에 연결하면 예상 효과 표시"} },
            { "PreviewUnavailable", new[] {"Preview road connection unavailable", "미리보기 도로 연결 미확인"} },
            { "CapacityShortage", new[] {"Red frame: estimated seat shortage", "빨간 테두리: 예상 정원 부족"} },
            { "CapacityPending", new[] {"Student/capacity estimate not yet available", "학생·정원 분석 미확인"} },
            { "DemandMissing", new[] {"Student residences unknown", "재학생 거주지 미확인"} },
            { "CoverageScale", new[] {"Full ≤{0} m · empty ≥{1} m", "{0}m 이내 가득 참 · {1}m 이상 비어 있음"} },
            { "OnlyElementary", new[] {"Show elementary schools", "초등학교 표시"} },
            { "OnlyHigh", new[] {"Show high schools", "고등학교 표시"} },
            { "OnlyHigher", new[] {"Show colleges and universities", "대학교 표시"} },
            { "FilterTitle", new[] {"School display", "학교 표시"} },
            { "Students", new[] {"Enrolled / capacity", "재학생 / 최대 인원"} },
            { "Coverage", new[] {"Road distance to eligible schools", "기준 미만 학교까지 자동차도로 거리"} },
            { "Residence", new[] {"Homes of enrolled students", "실제 재학생 거주지"} },
            { "MissingHomes", new[] {"Some residences are unknown", "일부 재학생의 거주지 미확인"} },
            { "Calculating", new[] {"Calculating road network…", "도로망 계산 중…"} },
            { "NoSchools", new[] {"No schools of this type", "해당 유형 학교 없음"} },
            { "AllExcluded", new[] {"No schools below exclusion threshold", "제외 기준 미만 학교 없음"} },
            { "MissingData", new[] {"Some school or road access data is unavailable", "일부 학교 또는 도로 접속 정보 미확인"} },
            { "Unsupported", new[] {"Road data unavailable; see AST log", "도로 자료 확인 불가 · AST 로그 확인"} },
            { "Unreachable", new[] {"Unreachable road access", "도로 경로 없음"} },
            { "Threshold", new[] {"Exclude at or above", "다음 비율 이상 제외"} },
            { "FilterUnavailable", new[] {"Education panel integration unavailable; see AST log", "교육 패널 연결 미확인 · AST 로그 확인"} },
            { "NearFar", new[] {"Near → far", "가까움 → 멂"} },
            { "Density", new[] {"Few → many students", "재학생 적음 → 많음"} },
            { "Group", new[] {"Coverage", "학교 접근성"} },
            { "ElementaryDistance", new[] {"Elementary school commute limit (m)", "초등학교 통학 거리 한계 (m)"} },
            { "HighDistance", new[] {"High school commute limit (m)", "고등학교 통학 거리 한계 (m)"} },
            { "HigherDistance", new[] {"College / university commute limit (m)", "대학교·전문대학 통학 거리 한계 (m)"} },
            { "DistanceDesc", new[] {"The accessibility bar reaches zero at this road distance. Students at or beyond it are outside the estimated commute range. Does not modify actual game enrollment.", "자동차도로 거리 기준입니다. 설정 거리 이상에서 접근성은 0%, 통학 예측 범위 밖으로 처리합니다. 게임의 실제 학생 배정에는 영향이 없습니다."} },
            { "Option", new[] {"School exclusion threshold (%)", "접근성 계산 시 학교 제외 기준 (%)"} },
            { "OptionDesc", new[] {"Exclude elementary and high schools at or above this percentage of upgraded capacity. Does not change enrollment or label colors.", "업그레이드 합산 정원 대비 설정값 이상인 초·고등학교를 접근성 계산에서 제외합니다. 실제 정원과 라벨 색상은 바뀌지 않습니다."} }
        };

        internal static bool IsKorean
        {
            get
            {
                // Do not depend on an unverified compile-time locale property.
                try
                {
                    var manager = GameManager.instance?.localizationManager;
                    if (manager != null)
                    {
                        foreach (string member in new[] { "activeLocaleId", "activeLocale" })
                        {
                            var prop = manager.GetType().GetProperty(member);
                            if (prop?.GetValue(manager) is string locale && !string.IsNullOrEmpty(locale))
                                return locale.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                        }
                    }
                }
                catch { }
                return CultureInfo.CurrentUICulture.Name.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
            }
        }
        private static string Text(string key, bool ko) => Texts[key][ko ? 1 : 0];
        internal static void Register(Setting setting)
        {
            var manager = GameManager.instance?.localizationManager;
            if (manager == null) return;
            foreach (string locale in manager.GetSupportedLocales())
            {
                bool ko = locale.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                var entries = new Dictionary<string, string>();
                foreach (var kv in Texts) entries["AdvancedSchoolTab." + kv.Key] = kv.Value[ko ? 1 : 0];
                string page = setting.id;
                entries["Options.SECTION[" + page + "]"] = "Advanced School Tab";
                entries["Options.TAB[" + page + "." + Setting.TabGeneral + "]"] = ko ? "일반" : "General";
                entries["Options.GROUP[" + page + "." + Setting.GroupCoverage + "]"] = Text("Group", ko);
                string property = page + "." + nameof(Setting) + "." + nameof(Setting.CoverageExclusionPercent);
                entries["Options.OPTION[" + property + "]"] = Text("Option", ko);
                entries["Options.OPTION_DESCRIPTION[" + property + "]"] = Text("OptionDesc", ko);
                foreach(var item in new[] {
                    (nameof(Setting.ElementaryDistanceMeters),"ElementaryDistance"),
                    (nameof(Setting.HighSchoolDistanceMeters),"HighDistance"),
                    (nameof(Setting.HigherDistanceMeters),"HigherDistance")})
                {
                    string key=page+"."+nameof(Setting)+"."+item.Item1;
                    entries["Options.OPTION["+key+"]"]=Text(item.Item2,ko);
                    entries["Options.OPTION_DESCRIPTION["+key+"]"]=Text("DistanceDesc",ko);
                }
                manager.AddSource(locale, new MemorySource(entries));
            }
        }
    }
}
