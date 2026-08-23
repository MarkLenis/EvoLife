const $ = (selector, root=document) => root.querySelector(selector);
const colors = {Prey:'#71e5a1', Predator:'#ffb65c'};
let selectedPrefix = localStorage.getItem('evolife-dashboard-run') || '';
let latestData = null;

function compact(value, digits=2) {
  if (value === null || value === undefined || !Number.isFinite(Number(value))) return '—';
  const number = Number(value), absolute = Math.abs(number);
  if (absolute >= 1e6) return `${(number/1e6).toFixed(1)}M`;
  if (absolute >= 1e3) return `${(number/1e3).toFixed(1)}K`;
  return number.toFixed(digits);
}
function duration(seconds) {
  if (!Number.isFinite(seconds)) return '—';
  if (seconds < 60) return `${Math.round(seconds)}s ago`;
  if (seconds < 3600) return `${Math.floor(seconds/60)}m ago`;
  return `${Math.floor(seconds/3600)}h ${Math.floor((seconds%3600)/60)}m ago`;
}
function eta(seconds) {
  if (!Number.isFinite(seconds) || seconds <= 0) return '—';
  if (seconds < 3600) return `${Math.ceil(seconds/60)}m`;
  return `${Math.floor(seconds/3600)}h ${Math.ceil((seconds%3600)/60)}m`;
}
function latestBehaviors(data) {
  const output = {};
  [...data.stages].sort((a,b)=>b.stage-a.stage).forEach(stage => stage.behaviors.forEach(behavior => { if (!output[behavior.label]) output[behavior.label] = behavior; }));
  return output;
}
function metricCard(label, value, detail) { return `<article class="panel metric"><span class="label">${label}</span><strong>${value}</strong><small>${detail}</small></article>`; }

function updateSelect(data) {
  const select = $('#run-select');
  const value = data.selected_prefix || '';
  select.innerHTML = data.groups.map(group => `<option value="${group.prefix}">${group.prefix}</option>`).join('');
  select.value = value;
  selectedPrefix = value;
}
function render(data) {
  latestData = data; updateSelect(data);
  const empty = !data.selected_prefix;
  $('#empty').classList.toggle('hidden', !empty);
  ['#overview','.progress-panel','.role-grid','.chart-grid'].forEach(selector => $(selector).classList.toggle('hidden', empty));
  if (empty) return;
  const pill = $('#live-pill');
  pill.className = `pill ${data.active ? 'live' : data.stages.every(s=>s.complete) ? 'done' : 'idle'}`;
  $('span',pill).textContent = data.active ? 'Training live' : data.stages.every(s=>s.complete) ? 'Run complete' : 'Training idle';
  const gpu = data.gpu || {};
  const latestStage = [...data.stages].sort((a,b)=>b.stage-a.stage)[0];
  const behaviors = latestBehaviors(data);
  const meanProgress = Object.values(behaviors).length ? Object.values(behaviors).reduce((sum,b)=>sum+b.progress,0)/Object.values(behaviors).length : 0;
  $('#overview').innerHTML = [
    metricCard('Current stage', latestStage ? `${latestStage.stage || 'Run'}` : '—', `${data.stages.length} stage folder${data.stages.length===1?'':'s'}`),
    metricCard('Stage progress', `${Math.round(meanProgress*100)}%`, `${compact(Math.max(0,...Object.values(behaviors).map(b=>b.step)),0)} decisions`),
    metricCard('GPU utilization', gpu.available ? `${compact(gpu.utilization,0)}%` : 'Unavailable', gpu.available ? `${compact(gpu.memory_used_mb/1024,1)} / ${compact(gpu.memory_total_mb/1024,1)} GB · ${compact(gpu.temperature_c,0)}°C` : 'nvidia-smi not detected'),
    metricCard('Unity workers', data.processes.unity_environments, data.active ? 'collecting experience' : 'not currently active')
  ].join('');
  $('#updated').textContent = `Last event write ${duration(data.last_update_seconds)}`;
  $('#stage-track').innerHTML = data.stages.map(stage => {
    const progress = stage.behaviors.length ? stage.behaviors.reduce((sum,b)=>sum+b.progress,0)/stage.behaviors.length : 0;
    const state = stage.complete ? 'complete' : progress>0 ? 'current' : '';
    return `<div class="stage ${state}"><div class="stage-line"><i style="width:${Math.round(progress*100)}%"></i></div><div class="stage-label"><span>Stage ${stage.stage || 'run'}</span><span>${stage.complete?'complete':Math.round(progress*100)+'%'}</span></div></div>`;
  }).join('');
  renderRole('prey', behaviors.Prey); renderRole('predator', behaviors.Predator);
  const series = key => Object.values(behaviors).filter(Boolean).map(b=>({label:b.label,color:colors[b.label],points:b.charts[key]||[]}));
  drawChart($('#reward-chart'), series('reward')); drawChart($('#episode-chart'), series('episode_length'));
  drawChart($('#policy-chart'), series('policy_loss')); drawChart($('#value-chart'), series('value_loss'));
}
function renderRole(role, behavior) {
  const card = $(`[data-role="${role}"]`); if (!behavior) { card.classList.add('missing'); return; } card.classList.remove('missing');
  $('[data-field="step"]',card).textContent = `${compact(behavior.step,0)} / ${compact(behavior.max_steps,0)} steps`;
  $('[data-field="bar"]',card).style.width = `${behavior.progress*100}%`;
  const values = [['Reward',compact(behavior.latest.reward,2)],['Episode',compact(behavior.latest.episode_length,1)],['Speed',behavior.steps_per_second ? `${compact(behavior.steps_per_second,0)}/s` : '—'],['Stage ETA',eta(behavior.eta_seconds)]];
  $('[data-field="metrics"]',card).innerHTML = values.map(([label,value])=>`<div class="mini-metric"><span>${label}</span><strong>${value}</strong></div>`).join('');
}
function drawChart(canvas, series) {
  const ratio = window.devicePixelRatio || 1, rect = canvas.getBoundingClientRect();
  canvas.width = Math.max(1,rect.width*ratio); canvas.height = Math.max(1,rect.height*ratio);
  const ctx=canvas.getContext('2d'); ctx.scale(ratio,ratio); const w=rect.width,h=rect.height,p={l:52,r:16,t:15,b:28};
  const all=series.flatMap(s=>s.points).filter(p=>p[1]!==null); ctx.clearRect(0,0,w,h);
  if (!all.length) { ctx.fillStyle='#819b90';ctx.font='12px Segoe UI';ctx.fillText('Waiting for summary data…',p.l,h/2);return; }
  let minX=Math.min(...all.map(v=>v[0])),maxX=Math.max(...all.map(v=>v[0])),minY=Math.min(...all.map(v=>v[1])),maxY=Math.max(...all.map(v=>v[1])); if(maxX===minX)maxX++; if(maxY===minY){maxY++;minY--;}
  const padY=(maxY-minY)*.08;minY-=padY;maxY+=padY; const x=v=>p.l+(v-minX)/(maxX-minX)*(w-p.l-p.r), y=v=>p.t+(maxY-v)/(maxY-minY)*(h-p.t-p.b);
  ctx.strokeStyle='#203c32';ctx.lineWidth=1;ctx.fillStyle='#819b90';ctx.font='10px Consolas';
  for(let i=0;i<4;i++){const yy=p.t+i*(h-p.t-p.b)/3;ctx.beginPath();ctx.moveTo(p.l,yy);ctx.lineTo(w-p.r,yy);ctx.stroke();const val=maxY-i*(maxY-minY)/3;ctx.fillText(compact(val,2),3,yy+3);}
  ctx.fillText(compact(minX,0),p.l,h-7);ctx.fillText(compact(maxX,0),w-p.r-36,h-7);
  series.forEach((s,index)=>{if(!s.points.length)return;ctx.strokeStyle=s.color;ctx.lineWidth=2;ctx.beginPath();s.points.forEach((v,i)=>{const cmd=i?'lineTo':'moveTo';ctx[cmd](x(v[0]),y(v[1]));});ctx.stroke();ctx.fillStyle=s.color;ctx.fillRect(w-105,p.t+index*17,8,8);ctx.fillText(s.label,w-91,p.t+8+index*17);});
}
async function refresh() {
  try { const query=selectedPrefix?`?prefix=${encodeURIComponent(selectedPrefix)}`:''; const response=await fetch(`/api/status${query}`,{cache:'no-store'}); if(!response.ok)throw new Error(response.status); render(await response.json()); }
  catch(error){const pill=$('#live-pill');pill.className='pill idle';$('span',pill).textContent='Connection lost';}
}
$('#run-select').addEventListener('change',event=>{selectedPrefix=event.target.value;localStorage.setItem('evolife-dashboard-run',selectedPrefix);refresh();});
window.addEventListener('resize',()=>latestData&&render(latestData)); refresh(); setInterval(refresh,5000);
