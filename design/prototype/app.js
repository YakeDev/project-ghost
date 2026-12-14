/* Offline UX prototype. All data is synthetic; no browser storage or network. */
"use strict";
const model=globalThis.GhostPreview;
let state=model.newSession(), selectedFile=null, message="echo", confirmReset=false, historyIndex=-1;
const titles={menu:"Main menu",workspace:"Workspace",mission:"Mission Board",inbox:"Inbox",terminal:"Terminal",files:"File Explorer",network:"Network Atlas",events:"Event Viewer",journal:"Evidence Journal",report:"Report Desk",debrief:"Debrief",settings:"Settings & Help",recovery:"Recovery"};
const main=document.getElementById("main"),dock=document.getElementById("dock"),mobile=document.getElementById("mobile");
const esc=v=>String(v??"").replace(/[&<>"']/g,ch=>({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[ch]));
const btn=(label,view,primary=false)=>'<button data-view="'+view+'"'+(primary?' class="primary"':'')+'>'+esc(label)+'</button>';
const act=(label,action,disabled=false,cls="")=>'<button data-action="'+action+'" class="'+cls+'"'+(disabled?" disabled":"")+'>'+esc(label)+'</button>';
const panel=(title,body)=>'<section class="panel"><h2>'+esc(title)+'</h2>'+body+'</section>';
const active=()=>state.phase==="active";
const available=()=>state.phase==="available";
const mark=(label,done)=>'<div class="row"><span>'+esc(label)+'</span><span class="'+(done?"check":"pending")+'">'+(done?"✓ Done":"○ Pending")+'</span></div>';
const option=(v,label,sel)=>'<option value="'+esc(v)+'"'+(v===sel?" selected":"")+'>'+esc(label)+'</option>';
const field=(name,label)=>'<div class="form-field"><label for="'+name+'">'+esc(label)+'</label><textarea id="'+name+'" data-field="'+name+'" maxlength="1000"'+(!active()?" disabled":"")+'>'+esc(state[name])+'</textarea></div>';
const heading=(id,title,sub)=>'<p class="eyebrow">GHOST / '+id+'</p><h1>'+esc(title)+'</h1><p class="muted">'+esc(sub)+'</p>';
function change(action,rerender=true){state=model.dispatch(state,action);if(rerender)render();}
function navigation(){
 const nav=(views)=>views.map(v=>'<button data-view="'+v+'"'+(state.view===v?' aria-current="page"':'')+'>'+esc(titles[v])+'</button>').join("");
 dock.innerHTML=nav(["menu","workspace","mission","terminal","inbox","files","network","events","journal","report","debrief","settings","recovery"]);
 mobile.innerHTML=nav(["workspace","terminal","inbox","journal"])+'<button data-action="more">More</button>';
 document.getElementById("phase").textContent=state.phase;
 document.getElementById("rank").textContent="RECRUIT / "+state.earned+" XP";
 document.getElementById("mandate").innerHTML='<p class="eyebrow">OPERATION CONTEXT</p><h2>First Contact</h2><p class="muted">GEN-01 · '+esc(state.difficulty)+'</p>'+mark("Inspect brief",state.read)+mark("Record evidence",state.evidence)+mark("Submit report",state.phase==="completed")+'<p class="muted">Synthetic environment only.</p>'+btn("Mission details","mission");
 document.documentElement.style.fontSize=state.scale+"%";
}
function render(){
 navigation();
 let body="";
 switch(state.view){
  case "menu":main.replaceChildren(document.getElementById("menu-template").content.cloneNode(true));return;
  case "workspace":body=heading("UX-02","Operator workspace","Your local mission and investigation tools.")+panel("GEN-01 / First Contact",'<p>'+esc(state.phase)+'</p><div class="actions">'+btn("Open mandate","mission",true)+btn("Open terminal","terminal")+'</div>')+'<div class="grid">'+[["Inbox","inbox"],["File Explorer","files"],["Evidence Journal","journal"],["Report Desk","report"],["Network Atlas","network"],["Event Viewer","events"]].map(([label,v])=>panel(label,btn("Open",v))).join("")+'</div>';break;
  case "mission":body=heading("UX-03","First Contact","GEN-01 / onboarding demonstration")+panel("Mission brief","<p>Examine a synthetic document, preserve an observation and submit a short report.</p><p>Scope: local virtual workspace. No external systems.</p>"+'<div class="form-field"><label for="difficulty">Difficulty</label><select id="difficulty"'+(!available()?" disabled":"")+'>'+["Guided","Standard","Expert"].map(v=>option(v,v,state.difficulty)).join("")+'</select></div><div class="actions">'+(available()?act("Accept mission","accept",false,"primary"):state.phase==="completed"?act("Replay mission","replay"):btn("Resume workspace","workspace",true))+'</div>')+panel("Objectives",mark("Inspect brief",state.read)+mark("Preserve evidence",state.evidence)+mark("Submit report",state.phase==="completed"));break;
  case "inbox":body=heading("UX-04","Inbox","Fictional messages from the GHOST team.")+'<div class="grid">'+panel("Messages",'<div class="list"><button data-message="echo">Echo · Welcome to GHOST</button><button data-message="mira">Mira · Mission scope</button></div>')+panel(message==="echo"?"Echo / Welcome":"Mira / Scope",message==="echo"?"<p>Your first operation begins in the local training workspace. Review the mandate and document observations.</p>":"<p>Only the virtual training files are within scope. Use authorized resources and the report desk.</p>")+ '</div>';break;
  case "terminal":body=heading("UX-05","Ghost Terminal","An internal interpreter; never a host shell.")+(!active()?'<div class="banner">Accept or replay the mission to interact with the terminal. '+btn("Mission board","mission")+'</div>':'')+'<section class="terminal" data-theme="'+esc(state.theme)+'"><p class="prompt">GHOST // VIRTUAL SESSION</p><div class="history" id="history"><pre>OFFLINE / SIMULATION\nType help to view supported commands.</pre>'+state.history.map(r=>'<pre><span class="prompt">operator@ghost:~$ '+esc(r.input)+'</span>\n<span class="'+(!r.ok?"error":"")+'">'+esc(r.output)+'</span></pre>').join("")+'</div><form id="command-form" class="command"><label class="prompt" for="command">operator@ghost:~$</label><input id="command" autocomplete="off" spellcheck="false" maxlength="256"'+(!active()?" disabled":"")+'><button class="primary"'+(!active()?" disabled":"")+'>Run</button></form></section>';break;
  case "files":body=heading("UX-06","File Explorer","/home/operator · virtual files")+'<div class="grid">'+panel("Directory",'<div class="list">'+Object.keys(model.files).map(f=>'<button data-file="'+f+'"'+(!active()?" disabled":"")+'>'+f+'</button>').join("")+'</div>')+panel(selectedFile??"File preview",active()&&selectedFile?'<pre>'+esc(model.files[selectedFile])+'</pre>'+btn("Evidence Journal","journal"):'<p class="muted">Accept a mission and select a document to inspect it.</p>")+'</div>';break;
  case "network":body=heading("UX-07","Network Atlas","Concept view only · synthetic topology, no scanning.")+panel("Virtual topology",'<svg viewBox="0 0 420 180" role="img" aria-label="Fictional gateway and two hosts"><g stroke="#718194" fill="#202733"><path d="M210 52 L98 123 M210 52 L322 123" fill="none" stroke-width="2"/><rect x="160" y="16" width="100" height="44" rx="4"/><rect x="48" y="112" width="100" height="44" rx="4"/><rect x="272" y="112" width="100" height="44" rx="4"/></g><g fill="#E8EDF2" text-anchor="middle" font-size="13"><text x="210" y="42">Gateway</text><text x="98" y="139">Host A</text><text x="322" y="139">Host B</text></g></svg><p class="muted">Static design specimen, not a discovered network.</p>')+panel("List alternative","<p>Gateway · Host A · Host B</p>");break;
  case "events":body=heading("UX-08","Event Viewer","Illustrative local session timeline.")+panel("Activity",mark("Mandate accepted",!available())+mark("Brief inspected",state.read)+mark("Observation recorded",state.evidence)+mark("Report completed",state.phase==="completed"));break;
  case "journal":body=heading("UX-09","Evidence Journal","Distinguish observations from hypotheses.")+panel("Observation",'<p>Reference: brief.txt · '+(state.read?"inspected":"not inspected")+'</p>'+field("note","Record your observation")+act("Attach observation","evidence",!active()||!state.read,"primary")+'<p id="evidence-state" class="'+(state.evidence?"check":"muted")+'">'+(state.evidence?"✓ Attached":"Not attached")+'</p>'+btn("Report Desk","report"));break;
  case "report":body=heading("UX-10","Report Desk","Submit a structured report in the demonstration.")+panel("Report draft",field("finding","Finding")+'<p>Evidence: '+(state.evidence?"✓ Attached observation":"○ No attached observation")+'</p>'+field("hypothesis","Hypothesis")+'<div class="form-field"><label for="confidence">Confidence</label><select id="confidence"'+(!active()?" disabled":"")+'>'+["low","medium","high"].map(v=>option(v,v,state.confidence)).join("")+'</select></div>'+field("recommendation","Recommendation")+act("Submit report","submit",!active(),"primary"));break;
  case "debrief":{const r=state.result;body=heading("UX-11","Debrief & progression","Demo scoring only; not a competence assessment.")+(r?panel(r.pass?"Mission completed":"Further investigation needed",'<div class="score">'+r.score+'/100</div>'+[["Objectives",r.objectives,50],["Evidence",r.evidence,30],["Report",r.report,20]].map(([n,v,max])=>'<div class="row"><span>'+n+'</span><span>'+v+'/'+max+'</span></div><div class="bar"><span style="width:'+(100*v/max)+'%"></span></div>').join("")+'<p>XP: '+state.earned+' · Best: '+state.best+'</p><div class="actions">'+(r.pass?act("Replay","replay",false,"primary"):btn("Return to report","report",true))+btn("Mission board","mission")+'</div>'):panel("No submission","<p>Complete a report to receive feedback.</p>"+btn("Report Desk","report")));break;}
  case "settings":body=heading("UX-12","Settings & Help","Local preview preferences.")+panel("Appearance",'<div class="form-field"><label for="theme">Terminal theme</label><select id="theme">'+[["ghost","Ghost Terminal"],["classic","Classic Hacker"],["elite","Elite Cyber Ops"]].map(([v,l])=>option(v,l,state.theme)).join("")+'</select></div><div class="form-field"><label for="scale">Text size</label><select id="scale">'+[100,115,130].map(v=>option(String(v),v+"%",String(state.scale))).join("")+'</select></div>')+panel("Help","<p>Use the mission board, terminal or files, journal and report. This demo keeps its state only until the page is closed.</p>"+btn("Terminal","terminal"));break;
  case "recovery":body=heading("UX-13","Session recovery","Reset demonstration only; no disk persistence.")+panel("Local session",confirmReset?'<p class="warn">Reset all demo progress and XP?</p>'+act("Confirm reset","reset",false,"danger")+act("Cancel","cancel-reset"):'<p>Current in-memory session is available.</p>'+act("Start reset","request-reset",false,"danger")+btn("Return to workspace","workspace"));break;
 }
 main.innerHTML=body;
 const log=document.getElementById("history");if(log)log.scrollTop=log.scrollHeight;
}
document.addEventListener("click",e=>{
 const b=e.target.closest("button");if(!b)return;
 if(b.dataset.view){change({type:"navigate",view:b.dataset.view});main.focus();return;}
 if(b.dataset.file){selectedFile=b.dataset.file;change({type:"read",file:selectedFile});return;}
 if(b.dataset.message){message=b.dataset.message;render();return;}
 const a=b.dataset.action;
 if(a==="more"){main.innerHTML=heading("MENU","All applications","Select a workspace surface.")+'<div class="list">'+Object.keys(titles).map(v=>btn(titles[v],v)).join("")+'</div>';main.focus();}
 else if(a==="request-reset"){confirmReset=true;render();}
 else if(a==="cancel-reset"){confirmReset=false;render();}
 else if(a==="reset"){confirmReset=false;selectedFile=null;historyIndex=-1;change({type:"reset",confirmed:true});}
 else if(["accept","evidence","submit","replay"].includes(a)){if(a==="replay"){selectedFile=null;historyIndex=-1;}change({type:a});}
});
document.addEventListener("input",e=>{if(e.target.dataset.field){change({type:"edit",field:e.target.dataset.field,value:e.target.value},false);if(e.target.dataset.field==="note"){const el=document.getElementById("evidence-state");if(el){el.textContent="Not attached";el.className="muted";}}}});
document.addEventListener("change",e=>{const el=e.target;if(["theme","difficulty","confidence","scale"].includes(el.id))change({type:el.id,value:el.id==="scale"?Number(el.value):el.value});});
document.addEventListener("submit",e=>{if(e.target.id!=="command-form")return;e.preventDefault();const input=document.getElementById("command");change({type:"terminal",input:input.value});historyIndex=-1;document.getElementById("command")?.focus();});
document.addEventListener("keydown",e=>{if(e.target.id!=="command"||!["ArrowUp","ArrowDown"].includes(e.key))return;const h=state.history.filter(r=>r.ok);if(!h.length)return;e.preventDefault();if(historyIndex<0)historyIndex=h.length;historyIndex=Math.max(0,Math.min(h.length,historyIndex+(e.key==="ArrowUp"?-1:1)));e.target.value=h[historyIndex]?.input??"";});
render();
