using System;
using System.Collections.Generic;
using System.Globalization;

namespace AdvancedSchoolTab.Core
{
    // Embedded in the DLL: installing/updating the mod cannot leave behind a
    // stale or missing external language pack. Column order is fixed.
    public static class LocaleCatalog
    {
        public static readonly IReadOnlyList<string> Locales = Array.AsReadOnly(new[]{
            "en-US","ko-KR","de-DE","es-ES","fr-FR","ja-JP","pl-PL","pt-BR","ru-RU","zh-HANS"
        });
        private static readonly Dictionary<string,string[]> Rows = new Dictionary<string,string[]>
        {
            {"Elementary",new[]{"Elementary School","초등학교","Grundschule","Escuela primaria","École primaire","小学校","Szkoła podstawowa","Escola de ensino fundamental","Начальная школа","小学"}},
            {"HighSchool",new[]{"High School","고등학교","Weiterführende Schule","Instituto de secundaria","Lycée","高校","Szkoła średnia","Escola de ensino médio","Средняя школа","高中"}},
            {"College",new[]{"College","전문대학","Fachhochschule","Centro de estudios superiores","Établissement supérieur","短期大学","Kolegium","Faculdade","Колледж","专科院校"}},
            {"University",new[]{"University","대학교","Universität","Universidad","Université","大学","Uniwersytet","Universidade","Университет","大学"}},
            {"ElementaryGroup",new[]{"{0} · Elementary schools","초등학교 {0}개","{0} · Grundschulen","{0} · Escuelas primarias","{0} · Écoles primaires","小学校 {0}校","{0} · Szkoły podstawowe","{0} · Escolas de ensino fundamental","{0} · Начальные школы","小学 {0} 所"}},
            {"HighSchoolGroup",new[]{"{0} · High schools","고등학교 {0}개","{0} · Weiterführende Schulen","{0} · Institutos","{0} · Lycées","高校 {0}校","{0} · Szkoły średnie","{0} · Escolas de ensino médio","{0} · Средние школы","高中 {0} 所"}},
            {"CollegeGroup",new[]{"{0} · Colleges","전문대학 {0}개","{0} · Fachhochschulen","{0} · Centros de estudios superiores","{0} · Établissements supérieurs","短期大学 {0}校","{0} · Kolegia","{0} · Faculdades","{0} · Колледжи","专科院校 {0} 所"}},
            {"UniversityGroup",new[]{"{0} · Universities","대학교 {0}개","{0} · Universitäten","{0} · Universidades","{0} · Universités","大学 {0}校","{0} · Uniwersytety","{0} · Universidades","{0} · Университеты","大学 {0} 所"}},
            {"PreviewGain",new[]{"Green: predicted improvement","초록: 배치 예상 개선분","Grün: erwartete Verbesserung","Verde: mejora prevista","Vert : amélioration prévue","緑：配置による改善予測","Zielony: przewidywana poprawa","Verde: melhoria prevista","Зелёный: ожидаемое улучшение","绿色：预计改善"}},
            {"PreviewCalculating",new[]{"Calculating placement preview…","배치 예상 효과 계산 중…","Standortvorschau wird berechnet…","Calculando la previsión de ubicación…","Calcul de l’aperçu du placement…","配置効果を計算中…","Obliczanie efektu lokalizacji…","Calculando a previsão de construção…","Расчёт эффекта размещения…","正在计算放置预览…"}},
            {"PreviewRoad",new[]{"Connect preview to a road to estimate","미리보기 학교를 도로에 연결하면 예상 효과 표시","Vorschau zur Berechnung an eine Straße anbinden","Conecta la vista previa a una carretera para estimar el efecto","Reliez l’aperçu à une route pour estimer l’effet","プレビューを道路に接続すると効果を表示","Połącz podgląd z drogą, aby oszacować efekt","Conecte a prévia a uma via para estimar o efeito","Подключите объект в режиме размещения к дороге для оценки","将预览学校连接至道路以估算效果"}},
            {"PreviewUnavailable",new[]{"Preview road connection unavailable","미리보기 도로 연결 미확인","Straßenanbindung der Vorschau nicht verfügbar","Conexión viaria de la vista previa no disponible","Raccordement routier de l’aperçu indisponible","プレビューの道路接続を確認できません","Brak danych o połączeniu podglądu z drogą","Conexão viária da prévia indisponível","Нет данных о подключении объекта к дороге","预览道路连接不可用"}},
            {"CapacityShortage",new[]{"Red frame: estimated seat shortage","빨간 테두리: 예상 정원 부족","Roter Rand: geschätzter Schulplatzmangel","Borde rojo: falta estimada de plazas","Bord rouge : manque de places estimé","赤枠：定員不足の予測","Czerwona ramka: przewidywany brak miejsc","Borda vermelha: falta estimada de vagas","Красная рамка: ожидаемая нехватка мест","红色边框：预计入学名额不足"}},
            {"CapacityPending",new[]{"Student/capacity estimate not yet available","학생·정원 분석 미확인","Schätzung von Schülerzahl und Kapazität noch nicht verfügbar","Aún no hay estimación de alumnado y capacidad","Estimation des effectifs et de la capacité indisponible","在籍者数・定員の推計はまだ利用できません","Szacunek liczby uczniów i miejsc jeszcze niedostępny","Estimativa de alunos e vagas ainda indisponível","Оценка учащихся и мест пока недоступна","学生及招生容量估算尚不可用"}},
            {"DemandMissing",new[]{"Student residences unknown","재학생 거주지 미확인","Wohnorte der Lernenden unbekannt","Domicilios del alumnado desconocidos","Domiciles des élèves et étudiants inconnus","在籍者の居住地不明","Nieznane miejsca zamieszkania uczniów i studentów","Residências dos alunos desconhecidas","Места жительства учащихся неизвестны","在校生住址未知"}},
            {"CoverageScale",new[]{"Full ≤{0} m · empty ≥{1} m","{0}m 이내 가득 참 · {1}m 이상 비어 있음","Voll ≤{0} m · leer ≥{1} m","Llena ≤{0} m · vacía ≥{1} m","Pleine ≤{0} m · vide ≥{1} m","満タン：{0}m以内・空：{1}m以上","Pełny ≤{0} m · pusty ≥{1} m","Cheia ≤{0} m · vazia ≥{1} m","Полная ≤{0} м · пустая ≥{1} м","满格 ≤{0}米 · 空格 ≥{1}米"}},
            {"OnlyElementary",new[]{"Show elementary schools","초등학교 표시","Grundschulen anzeigen","Mostrar escuelas primarias","Afficher les écoles primaires","小学校を表示","Pokaż szkoły podstawowe","Mostrar escolas de ensino fundamental","Показывать начальные школы","显示小学"}},
            {"OnlyHigh",new[]{"Show high schools","고등학교 표시","Weiterführende Schulen anzeigen","Mostrar institutos","Afficher les lycées","高校を表示","Pokaż szkoły średnie","Mostrar escolas de ensino médio","Показывать средние школы","显示高中"}},
            {"OnlyHigher",new[]{"Show colleges and universities","대학교 표시","Hochschulen und Universitäten anzeigen","Mostrar centros superiores y universidades","Afficher les établissements supérieurs et universités","短期大学・大学を表示","Pokaż kolegia i uniwersytety","Mostrar faculdades e universidades","Показывать колледжи и университеты","显示专科院校和大学"}},
            {"FilterTitle",new[]{"School display","학교 표시","Schulen anzeigen","Visualización de centros","Affichage des établissements","学校の表示","Wyświetlanie szkół","Exibição de escolas","Отображение учебных заведений","学校显示"}},
            {"Students",new[]{"Enrolled / capacity","재학생 / 최대 인원","Belegt / Kapazität","Matriculados / capacidad","Inscrits / capacité","在籍者数／定員","Uczący się / pojemność","Matriculados / capacidade","Учащиеся / вместимость","在校生 / 容量"}},
            {"Coverage",new[]{"Road distance to eligible schools","기준 미만 학교까지 자동차도로 거리","Straßenentfernung zu berücksichtigten Schulen","Distancia por carretera hasta centros incluidos","Distance routière aux établissements pris en compte","対象校までの道路距離","Odległość drogowa do uwzględnionych szkół","Distância viária até escolas consideradas","Дорожное расстояние до учитываемых заведений","到符合条件学校的道路距离"}},
            {"Residence",new[]{"Homes of enrolled students","실제 재학생 거주지","Wohnorte der eingeschriebenen Lernenden","Domicilios del alumnado matriculado","Domiciles des inscrits","在籍者の居住地","Miejsca zamieszkania uczących się","Residências dos alunos matriculados","Места жительства зачисленных учащихся","实际在校生住址"}},
            {"MissingHomes",new[]{"Some residences are unknown","일부 재학생의 거주지 미확인","Einige Wohnorte sind unbekannt","Se desconocen algunos domicilios","Certains domiciles sont inconnus","一部の居住地が不明です","Niektóre adresy są nieznane","Algumas residências são desconhecidas","Некоторые места жительства неизвестны","部分住址未知"}},
            {"Calculating",new[]{"Calculating road network…","도로망 계산 중…","Straßennetz wird berechnet…","Calculando la red viaria…","Calcul du réseau routier…","道路網を計算中…","Obliczanie sieci drogowej…","Calculando a rede viária…","Расчёт дорожной сети…","正在计算道路网络…"}},
            {"NoSchools",new[]{"No schools of this type","해당 유형 학교 없음","Keine Schulen dieses Typs","No hay centros de este tipo","Aucun établissement de ce type","この種類の学校はありません","Brak szkół tego typu","Não há escolas deste tipo","Нет заведений этого типа","没有此类型的学校"}},
            {"AllExcluded",new[]{"No schools below exclusion threshold","제외 기준 미만 학교 없음","Keine Schulen unter dem Ausschlussgrenzwert","Ningún centro por debajo del umbral de exclusión","Aucun établissement sous le seuil d’exclusion","除外基準未満の学校はありません","Brak szkół poniżej progu wykluczenia","Nenhuma escola abaixo do limite de exclusão","Нет заведений ниже порога исключения","没有低于排除阈值的学校"}},
            {"MissingData",new[]{"Some school or road access data is unavailable","일부 학교 또는 도로 접속 정보 미확인","Einige Schul- oder Straßenanbindungsdaten fehlen","Faltan datos de centros o de acceso viario","Certaines données d’établissements ou d’accès routier manquent","一部の学校・道路接続データが不明です","Brak części danych o szkołach lub dostępie drogowym","Faltam dados de algumas escolas ou de acesso viário","Часть данных о заведениях или доступе к дорогам недоступна","部分学校或道路接入数据不可用"}},
            {"Unsupported",new[]{"Road data unavailable; see AST log","도로 자료 확인 불가 · AST 로그 확인","Straßendaten fehlen; siehe AST-Protokoll","Datos viarios no disponibles; consulta el registro de AST","Données routières indisponibles ; voir le journal AST","道路データを取得できません。ASTログを確認","Dane drogowe niedostępne; sprawdź dziennik AST","Dados viários indisponíveis; consulte o log do AST","Данные дорог недоступны; см. журнал AST","道路数据不可用；请查看 AST 日志"}},
            {"Unreachable",new[]{"Unreachable road access","도로 경로 없음","Keine Straßenverbindung","Sin conexión viaria","Aucun accès routier","道路経路なし","Brak połączenia drogowego","Sem rota viária","Нет дорожного маршрута","无可达道路路径"}},
            {"Threshold",new[]{"Exclude at or above","다음 비율 이상 제외","Ausschluss ab","Excluir a partir de","Exclure à partir de","除外基準：","Wyklucz od","Excluir a partir de","Исключать от","达到此比例即排除"}},
            {"FilterUnavailable",new[]{"Education panel integration unavailable; see AST log","교육 패널 연결 미확인 · AST 로그 확인","Bildungspanel nicht verfügbar; siehe AST-Protokoll","Integración del panel educativo no disponible; consulta el registro de AST","Intégration du panneau Éducation indisponible ; voir le journal AST","教育パネルに接続できません。ASTログを確認","Integracja panelu edukacji niedostępna; sprawdź dziennik AST","Integração do painel de educação indisponível; consulte o log do AST","Интеграция панели образования недоступна; см. журнал AST","教育面板集成不可用；请查看 AST 日志"}},
            {"NearFar",new[]{"Near → far","가까움 → 멂","Nah → fern","Cerca → lejos","Près → loin","近い → 遠い","Blisko → daleko","Perto → longe","Близко → далеко","近 → 远"}},
            {"Density",new[]{"Few → many students","재학생 적음 → 많음","Wenige → viele Lernende","Pocos → muchos alumnos","Peu → beaucoup d’inscrits","在籍者：少 → 多","Mało → dużo uczących się","Poucos → muitos alunos","Мало → много учащихся","在校生：少 → 多"}},
            {"Group",new[]{"Coverage","학교 접근성","Schulerreichbarkeit","Accesibilidad a centros","Accessibilité des établissements","学校へのアクセス","Dostępność szkół","Acessibilidade às escolas","Доступность учебных заведений","学校可达性"}},
            {"General",new[]{"General","일반","Allgemein","General","Général","一般","Ogólne","Geral","Общие","常规"}},
            {"ElementaryDistance",new[]{"Elementary school commute limit (m)","초등학교 통학 거리 한계 (m)","Max. Schulweg zur Grundschule (m)","Distancia límite a primaria (m)","Trajet maximal vers l’école primaire (m)","小学校の通学距離上限（m）","Limit dojazdu do szkoły podstawowej (m)","Limite de deslocamento ao ensino fundamental (m)","Предел пути до начальной школы (м)","小学通学距离上限（米）"}},
            {"HighDistance",new[]{"High school commute limit (m)","고등학교 통학 거리 한계 (m)","Max. Schulweg zur weiterführenden Schule (m)","Distancia límite a secundaria (m)","Trajet maximal vers le lycée (m)","高校の通学距離上限（m）","Limit dojazdu do szkoły średniej (m)","Limite de deslocamento ao ensino médio (m)","Предел пути до средней школы (м)","高中通学距离上限（米）"}},
            {"HigherDistance",new[]{"College / university commute limit (m)","대학교·전문대학 통학 거리 한계 (m)","Max. Weg zu Hochschule / Universität (m)","Distancia límite a estudios superiores (m)","Trajet maximal vers le supérieur (m)","短期大学・大学の通学距離上限（m）","Limit dojazdu do kolegium / uniwersytetu (m)","Limite de deslocamento ao ensino superior (m)","Предел пути до колледжа / университета (м)","专科院校及大学通学距离上限（米）"}},
            {"DistanceDesc",new[]{"The accessibility bar reaches zero at this road distance. Students at or beyond it are outside the estimated commute range. Does not modify actual game enrollment.","자동차도로 거리 기준입니다. 설정 거리 이상에서 접근성은 0%, 통학 예측 범위 밖으로 처리합니다. 게임의 실제 학생 배정에는 영향이 없습니다.","Bei dieser Straßenentfernung sinkt die Erreichbarkeit auf null. Ab hier gilt der Weg in der Schätzung als zu weit. Die tatsächliche Zuweisung im Spiel bleibt unverändert.","La barra de accesibilidad llega a cero a esta distancia por carretera. Desde ese punto el trayecto queda fuera de la estimación. No modifica la matriculación real del juego.","La barre d’accessibilité atteint zéro à cette distance routière. Au-delà ou à cette distance, le trajet est hors de la zone estimée. Les inscriptions réelles du jeu restent inchangées.","道路距離がこの値以上になるとアクセス性は0になり、通学圏外として推計します。ゲーム内の実際の在籍先は変更しません。","Pasek dostępności spada do zera przy tej odległości drogowej. Od tej wartości dojazd jest poza szacowanym zasięgiem. Nie zmienia faktycznego przydziału uczniów w grze.","A barra de acessibilidade chega a zero nesta distância viária. A partir dela, o trajeto fica fora da área estimada. Não altera as matrículas reais do jogo.","На этом дорожном расстоянии доступность падает до нуля. При таком и большем расстоянии поездка вне расчётной зоны. Фактическое зачисление в игре не меняется.","道路距离达到或超过此值时，可达性为零，视为超出预计通学范围。不改变游戏中的实际入学分配。"}},
            {"Option",new[]{"School exclusion threshold (%)","접근성 계산 시 학교 제외 기준 (%)","Ausschlussgrenze für Schulen (%)","Umbral de exclusión de centros (%)","Seuil d’exclusion des établissements (%)","学校の除外基準（%）","Próg wykluczenia szkół (%)","Limite de exclusão de escolas (%)","Порог исключения школ (%)","学校排除阈值（%）"}},
            {"OptionDesc",new[]{"Exclude elementary and high schools at or above this percentage of upgraded capacity. Does not change enrollment or label colors.","업그레이드 합산 정원 대비 설정값 이상인 초·고등학교를 접근성 계산에서 제외합니다. 실제 학생 배정과 라벨 색상은 바뀌지 않습니다.","Grund- und weiterführende Schulen werden ab dieser Auslastung ihrer erweiterten Kapazität nicht berücksichtigt. Belegung und Labelfarben bleiben unverändert.","Excluye las escuelas primarias e institutos que alcancen este porcentaje de su capacidad ampliada. No cambia la matriculación ni los colores de las etiquetas.","Exclut les écoles primaires et lycées atteignant ce taux de leur capacité après améliorations. Ne change ni les inscriptions ni les couleurs des étiquettes.","アップグレード後の定員に対する在籍率がこの値以上の小学校・高校をアクセス計算から除外します。在籍先やラベルの色は変えません。","Wyklucza szkoły podstawowe i średnie od tego procentu pojemności wraz z ulepszeniami. Nie zmienia przydziału uczniów ani kolorów etykiet.","Exclui escolas de ensino fundamental e médio a partir dessa ocupação da capacidade ampliada. Não altera matrículas nem cores das etiquetas.","Исключает начальные и средние школы при таком заполнении вместимости с улучшениями или выше. Зачисление и цвета меток не меняются.","小学和高中在达到或超过升级后容量的此比例时，从可达性计算中排除。不改变实际入学分配或标签颜色。"}},
            {"ResetAccessibility",new[]{"Reset to defaults","기본값으로 재설정","Auf Standardwerte zurücksetzen","Restablecer valores predeterminados","Rétablir les valeurs par défaut","既定値に戻す","Przywróć domyślne","Restaurar padrões","Сбросить до значений по умолчанию","恢复默认值"}},
            {"ResetAccessibilityDesc",new[]{"Restore the school exclusion threshold (95%) and commute limits (4,000 / 4,000 / 8,000 m).","학교 제외 기준(95%)과 통학 거리 한계(4,000 / 4,000 / 8,000m)를 기본값으로 되돌립니다.","Ausschlussgrenze (95 %) und Schulweggrenzen (4.000 / 4.000 / 8.000 m) wiederherstellen.","Restaura el umbral (95 %) y los límites de distancia (4.000 / 4.000 / 8.000 m).","Rétablit le seuil (95 %) et les distances maximales (4 000 / 4 000 / 8 000 m).","除外基準（95%）と通学距離上限（4,000／4,000／8,000m）を元に戻します。","Przywraca próg wykluczenia (95%) i limity dojazdu (4 000 / 4 000 / 8 000 m).","Restaura o limite de exclusão (95%) e as distâncias (4.000 / 4.000 / 8.000 m).","Восстанавливает порог (95 %) и пределы пути (4 000 / 4 000 / 8 000 м).","恢复学校排除阈值（95%）和通学距离上限（4,000 / 4,000 / 8,000米）。"}},
        };

        public static string Canonical(string locale)
        {
            if(string.IsNullOrEmpty(locale))return "en-US";
            if(string.Equals(locale,"zh-CN",StringComparison.OrdinalIgnoreCase))return "zh-HANS";
            foreach(string supported in Locales)
                if(string.Equals(locale,supported,StringComparison.OrdinalIgnoreCase))return supported;
            // Bare IDs are useful for older game builds. Do not silently map
            // Traditional Chinese, European Portuguese, or another variant.
            foreach(string supported in Locales)
                if(supported.StartsWith(locale+"-",StringComparison.OrdinalIgnoreCase))return supported;
            return "en-US";
        }

        public static string Text(string locale,string key)
        {
            if(key=="LocaleId")return Canonical(locale);
            string canonical=Canonical(locale);
            int i=0;
            while(i<Locales.Count-1&&Locales[i]!=canonical)i++;
            return Rows.TryGetValue(key,out var row)?row[i]:key;
        }

        public static IEnumerable<string> Keys
        {
            get {yield return "LocaleId"; foreach(var key in Rows.Keys)yield return key;}
        }

        public static string SchoolName(string road,SchoolTier tier,int number,string locale)
        {
            if(string.IsNullOrWhiteSpace(road)||tier==SchoolTier.None||number<1)return null;
            string canonical=Canonical(locale), street=road.Trim();
            if(canonical=="ko-KR")return SchoolPolicy.Name(street,tier,number,true);
            if(canonical=="en-US")return SchoolPolicy.Name(street,tier,number,false);
            string type=Text(canonical,tier.ToString());
            string n=number.ToString(CultureInfo.InvariantCulture);
            // Keep the rendered street unchanged, including directional and
            // proper-name spelling. Use a native name-order/ordinal pattern.
            switch(canonical)
            {
                case "de-DE": return type+" "+street+(number==1?"":" Nr. "+n);
                case "es-ES": return type+" "+street+(number==1?"":" n.º "+n);
                case "fr-FR": return type+" "+street+(number==1?"":" n° "+n);
                case "ja-JP": return street+(number==1?"":"第"+n)+type;
                case "pl-PL": return type+" "+street+(number==1?"":" nr "+n);
                case "pt-BR": return type+" "+street+(number==1?"":" nº "+n);
                case "ru-RU": return type+" "+street+(number==1?"":" № "+n);
                case "zh-HANS": return street+(number==1?"":"第"+n)+type;
                default: return SchoolPolicy.Name(street,tier,number,false);
            }
        }

        public static string NextSchoolName(string road,SchoolTier tier,string locale,ISet<string> existing,int minOrdinal=1)
        {
            if(string.IsNullOrWhiteSpace(road))return null;
            for(int n=Math.Max(1,minOrdinal);n<int.MaxValue;n++)
            {
                string value=SchoolName(road,tier,n,locale);
                if(value==null||!existing.Contains(value))return value;
            }
            return null;
        }
    }
}
