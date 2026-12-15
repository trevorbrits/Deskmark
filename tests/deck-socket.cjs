// Run with a running Deskmark and ws installed under build/deck-test. No existing key is changed.
const {WebSocketServer}=require("../build/deck-test/node_modules/ws");
const {spawn}=require("node:child_process");
const path=require("node:path");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const dir=path.resolve(__dirname,"../build/io.github.trevorbrits.deskmark.sdPlugin");
const manifest=JSON.parse(fs.readFileSync(path.join(dir,"manifest.json"),"utf8"));
const script=fs.readFileSync(path.join(dir,"inspector.html"),"utf8").split("<script>")[1].split("</script>")[0];
new (require("node:vm").Script)(script);
const server=new WebSocketServer({host:"127.0.0.1",port:0});
const context="test-key";
const action=manifest.UUID+".layout";
let child,done=false;
const timeout=setTimeout(()=>{throw new Error("Plugin did not respond")},12000);
server.on("listening",()=>{
  child=spawn(path.join(dir,manifest.CodePath),["-port",String(server.address().port),"-pluginUUID","fixture","-registerEvent","registerPlugin","-info","{}"],{windowsHide:true});
  child.on("exit",code=>{if(!done)throw new Error("Plugin quit early: "+code)});
});
server.on("connection",ws=>{
  const send=(event,payload)=>ws.send(JSON.stringify({event,action,context,payload}));
  ws.on("message",buf=>{
    const msg=JSON.parse(buf.toString());
    if(msg.event==="registerPlugin"){
      assert.equal(msg.uuid,"fixture");
      send("sendToPlugin",{request:"list"});
    }else if(msg.event==="sendToPropertyInspector"){
      assert.equal(msg.context,context);
      assert.equal(msg.payload.ok,true,"Check that Deskmark is running");
      const {layouts,apps}=msg.payload;
      assert.ok(layouts.length && apps.length>=2);
      for(const item of [...layouts,...apps]) assert.deepEqual(Object.keys(item).sort(),["id","name"]);
      console.log("Plugin registered, "+layouts.length+" layouts and "+apps.length+" app choices, only names and IDs shared");
      send("willAppear",{settings:{id:layouts[0].id}});
    }else if(msg.event==="setTitle"){
      assert.ok(msg.payload.title && !["Set up","Offline"].includes(msg.payload.title));
      send("keyDown",{settings:{id:"deleted-fixture-id"}});
    }else if(msg.event==="showAlert"){
      console.log("Key title received, deleted ID declined");
      done=true;clearTimeout(timeout);ws.close();server.close();
    }else throw new Error("Unexpected "+msg.event);
  });
});
