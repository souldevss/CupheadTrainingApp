window.bench={
  prepare(stage){
    if(stage.startsWith('overall')){selectLogView('overall');overallSmoothingPercent=0;showOverallAverage=true;overallViewport=undefined;renderOverallProgress(overallProgressBosses);}
    else{showBossDetail('Forest Follies');selectedAverageWindow=10;chartZoomLevels.clear();lastBossDetailSignature=null;renderBossDetail();}
    this.result=null;
    requestAnimationFrame(()=>document.querySelector(stage.startsWith('overall')?'.overall-chart':'.time-chart-content svg')?.scrollIntoView({block:'center',behavior:'instant'}));
  },
  start(stage,duration){
    const svg=document.querySelector(stage.startsWith('overall')?'.overall-chart':'.time-chart-content svg');
    if(!svg)throw new Error('Graph SVG missing: '+stage);
    const started=performance.now(), beats=[],rafs=[],updates=[];let actions=0,stopped=false,frame=0,lastChanged=-1;
    const summary=(stamps,seconds)=>{const gaps=stamps.slice(1).map((x,i)=>x-stamps[i]).sort((a,b)=>a-b);return {count:stamps.length,perSecond:stamps.length/seconds,p50GapMs:gaps[Math.floor(gaps.length/2)]||0,p95GapMs:gaps[Math.floor((gaps.length-1)*.95)]||0,maxGapMs:gaps.at(-1)||0,gapsOver50ms:gaps.filter(x=>x>50).length};};
    const observer=new MutationObserver(()=>{if(lastChanged!==frame){updates.push(performance.now());lastChanged=frame;}});observer.observe(svg,{childList:true,subtree:true,attributes:true,attributeFilter:['d','points','viewBox']});
    const raf=()=>{if(stopped)return;frame++;rafs.push(performance.now());requestAnimationFrame(raf);};requestAnimationFrame(raf);
    const tick=()=>{
      const now=performance.now(),t=(now-started)/1000,u=.5-.5*Math.cos(t*Math.PI*2/1.4);beats.push(now);
      if(stage.endsWith('smoothing')){const slider=document.getElementById(stage.startsWith('overall')?'overall-smoothing':'time-average-slider');if(!slider)throw new Error('Slider missing');slider.value=Number(slider.min)+Math.round((Number(slider.max)-Number(slider.min))*.98*u);slider.dispatchEvent(new Event('input',{bubbles:true}));actions++;}
      else if(stage.endsWith('hover')){const box=svg.getBoundingClientRect(),target=stage.startsWith('overall')?svg.querySelector('.overall-plot-target'):svg;target.dispatchEvent(new PointerEvent('pointermove',{clientX:box.left+box.width*(.1+.8*u),clientY:box.top+box.height*.4,bubbles:true,pointerId:1}));actions++;}
      else if(stage.endsWith('navigation')){const n=autologRows.find(r=>r.level==='Forest Follies').history.filter(r=>r.cleared).length,z=1+4*u,start=(1-1/z)*(.5+.5*Math.sin(t*2));document.querySelector('.time-chart-content').updateTrend({zoom:z,offset:(1-1/z-start)*(n-1)});actions++;}
      if(now-started<duration)setTimeout(tick,16);
      else{stopped=true;observer.disconnect();const seconds=(performance.now()-started)/1000;bench.result={seconds,actions,heartbeat:summary(beats,seconds),raf:summary(rafs,seconds),graphUpdates:summary(updates,seconds),visibility:document.visibilityState,focused:document.hasFocus(),svgSize:{width:svg.getBoundingClientRect().width,height:svg.getBoundingClientRect().height}};}
    };tick();
  }
};
