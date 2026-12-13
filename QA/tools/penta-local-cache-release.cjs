'use strict';
// Standing owner authorization: trim only known unused desktop working sets and
// discard clean filesystem cache. No document/app closure, service stops or data deletion.
const cp=require('node:child_process'),os=require('node:os');
function release(){
 const before=os.freemem();
 const command="$ErrorActionPreference='Stop'; Add-Type 'using System; using System.Runtime.InteropServices; public static class PentaCacheTrim { [DllImport(\"psapi.dll\")] public static extern bool EmptyWorkingSet(IntPtr h); }'; Get-Process 'Docker Desktop',ChatGPT,Photos,CambridgeReader,msedgewebview2,msedge,Zoom,explorer,SearchHost,TextInputHost,StartMenuExperienceHost,Code,Copilot,SupportAssistAgent,'Dell.TechHub.Instrumentation.SubAgent','Dell.TechHub.Diagnostics.SubAgent','Dell.CoreServices.Client' -ErrorAction SilentlyContinue | ForEach-Object { try { [void][PentaCacheTrim]::EmptyWorkingSet($_.Handle) } catch {} }; exit 0";
 const desktop=cp.spawnSync('C:/Users/Admin/.cache/codex-runtimes/codex-primary-runtime/dependencies/native/powershell/pwsh.exe',['-NoProfile','-Command',command],{windowsHide:true,timeout:15000,stdio:'ignore'});
 const cache=cp.spawnSync('wsl',['-d','docker-desktop','-u','root','--','sh','-c','sync; echo 3 > /proc/sys/vm/drop_caches'],{windowsHide:true,timeout:15000,stdio:'ignore'});
 return{before,after:os.freemem(),desktopExit:desktop.status,cacheExit:cache.status,closedApps:false,deletedData:false};
}
module.exports={release};
