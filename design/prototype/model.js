/* GHOST UX demo only — no host access, no network, no persistence. */
function createPreviewModel(){
  const files={"brief.txt":"Training workspace. Locate the assigned document, record an observation and submit a short report.","notes.txt":"Synthetic resources only. No external connections."};
  const newSession=()=>({phase:"available",view:"menu",theme:"ghost",difficulty:"Standard",read:false,evidence:false,note:"",finding:"",hypothesis:"",recommendation:"",confidence:"medium",history:[],result:null,earned:0,best:0,scale:100});
  const views=["menu","workspace","mission","inbox","terminal","files","network","events","journal","report","debrief","settings","recovery"];
  function command(input){
    if(typeof input!=="string"||input.length>256||/[\u0000-\u001f\u007f-\u009f]/.test(input))return {ok:false,output:"Invalid input."};
    const p=input.split(" ").filter(Boolean);
    if(p.length===1&&p[0]==="pwd")return {ok:true,output:"/home/operator"};
    if(p.length===1&&p[0]==="ls")return {ok:true,output:Object.keys(files).join("\n")};
    if(p.length===1&&p[0]==="help")return {ok:true,output:"pwd\nls\ncat <file>\nhelp"};
    if(p.length===2&&p[0]==="cat"){const k=p[1].replace(/^\/home\/operator\//,"");if(Object.prototype.hasOwnProperty.call(files,k))return {ok:true,output:files[k],file:k};return {ok:false,output:"Virtual file not found."};}
    return {ok:false,output:"Unsupported command or arguments. Type help."};
  }
  function dispatch(state,action){
    const s=JSON.parse(JSON.stringify(state));
    switch(action.type){
      case "navigate":if(views.includes(action.view))s.view=action.view;break;
      case "accept":if(s.phase==="available"){s.phase="active";s.view="workspace";}break;
      case "difficulty":if(s.phase==="available"&&["Guided","Standard","Expert"].includes(action.value))s.difficulty=action.value;break;
      case "theme":if(["ghost","classic","elite"].includes(action.value))s.theme=action.value;break;
      case "scale":if([100,115,130].includes(action.value))s.scale=action.value;break;
      case "read":if(s.phase==="active"&&action.file==="brief.txt")s.read=true;break;
      case "terminal":if(s.phase==="active"){const r=command(action.input);s.history.push({input:r.ok?action.input:"[rejected input]",output:r.output,ok:r.ok});s.history=s.history.slice(-60);if(r.file==="brief.txt")s.read=true;}break;
      case "edit":if(s.phase==="active"&&["note","finding","hypothesis","recommendation"].includes(action.field)&&typeof action.value==="string"){s[action.field]=action.value.slice(0,1000);if(action.field==="note")s.evidence=false;}break;
      case "confidence":if(s.phase==="active"&&["low","medium","high"].includes(action.value))s.confidence=action.value;break;
      case "evidence":if(s.phase==="active"&&s.read&&s.note.trim().length>0)s.evidence=true;break;
      case "submit":if(s.phase==="active"){const complete=!!(s.finding.trim()&&s.hypothesis.trim()&&s.recommendation.trim());const validEvidence=s.evidence&&s.note.trim().length>0;const objectives=s.read?50:0, evidence=validEvidence?30:0, report=complete?20:0;const score=objectives+evidence+report;const pass=s.read&&validEvidence&&complete&&score>=70;s.result={objectives,evidence,report,score,pass};s.view="debrief";if(pass){s.phase="completed";s.best=Math.max(s.best,score);if(!s.earned)s.earned=score;}}break;
      case "replay":if(s.phase==="completed"){const next=newSession();return {...next,phase:"active",view:"workspace",theme:s.theme,scale:s.scale,difficulty:s.difficulty,earned:s.earned,best:s.best};}break;
      case "reset":if(action.confirmed===true){return {...newSession(),theme:s.theme,scale:s.scale};}break;
    }
    return s;
  }
  return {newSession,dispatch,command,files,views};
}
globalThis.GhostPreview = createPreviewModel();
