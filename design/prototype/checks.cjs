// Run: node design/prototype/checks.cjs
require("./model.js");
const m=globalThis.GhostPreview;
const assert=require("node:assert/strict");
let count=0,s=m.newSession();
function check(name,test){assert.ok(test,name);count++;console.log("PASS "+name);}
function go(a){s=m.dispatch(s,a);}
check("13 surfaces",m.views.length===13);
check("unknown command denied",!m.command("unknown").ok);
check("no host path",!m.command("cat C:/test.txt").ok);
check("bounded command",!m.command("a".repeat(257)).ok);
check("pwd",m.command("pwd").output==="/home/operator");
go({type:"submit"});check("cannot submit before acceptance",s.result===null);
go({type:"accept"});go({type:"submit"});check("insufficient stays active",s.phase==="active"&&s.earned===0);
go({type:"terminal",input:"cat brief.txt"});check("terminal read tracks objective",s.read);
go({type:"edit",field:"note",value:"synthetic test"});go({type:"evidence"});
for(const field of ["finding","hypothesis","recommendation"])go({type:"edit",field,value:"synthetic test"});
go({type:"submit"});check("completion",s.phase==="completed"&&s.result.pass&&s.earned===100);
go({type:"replay"});check("replay preserves XP",s.phase==="active"&&s.earned===100&&!s.read);
go({type:"reset",confirmed:false});check("reset requires confirmation",s.phase==="active");
go({type:"reset",confirmed:true});check("explicit reset",s.phase==="available"&&s.earned===0);
console.log(count+"/12 passed");
