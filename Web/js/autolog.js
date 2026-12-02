activeCategory = getInitialCategory();
activeSubOption = getInitialSubOption();
saveCategorySelection();
let autologRows = [], selectedLogCategory = getSelectedCategoryKey();
["1-1", "legacy", "DLC:lobber", "DLC:charge"].includes(selectedLogCategory) || (selectedLogCategory = "1-1");
let selectedBossName = null, logView = "bosses", selectedOverallView = "progress", selectedDetailTab = "progress", selectedAverageWindow = 10, lastBossDetailSignature = null;
const chartZoomLevels = new Map(), timeTrendCache = new WeakMap();
const ATTEMPT_PAGE_SIZE = 20;
let selectedBossAttemptLimit = ATTEMPT_PAGE_SIZE;
let recentHasMore = false, recentLoading = false, recentRequestId = 0;
const attemptCollectionMarkup = new WeakMap();
let lastSummaryMarkup = null, lastSidebarMarkup = null;
let timeChartResizeObserver = null, disposeTimeChart = null, pendingSmoothingFrame = null;
window.stopAutologWork = function() {
  disposeTimeChart?.(), disposeTimeChart = null, timeChartResizeObserver?.disconnect(), timeChartResizeObserver = null;
  if (pendingSmoothingFrame !== null) cancelAnimationFrame(pendingSmoothingFrame);
  pendingSmoothingFrame = null;
}, window.releaseAutologPage = function() {
  recentRequestId++; recentHasMore = recentLoading = false;
  document.getElementById("load-more-recent").hidden = true;
  lastSummaryMarkup = lastSidebarMarkup = null;
  document.getElementById("boss-log-sidebar").replaceChildren();
  document.getElementById("overall-progress-chart").replaceChildren();
  document.getElementById("boss-comparison-chart").replaceChildren();
  overallProgressBosses = undefined;
  window.stopAutologWork(), document.getElementById("autolog-detail-view").replaceChildren(), document.getElementById("autolog-summary").replaceChildren(), document.getElementById("autolog-recent").replaceChildren(), autologRows = [], autologRecentRows = [], lastBossDetailSignature = null;
};
const bossArt = /* @__PURE__ */ new Map();
function getLogCategoryData() {
  const category = categories.find((category2) => category2.id === (selectedLogCategory.startsWith("DLC:") ? "DLC" : selectedLogCategory));
  return category?.subOptions?.find((option) => option.id === selectedLogCategory.split(":")[1]) || category;
}
function refreshBossArt() {
  bossArt.clear(), (getLogCategoryData()?.islands || []).flatMap((island) => island.levels).forEach((boss) => bossArt.set(boss.name, boss));
}
refreshBossArt();
function safeText(value) {
  return String(value ?? "").replace(/[&<>"']/g, (ch) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[ch]);
}
function showBossDetail(name) {
  if (name !== selectedBossName) selectedBossAttemptLimit = ATTEMPT_PAGE_SIZE;
  if (logView !== "bosses") selectLogView("bosses");
  document.getElementById("back-all-bosses").hidden = false;
  selectedBossName = name, lastBossDetailSignature = null, document.getElementById("autolog-list-view").hidden = !0;
  const detail = document.getElementById("autolog-detail-view");
  detail.hidden = !1, renderBossSidebar(), renderBossDetail();
}
function getTimeChartZoom(bossName) {
  return chartZoomLevels.get(`${bossName}:trend`)?.zoom || 1;
}
function renderBossAverages(clears, art) {
  // History is chronological. Sum once from the newest clear so all windows
  // use the same records, exclude failures, and never show partial averages.
  const sums = [0];
  for (let i=clears.length-1;i>=0;i--) sums.push(sums.at(-1)+clears[i].timeSeconds);
  const thresholds = timeChartThresholds(art), count = clears.length;
  const rows = [10,20,50,100,200].filter(size=>size<=count).map(size=>({size,label:String(size)}));
  if (count) rows.push({size:count,label:`${count} (${t("header.total")})`,total:true});
  return `<div class="boss-averages"><h3>${t("autolog.averages")}</h3><table class="boss-averages-table"><thead><tr><th scope="col">${t("autolog.clears-label")}</th><th scope="col">${t("autolog.average-time")}</th></tr></thead><tbody>${rows.map(row=>{
    const seconds = sums[row.size]/row.size;
    const rank = getRankIndexForTime(seconds,thresholds), style = getRankStyle(rank);
    return `<tr data-average-count="${row.size}"${row.total ? ' data-total-average' : ""}><th scope="row">${safeText(row.label)}</th><td><span class="average-rank-time" style="--average-bg:${safeText(style.background)};--average-text:${safeText(style.color)}" title="${safeText(ranks[rank])}" data-average-seconds="${seconds}" data-rank-index="${rank}">${safeText(formatTime(seconds))}</span></td></tr>`;
  }).join("")}</tbody></table></div>`;
}
function renderBossDetail() {
  const boss = autologRows.find((r) => r.level === selectedBossName), detail = document.getElementById("autolog-detail-view");
  if (!boss || !detail) return;
  document.getElementById("autolog-list-view").hidden = !0, detail.hidden = !1;
  const history = boss.history || [], clears = history.filter(a=>a.cleared), clearCount = clears.length;
  selectedAverageWindow = Math.max(1, Math.min(selectedAverageWindow, maxSmoothing(clearCount)));
  const art = { ...bossArt.get(boss.level), icon: BOSS_CARD_ASSETS[boss.level]?.src || bossArt.get(boss.level)?.icon }, outcomeHistory = boss.outcomeHistory || [], signature = JSON.stringify({ level: boss.level, attempts: boss.attempts, clears: boss.clears, deaths: boss.deaths, best: boss.best, totalPlaytime: boss.totalPlaytime, history, outcomeHistory, selectedDetailTab, selectedAverageWindow, selectedBossAttemptLimit, fRankTime: art.fRankTime });
  if (signature === lastBossDetailSignature) return;
  lastBossDetailSignature = signature, window.stopAutologWork(), detail.innerHTML = `<div class="boss-detail-main">
        <div class="boss-detail-heading"><div class="boss-detail-bossbar" style="background:${safeText(art.background || "#493576")};color:${safeText(art.color || "#ffffff")}"><h2>${safeText(cupheadDisplayName(boss.level))}</h2>${art.icon ? `<img src="${safeText(art.icon)}" alt="" loading="lazy">` : ""}</div>
        <div class="detail-tabs"><button class="is-active" type="button" data-detail-tab="progress">${t("autolog.progress")}</button><button type="button" data-detail-tab="attempts">${t("autolog.attempts")}</button></div>
        <div class="boss-outcomes"><span>${t("autolog.clears-label")}: <strong>${boss.clears}</strong></span><span>${t("autolog.total-deaths")}: <strong>${boss.deaths}</strong></span></div></div>
        <div class="detail-tab-content" data-panel="progress" ${selectedDetailTab === "progress" ? "" : "hidden"}>

            <div class="boss-progress-layout"><div class="history-chart-grid combined-history-grid">
                <article class="history-card time-history-card">
                    <div class="time-chart-heading">
                        <h3>${t("autolog.clear-times")}</h3>
                    </div>
                    <label class="average-slider-label" for="time-average-slider"><span>${t("autolog.average-window")}</span><output id="time-average-value">${selectedAverageWindow}</output></label>
                    <input id="time-average-slider" class="average-window-slider" type="range" min="1" max="${maxSmoothing(clearCount)}" step="1" value="${selectedAverageWindow}" aria-label="${t("autolog.average-window-aria")}">
                    <div class="average-slider-ends"><span>${t("autolog.individual-clears")}</span><span>${t("autolog.up-to-50-average")}</span></div>
                    <div class="time-chart-content" data-boss="${safeText(boss.level)}" data-limit="${selectedAverageWindow}" data-zoom="${getTimeChartZoom(boss.level)}">${drawTimeChart(history, art, selectedAverageWindow, getTimeChartZoom(boss.level))}</div>
                </article>

            </div><aside class="boss-statistics"><div class="improvement-cards"><div class="playtime-summary"><span>${t("autolog.total-playtime")}</span><strong>${safeText(boss.totalPlaytime || "0s")}</strong></div><div class="best-clear-summary"><span>${t("autolog.best-clear")}</span><strong>${safeText(boss.best)}</strong></div>${renderBossAverages(clears,art)}</div></aside></div>
        </div>
        <div class="detail-tab-content" data-panel="attempts" ${selectedDetailTab === "attempts" ? "" : "hidden"}></div></div>
        `, detail.querySelectorAll(".time-chart-content").forEach((holder) => bindTimeChartControls(holder, history, art));
  const averageSlider = detail.querySelector("#time-average-slider");
  averageSlider?.addEventListener("input", () => {
    selectedAverageWindow = Number(averageSlider.value), detail.querySelector("#time-average-value").value = selectedAverageWindow, pendingSmoothingFrame === null && (pendingSmoothingFrame = requestAnimationFrame(() => {
      if (pendingSmoothingFrame = null, !averageSlider.isConnected) return;
      const chart = detail.querySelector(".time-chart-content");
      chart.dataset.limit = Number(averageSlider.value);
      const zoom = Number(averageSlider.value) === maxSmoothing(clearCount) ? { zoom: 1, offset: 0 } : chartZoomLevels.get(`${boss.level}:trend`) || { zoom: 1, offset: 0 };
      chart.updateTrend?.(zoom, !0);
    }));
  }), detail.querySelectorAll("[data-detail-tab]").forEach((b) => b.classList.toggle("is-active", b.dataset.detailTab === selectedDetailTab)), detail.querySelectorAll("[data-detail-tab]").forEach((button) => button.addEventListener("click", () => {
    const attemptsPanel = detail.querySelector('[data-panel="attempts"]');
    if (button.dataset.detailTab === "attempts" && !attemptsPanel.hasChildNodes()) {
      renderBossAttemptsPanel(attemptsPanel, outcomeHistory);
    } else if (button.dataset.detailTab === "progress") attemptsPanel.replaceChildren();
    selectedDetailTab = button.dataset.detailTab, detail.querySelectorAll("[data-detail-tab]").forEach((b) => b.classList.toggle("is-active", b === button)), detail.querySelectorAll("[data-panel]").forEach((panel) => panel.hidden = panel.dataset.panel !== button.dataset.detailTab);
  }));
  if (selectedDetailTab === "attempts") renderBossAttemptsPanel(detail.querySelector('[data-panel="attempts"]'), outcomeHistory);
}
function getBossAttemptPage(outcomes) {
  return outcomes.slice(-selectedBossAttemptLimit).reverse().map(outcome => ({
    id: outcome.id, when: outcome.when, kind: outcome.isDeath ? "death" : "run",
    result: outcome.isDeath ? "Death" : outcome.isClear ? "Clear" : "Fail",
    time: outcome.isDeath ? null : formatTime(outcome.clearSeconds ?? outcome.failSeconds)
  }));
}
function renderBossAttemptsPanel(panel, outcomes) {
  const button = renderAttemptCollection(panel, getBossAttemptPage(outcomes), {
    includeBoss: false, hasMore: outcomes.length > selectedBossAttemptLimit,
    onLoadMore: () => {
      selectedBossAttemptLimit += ATTEMPT_PAGE_SIZE;
      renderBossAttemptsPanel(panel, outcomes);
    }
  });
  button.setAttribute("data-load-boss-attempts", "");
}
function renderBossComparison() {
  const holder = document.getElementById("boss-comparison-chart"), stats = new Map(autologRows.map(row=>[row.level,row]));
  const entries = Array.from(bossArt.values(), art=>{
    const row = stats.get(art.name);
    return {art:{...art,icon:BOSS_CARD_ASSETS[art.name]?.src || art.icon},seconds:Math.max(0,Number(row?.totalPlaytimeSeconds)||0),clears:Math.max(0,Number(row?.clears)||0),playtime:row?.totalPlaytime || "0s"};
  });
  const number = new Intl.NumberFormat(getActiveLanguage()), left=60,right=940,top=28,bottom=252,step=(right-left)/Math.max(1,entries.length),barWidth=Math.min(14,step*.3);
  const limit = max=>{const scale=10**Math.floor(Math.log10(max||1));return Math.ceil((max||1)/scale/4)*scale*4;};
  const peakSeconds=Math.max(0,...entries.map(row=>row.seconds)),timeStep=[1,5,10,15,30,60,120,300,600,900,1800,3600,7200,14400,28800].find(step=>step>=peakSeconds/4)||Math.ceil(peakSeconds/4/3600)*3600;
  const maxSeconds=4*timeStep,maxClears=limit(Math.max(0,...entries.map(row=>row.clears)));
  const duration=seconds=>seconds>=3600 ? number.format(seconds/3600)+"h" : seconds>=60 ? number.format(seconds/60)+"m" : number.format(seconds)+"s";
  const ticks=Array.from({length:5},(_,i)=>{const ratio=i/4,y=bottom-ratio*(bottom-top);return '<line x1="'+left+'" x2="'+right+'" y1="'+y+'" y2="'+y+'"/><text x="'+(left-8)+'" y="'+y+'" text-anchor="end">'+duration(maxSeconds*ratio)+'</text><text x="'+(right+8)+'" y="'+y+'">'+number.format(maxClears*ratio)+'</text>';}).join("");
  const groups=entries.map(({art,seconds,clears,playtime},i)=>{
    const x=left+(i+.5)*step,timeHeight=seconds/maxSeconds*(bottom-top),clearHeight=clears/maxClears*(bottom-top),name=safeText(cupheadDisplayName(art.name));
    return '<g class="comparison-boss-bars" data-comparison-index="'+i+'" role="button" tabindex="0" aria-label="'+name+': '+safeText(playtime)+', '+number.format(clears)+' '+safeText(t("autolog.clears-label"))+'" style="--comparison-color:'+safeText(art.background||"#8d78b4")+'"><title>'+name+': '+safeText(playtime)+' · '+number.format(clears)+' '+safeText(t("autolog.clears-label"))+'</title><rect class="comparison-playtime-bar" data-metric="playtime" data-value="'+seconds+'" x="'+(x-barWidth-2)+'" y="'+(bottom-timeHeight)+'" width="'+barWidth+'" height="'+timeHeight+'"/><rect class="comparison-clears-bar" data-metric="clears" data-value="'+clears+'" x="'+(x+2)+'" y="'+(bottom-clearHeight)+'" width="'+barWidth+'" height="'+clearHeight+'"/>'+(art.icon?'<image href="'+safeText(art.icon)+'" x="'+(x-13)+'" y="'+(bottom+9)+'" width="26" height="26"/>':'')+'<rect class="comparison-hit" x="'+(x-step/2)+'" y="'+top+'" width="'+step+'" height="'+(bottom-top+38)+'" fill="transparent"/></g>';
  }).join("");
  const markup='<div class="comparison-legend"><span><i class="comparison-playtime-key"></i>'+t("autolog.total-playtime")+'</span><span><i class="comparison-clears-key"></i>'+t("autolog.clears-label")+'</span></div><div class="history-svg-wrap comparison-chart-wrap"><svg class="boss-comparison-chart" viewBox="0 0 1000 296" role="group" aria-label="'+safeText(t("autolog.comparison-title"))+'"><text class="comparison-axis-title" x="'+left+'" y="12">'+t("autolog.total-playtime")+'</text><text class="comparison-axis-title" x="'+right+'" y="12" text-anchor="end">'+t("autolog.clears-label")+'</text>'+ticks+groups+'</svg><div class="chart-hover-tooltip" hidden></div></div>';
  if(holder.comparisonMarkup===markup&&holder.hasChildNodes())return;
  holder.innerHTML=markup;holder.comparisonMarkup=markup;
  const wrap=holder.querySelector('.history-svg-wrap'),tooltip=holder.querySelector('.chart-hover-tooltip');
  holder.querySelectorAll('[data-comparison-index]').forEach(group=>{
    const entry=entries[Number(group.dataset.comparisonIndex)];
    const show=event=>{
      tooltip.textContent=cupheadDisplayName(entry.art.name)+' · '+t("autolog.playtime")+': '+entry.playtime+' · '+t("autolog.clears-label")+': '+number.format(entry.clears);tooltip.hidden=false;
      const bounds=wrap.getBoundingClientRect(),target=group.getBoundingClientRect(),x=event.clientX??target.x+target.width/2,y=event.clientY??target.y;
      tooltip.style.left=Math.max(0,Math.min(bounds.width-tooltip.offsetWidth,x-bounds.left+12))+'px';tooltip.style.top=Math.max(0,y-bounds.top-tooltip.offsetHeight-12)+'px';
    };
    group.addEventListener('pointermove',show);group.addEventListener('focus',show);
    group.addEventListener('pointerleave',()=>tooltip.hidden=true);group.addEventListener('blur',()=>tooltip.hidden=true);
    group.addEventListener('click',()=>showBossDetail(entry.art.name));group.addEventListener('keydown',event=>{if(event.key==='Enter'||event.key===' '){event.preventDefault();showBossDetail(entry.art.name);}});
  });
}
function renderBossSidebar() {
  const sidebar = document.getElementById("boss-log-sidebar");
  const markup = `<button id="show-overall-progress" type="button" aria-label="${t("autolog.overall-title")}" aria-controls="overall-progress" aria-pressed="${logView === "overall"}" style="--boss-sidebar-bg:#756080;--boss-sidebar-text:#fff" ${logView === "overall" ? 'aria-current="true"' : ""}><img src="assets/icons/overall-progress.png" alt=""><span>${t("autolog.overall-title")}</span></button>` + autologRows.map(row => {
    const art = bossArt.get(row.level) || {}, icon = BOSS_CARD_ASSETS[row.level]?.src || art.icon;
    return `<button type="button" data-select-boss="${safeText(row.level)}" aria-label="${safeText(cupheadDisplayName(row.level))}" style="--boss-sidebar-bg:${safeText(art.background || '#493576')};--boss-sidebar-text:${safeText(art.color || '#ffffff')}" ${row.level === selectedBossName ? 'aria-current="true"' : ""}>${icon ? `<img src="${safeText(icon)}" alt="">` : ""}<span>${safeText(cupheadDisplayName(row.level))}</span></button>`;
  }).join("");
  if (markup === lastSidebarMarkup) return;
  sidebar.innerHTML = markup; lastSidebarMarkup = markup;
  sidebar.style.setProperty("--sidebar-count", sidebar.children.length);
}
document.getElementById("boss-log-sidebar").addEventListener("click", event => {
  const boss = event.target.closest("[data-select-boss]");
  if (boss) showBossDetail(boss.dataset.selectBoss);
  else if (event.target.closest("#show-overall-progress")) selectLogView("overall");
});
function bindAttemptDeletion(container) {
  container.querySelectorAll("[data-delete-run], [data-delete-death]").forEach((button) => button.addEventListener("click", () => {
    button.hasAttribute("data-delete-death") ? confirm(t("autolog.delete-death-confirm")) && window.cupheadHost?.deleteDeath(Number(button.dataset.deleteDeath)) : confirm(t("autolog.delete-attempt-confirm")) && window.cupheadHost?.deleteAttempt(Number(button.dataset.deleteRun));
  }));
}
function renderAttempts(attempts, includeBoss = !0) {
  return attempts.length ? `<div class="recent-attempt-list attempt-card-grid${includeBoss ? "" : " is-boss-attempt-grid"}">${attempts.map((r) => {
    const isDeath = r.kind === "death", resultLabel = r.result === "Clear" ? t("result.clear") : r.result === "Fail" ? t("result.fail") : t("result.death");
    return `<article class="recent-attempt-card ${isDeath ? "is-death-event" : ""}">
        <span class="attempt-result ${isDeath ? "is-death" : r.result === "Clear" ? "is-clear" : "is-fail"}">${safeText(resultLabel)}</span>
        ${includeBoss ? `<button type="button" class="attempt-boss-link" data-boss="${safeText(r.level)}">${safeText(cupheadDisplayName(r.level))}</button>` : ""}
        <span class="attempt-detail attempt-when"><small>${t("autolog.when")}</small><b title="${safeText(r.when)}">${safeText(r.when)}</b></span>${isDeath ? "" : `<span class="attempt-detail attempt-time"><small>${t("autolog.clear-time")}</small><b>${safeText(r.time)}</b></span>`}
        ${Number.isFinite(Number(r.id)) ? `<button type="button" class="delete-run-button" data-delete-${isDeath ? "death" : "run"}="${r.id}" aria-label="${t(isDeath ? "autolog.delete-death-aria" : "autolog.delete-run-aria")}">${t("autolog.delete")}</button>` : ""}
    </article>`;
  }).join("")}</div>` : `<p class="attempt-empty">${t("autolog.no-attempts")}</p>`;
}
let autologRecentRows = [], overallProgressBosses;
window.receiveOverallProgress = function(bosses, categoryKey) {
  categoryKey === selectedLogCategory && (overallProgressBosses = bosses, logView === "overall" && selectedOverallView === "progress" && renderOverallProgress(bosses));
}, window.renderAutologStats = function(rows, recent, categoryKey, totalPlaytime, hasMore) {
  if (typeof totalPlaytime == "string" && (document.getElementById("autolog-total-playtime").textContent = totalPlaytime), categoryKey && categoryKey !== selectedLogCategory) return;
  if (typeof hasMore === "boolean") { recentRequestId++; recentHasMore = hasMore; recentLoading = false; }
  document.getElementById("back-all-bosses").hidden = !selectedBossName && logView === "bosses";
  const summary = document.getElementById("autolog-summary"), recentEl = document.getElementById("autolog-recent");
  if (!(!summary || !recentEl)) {
    autologRows = rows; autologRecentRows = recent; renderBossSidebar();
    if (logView === "overall" && selectedOverallView === "comparison") {
      renderBossComparison();
      return;
    }
    if (logView === "overall") {
      categoryKey ? window.cupheadHost?.postToHost({ cmd: "getOverallProgress" }) : renderOverallProgress(overallProgressBosses);
      return;
    }
    const summaryMarkup = rows.map(renderBossCard).join("");
    if (summaryMarkup !== lastSummaryMarkup) {
      lastSummaryMarkup = summaryMarkup; summary.innerHTML = summaryMarkup;
      summary.querySelectorAll(".boss-stat-card").forEach(button => button.addEventListener("click", () => showBossDetail(button.dataset.boss)));
    }
    renderRecentAttempts();
    if (selectedBossName) renderBossDetail();
  }
}, window.refreshAutologLanguage = function() {
  lastBossDetailSignature = null, window.renderAutologStats(autologRows, autologRecentRows);
};
function renderAttemptCollection(container, attempts, {includeBoss = true, hasMore = false, loading = false, onLoadMore, button} = {}) {
  const markup = renderAttempts(attempts, includeBoss);
  if (attemptCollectionMarkup.get(container) !== markup || !container.querySelector(".attempt-card-grid,.attempt-empty")) {
    container.innerHTML = markup;
    attemptCollectionMarkup.set(container, markup);
    container.querySelectorAll(".attempt-boss-link").forEach(control => control.addEventListener("click", () => showBossDetail(control.dataset.boss)));
    bindAttemptDeletion(container);
  }
  button ||= container.querySelector("[data-load-more-attempts]");
  if (!button) {
    button = document.createElement("button"); button.type = "button";
    button.className = "recent-load-more"; button.setAttribute("data-load-more-attempts", "");
    container.appendChild(button);
  }
  button.hidden = !hasMore; button.disabled = loading;
  button.textContent = t(loading ? "autolog.loading-more" : "autolog.load-more");
  button.onclick = onLoadMore;
  return button;
}
function renderRecentAttempts() {
  renderAttemptCollection(document.getElementById("autolog-recent"), autologRecentRows, {
    hasMore: recentHasMore, loading: recentLoading,
    button: document.getElementById("load-more-recent"), onLoadMore: loadMoreRecentAttempts
  });
}
window.receiveRecentAttemptsPage = page => {
  if (page.requestId !== recentRequestId || page.categoryKey !== selectedLogCategory || page.offset !== autologRecentRows.length) return;
  autologRecentRows = [...autologRecentRows, ...page.rows];
  recentHasMore = !!page.hasMore; recentLoading = false; renderRecentAttempts();
};
function loadMoreRecentAttempts() {
  if (recentLoading || !recentHasMore) return;
  recentLoading = true; recentRequestId++; renderRecentAttempts();
  window.cupheadHost?.postToHost({cmd:"getRecentAttempts",categoryKey:selectedLogCategory,offset:autologRecentRows.length,requestId:recentRequestId});
}

document.getElementById("back-all-bosses").addEventListener("click", () => {
  selectedDetailTab = "progress";
  selectLogView("bosses");
});
function selectLogView(view) {
  window.stopAutologWork(); logView = view; selectedBossName = null; lastBossDetailSignature = null;
  const detail = document.getElementById("autolog-detail-view");
  detail.hidden = true; detail.replaceChildren();
  document.getElementById("autolog-list-view").hidden = view !== "bosses";
  document.getElementById("overall-progress").hidden = view !== "overall";
  updateOverallView();
  window.renderAutologStats(autologRows, autologRecentRows);
  if (view === "overall" && selectedOverallView === "progress") window.cupheadHost?.postToHost({ cmd: "getOverallProgress" });
}
function updateOverallView() {
  document.getElementById("overall-trend").hidden = selectedOverallView !== "progress";
  document.getElementById("boss-comparison").hidden = selectedOverallView !== "comparison";
  document.querySelectorAll("[data-overall-view]").forEach(button=>{
    const active=button.dataset.overallView===selectedOverallView;
    button.classList.toggle("is-active",active);button.setAttribute("aria-pressed",String(active));
  });
}
document.querySelectorAll("[data-overall-view]").forEach(button=>button.addEventListener("click",()=>{
  if(selectedOverallView===button.dataset.overallView)return;
  window.stopAutologWork();selectedOverallView=button.dataset.overallView;updateOverallView();
  window.renderAutologStats(autologRows,autologRecentRows);
}));

document.getElementById("clear-all-attempts").addEventListener("click", () => {
  if (!confirm(t("autolog.delete-all-confirm"))) return;
  const answer = prompt(tf("autolog.delete-all-verify", { word: t("autolog.delete-all-word") }));
  if (answer?.trim() !== t("autolog.delete-all-word")) return;
  document.getElementById("delete-history-acknowledge").checked = false;
  document.getElementById("confirm-clear").disabled = true;
  document.getElementById("delete-history-dialog").showModal();
});
const deleteDialog = document.getElementById("delete-history-dialog");
document.getElementById("backup-before-clear").addEventListener("click", () => window.cupheadHost?.exportBackup());
document.getElementById("cancel-clear").addEventListener("click", () => deleteDialog.close());
document.getElementById("delete-history-acknowledge").addEventListener("change", event => {
  document.getElementById("confirm-clear").disabled = !event.target.checked;
});
document.getElementById("confirm-clear").addEventListener("click", () => {
  if (!document.getElementById("delete-history-acknowledge").checked) return;
  deleteDialog.close(); selectedDetailTab = "progress"; selectLogView("bosses");
  window.cupheadHost?.clearAttempts();
});
const logHeader = document.querySelector(".app-header");
let sidebarLayoutFrame = null;
function updateSidebarBounds() {
  if (sidebarLayoutFrame !== null) return;
  sidebarLayoutFrame = requestAnimationFrame(() => {
    sidebarLayoutFrame = null;
    const top = Math.max(0, Math.ceil(logHeader.getBoundingClientRect().bottom + 12));
    document.documentElement.style.setProperty("--log-sidebar-top", top + "px");
  });
}
new ResizeObserver(updateSidebarBounds).observe(logHeader);
window.addEventListener("scroll", updateSidebarBounds, {passive:true});
function renderLogCategoryControls() {
  renderCategoryControls({
    categories: categories.filter((category) => ["1-1", "legacy", "DLC"].includes(category.id)),
    onSelect: selectLogCategory
  });
}
function selectLogCategory(categoryId, subOption = null) {
  selectedBossAttemptLimit = ATTEMPT_PAGE_SIZE;
  recentRequestId++; recentHasMore = recentLoading = false;
  window.stopAutologWork(), activeCategory = categories.find((category) => category.id === categoryId), activeSubOption = categoryId === "DLC" ? getInitialSubOption(activeCategory, subOption) : null, selectedLogCategory = categoryId === "DLC" ? `DLC:${activeSubOption}` : categoryId, overallProgressBosses = void 0, overallViewport = void 0, selectedOverallBoss = null, saveCategorySelection(), selectedBossName = null, lastBossDetailSignature = null, document.getElementById("autolog-detail-view").hidden = !0, document.getElementById("autolog-detail-view").replaceChildren(), document.getElementById("autolog-list-view").hidden = logView !== "bosses", refreshBossArt(), renderLogCategoryControls(), window.renderAutologStats([], []), window.cupheadHost?.requestStats(selectedLogCategory);
}
activeCategory = categories.find((category) => category.id === (selectedLogCategory.startsWith("DLC:") ? "DLC" : selectedLogCategory)), activeSubOption = selectedLogCategory.split(":")[1] || null, updateReferenceTimes(), renderLogCategoryControls(), window.cupheadHost && window.cupheadHost.isDesktopApp ? window.cupheadHost.requestStats(selectedLogCategory) : (renderAutologStats([], []), document.getElementById("autolog-summary").innerHTML = `<p class='attempt-empty'>${t("autolog.no-live-stats")}</p>`);
