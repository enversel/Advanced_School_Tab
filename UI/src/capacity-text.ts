// UI-only optimization copy. Order follows Core/LocaleCatalog's supported
// game languages; LocaleId is used rather than the OS/browser locale.
export const capacityLocales=["en-US","ko-KR","de-DE","es-ES","fr-FR","ja-JP","pl-PL","pt-BR","ru-RU","zh-HANS"] as const;
type Row=readonly [string,string,string,string,string,string,string,string,string,string];
const defineRows=<T extends Record<string,Row>>(v:T):T=>v;
const rows=defineRows({
  Title:["School capacity","학교 정원 관리","Schulkapazität","Capacidad escolar","Capacité scolaire","学校の定員","Pojemność szkół","Capacidade escolar","Вместимость школ","学校容量"],
  All:["Optimize all school capacities","모든 학교 인원 최적화","Alle Schulkapazitäten optimieren","Optimizar todas las capacidades escolares","Optimiser la capacité de toutes les écoles","すべての学校の定員を最適化","Optymalizuj pojemność wszystkich szkół","Otimizar a capacidade de todas as escolas","Оптимизировать вместимость всех школ","优化所有学校容量"],
  ConfirmAll:["Apply estimate to {0} schools","총 {0}개 학교에 적용","Schätzung auf {0} Schulen anwenden","Aplicar a {0} escuelas","Appliquer à {0} écoles","{0}校に適用","Zastosuj do {0} szkół","Aplicar a {0} escolas","Применить к {0} школам","应用至 {0} 所学校"],
  ConfirmHint:["Click again to apply. Unestimated schools stay unchanged.","다시 누르면 적용돼요. 미계산 학교는 유지됩니다.","Erneut klicken. Nicht berechnete Schulen bleiben unverändert.","Pulsa otra vez. Las demás escuelas no cambian.","Cliquez à nouveau. Les autres écoles restent inchangées.","再度クリック。未計算の学校は変更されません。","Kliknij ponownie. Nieobliczone szkoły bez zmian.","Clique novamente. As demais escolas não mudam.","Нажмите ещё раз. Остальные школы не изменятся.","再次点击应用。未估算学校保持不变。"],
  Save:["Save your game before clicking","누르기 전 꼭 저장해주세요","Vor dem Klicken Spiel speichern","Guarda la partida antes de pulsar","Sauvegardez avant de cliquer","クリックする前に必ずセーブしてください","Zapisz grę przed kliknięciem","Salve o jogo antes de clicar","Сохраните игру перед нажатием","点击前请务必保存游戏"],
  Single:["Optimize individual school","개별 학교 인원 최적화","Einzelne Schule optimieren","Optimizar una escuela","Optimiser une école","個別の学校の定員を最適化","Optymalizuj pojedynczą szkołę","Otimizar uma escola","Оптимизировать отдельную школу","优化单所学校容量"],
  Cancel:["Cancel selection (Esc)","선택 취소 (Esc)","Auswahl abbrechen (Esc)","Cancelar selección (Esc)","Annuler la sélection (Échap)","選択を解除 (Esc)","Anuluj wybór (Esc)","Cancelar seleção (Esc)","Отменить выбор (Esc)","取消选择 (Esc)"],
  Hint:["Hover a school or its label; click to apply.","학교나 라벨에 마우스를 올리고 클릭해 적용하세요.","Schule oder Label anvisieren, zum Anwenden klicken.","Pasa el cursor sobre una escuela o etiqueta; pulsa para aplicar.","Survolez une école ou son étiquette, cliquez pour appliquer.","学校やラベルにカーソルを合わせ、クリックで適用します。","Najedź na szkołę lub etykietę i kliknij, aby zastosować.","Passe sobre uma escola ou etiqueta e clique para aplicar.","Наведите на школу или метку; нажмите для применения.","将鼠标悬停于学校或标签上，点击应用。"],
  Working:["Calculating school demand…","학교 수요 계산 중…","Schulbedarf wird berechnet…","Calculando la demanda escolar…","Calcul des besoins scolaires…","学校需要を計算中…","Obliczanie zapotrzebowania…","Calculando a demanda escolar…","Расчёт спроса на места…","正在计算学校需求…"],
  Ready:["{0} schools estimated","{0}개 학교 계산 완료","{0} Schulen berechnet","{0} escuelas estimadas","{0} écoles estimées","{0}校を計算済み","Obliczono {0} szkół","{0} escolas estimadas","Рассчитано школ: {0}","已估算 {0} 所学校"],
  Partial:["{0} / {1} schools estimated; some data missing.","{0}/{1}개 학교 계산 완료 · 일부 데이터 미확인","{0} / {1} Schulen berechnet; Daten fehlen.","{0} / {1} escuelas estimadas; faltan datos.","{0} / {1} écoles estimées ; données manquantes.","{0} / {1}校を計算済み（一部データなし）。","Obliczono {0} / {1} szkół; brakuje danych.","{0} / {1} escolas estimadas; faltam dados.","Рассчитано {0} / {1} школ; часть данных отсутствует.","已估算 {0} / {1} 所学校；部分数据缺失。"],
  Unavailable:["Recommendation unavailable","최적 정원 정보 없음","Empfehlung nicht verfügbar","Recomendación no disponible","Recommandation indisponible","推奨定員を取得できません","Zalecenie niedostępne","Recomendação indisponível","Нет рекомендации","暂无推荐容量"],
  Placement:["Finish placing before changing capacity.","배치를 끝낸 후 정원을 변경하세요.","Platzierung beenden, bevor Kapazität geändert wird.","Termina la colocación antes de cambiar la capacidad.","Terminez le placement avant de modifier la capacité.","施設の配置を終了してから定員を変更します。","Zakończ rozmieszczanie przed zmianą pojemności.","Termine a construção antes de alterar a capacidade.","Завершите размещение перед изменением вместимости.","结束放置后再调整容量。"],
  Recommended:["Estimated optimal capacity","예상 최적 수용량","Geschätzte optimale Kapazität","Capacidad óptima estimada","Capacité optimale estimée","推定最適定員","Szacowana optymalna pojemność","Capacidade ideal estimada","Расчётная оптимальная вместимость","预计最优容量"],
  Current:["Current capacity","현재 수용 인원","Aktuelle Kapazität","Capacidad actual","Capacité actuelle","現在の定員","Obecna pojemność","Capacidade atual","Текущая вместимость","当前容量"],
  Upkeep:["Estimated upkeep (% of base)","예상 유지비 (기본값 대비)","Geschätzter Unterhalt (% des Grundwerts)","Mantenimiento estimado (% del valor base)","Entretien estimé (% de base)","推定維持費（基本値比）","Szacowany koszt (% wartości bazowej)","Manutenção estimada (% do valor base)","Ожидаемое содержание (% от базового)","预计维护费（相对基础值）"],
  Apply:["Click to apply","클릭하여 적용","Zum Anwenden klicken","Pulsa para aplicar","Cliquez pour appliquer","クリックで適用","Kliknij, aby zastosować","Clique para aplicar","Нажмите для применения","点击应用"],
  Minus:["Decrease capacity by 100","수용 인원 100명 감소","Kapazität um 100 senken","Reducir capacidad en 100","Diminuer la capacité de 100","定員を100人減らす","Zmniejsz pojemność o 100","Reduzir capacidade em 100","Уменьшить вместимость на 100","容量减少 100 人"],
  Plus:["Increase capacity by 100","수용 인원 100명 증가","Kapazität um 100 erhöhen","Aumentar capacidad en 100","Augmenter la capacité de 100","定員を100人増やす","Zwiększ pojemność o 100","Aumentar capacidade em 100","Увеличить вместимость на 100","容量增加 100 人"],
});
export type CapacityTextKey=keyof typeof rows;
export const capacityTextKeys=Object.keys(rows) as CapacityTextKey[];
export function capacityText(locale:string,key:CapacityTextKey):string {
  const keyLocale=locale.toLowerCase();
  const exact=capacityLocales.findIndex(l=>l.toLowerCase()===keyLocale);
  const base=capacityLocales.findIndex(l=>l.toLowerCase().split("-")[0]===keyLocale.split("-")[0]);
  return rows[key][exact>=0?exact:Math.max(0,base)];
}
