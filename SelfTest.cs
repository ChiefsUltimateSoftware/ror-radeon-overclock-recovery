using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Text;
namespace RadeonRecovery {
    internal static class SelfTest {
        const string Xml="<SYSTEM><CPU><FEATURE ID='3' Enabled='True'><STATES><STATE ID='0' Value='99'/></STATES></FEATURE></CPU><GPU DevID='744C' RevID='C8'><FEATURE ID='3' Enabled='True'><STATES><STATE ID='0' Value='15'/></STATES></FEATURE><FEATURE ID='26' Enabled='True'><STATES><STATE ID='3' Enabled='False' Value='1111'/><STATE ID='4' Enabled='False' Value='3144'/></STATES></FEATURE><FEATURE ID='12' Enabled='False'><STATES><STATE ID='0' Enabled='False' Value='1095'/></STATES></FEATURE><FEATURE ID='5' Enabled='True'><STATES><STATE ID='0' Enabled='False' Value='2710'/></STATES></FEATURE><FEATURE ID='27' Enabled='False'><STATES><STATE ID='0' Enabled='True' Value='3'/></STATES></FEATURE><FEATURE ID='22' Enabled='False'><STATES><STATE ID='0' Value='30'/><STATE ID='1' Value='23'/></STATES></FEATURE></GPU></SYSTEM>";
        static void Assert(bool b,string note){if(!b)throw new Exception("Self-test: "+note);}
        static Profile Parse(string text){return Profile.Parse(Encoding.UTF8.GetBytes(text));}
        static void Reject(Action f,string note){bool rejected=false;try{f();}catch(InvalidDataException){rejected=true;}catch(System.Xml.XmlException){rejected=true;}Assert(rejected,note);}
        [DllImport("user32.dll",CharSet=CharSet.Auto)] static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam);
        [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool ShowWindow(IntPtr hwnd,int command);
        static void WaitUi(Func<bool> test,string note){
            var clock=Stopwatch.StartNew();
            do{Application.DoEvents();if(test())return;Thread.Sleep(10);}while(clock.ElapsedMilliseconds<2000);
            Assert(false,note);
        }
        static bool Restored(TrayWindow w,FormWindowState state){return w.Visible&&IsWindowVisible(w.Handle)&&!w.NativeMinimized&&w.WindowState==state;}
        static void TestTrayCycle(){
            // Use the production base class, without instantiating Dashboard,
            // running ADLX, starting monitors or touching the real profile.
            using(var w=new TrayWindow{Text="ROR window self-test",Opacity=0,Width=400,Height=250,StartPosition=FormStartPosition.CenterScreen}){
                w.Show();
                WaitUi(()=>Restored(w,FormWindowState.Normal),"initial test window visible");
                var hwnd=w.Handle;
                for(int i=0;i<3;i++){
                    SendMessage(w.Handle,0x0112,new IntPtr(0xF020),IntPtr.Zero); // same command as titlebar Minimize
                    WaitUi(()=>!w.Visible&&!IsWindowVisible(w.Handle),"native minimize hides to tray");
                    w.RevealFromNotificationTray();
                    WaitUi(()=>Restored(w,FormWindowState.Normal),"tray restores normal window after native minimize");
                    Assert(w.Handle==hwnd,"tray cycle keeps native window handle");
                }
                w.WindowState=FormWindowState.Maximized;
                WaitUi(()=>Restored(w,FormWindowState.Maximized),"test window maximized");
                SendMessage(w.Handle,0x0112,new IntPtr(0xF020),IntPtr.Zero);
                WaitUi(()=>!w.Visible&&!IsWindowVisible(w.Handle),"maximized window hides with native minimize");
                w.RevealFromNotificationTray();
                WaitUi(()=>Restored(w,FormWindowState.Maximized),"tray restores maximized window");
                // Direct native minimize (without SC_MINIMIZE) exercises the
                // deferred WM_SIZE fallback, not just the command interception.
                w.WindowState=FormWindowState.Normal;
                WaitUi(()=>Restored(w,FormWindowState.Normal),"normal after maximize");
                ShowWindow(w.Handle,6); // SW_MINIMIZE
                WaitUi(()=>!w.Visible&&!IsWindowVisible(w.Handle),"direct native minimize deferred hide");
                w.RevealFromNotificationTray();
                WaitUi(()=>Restored(w,FormWindowState.Normal),"tray restores externally minimized HWND");
                // A request to reopen before the queued hide runs wins.
                SendMessage(w.Handle,0x0112,new IntPtr(0xF020),IntPtr.Zero);
                w.RevealFromNotificationTray();Application.DoEvents();
                Assert(Restored(w,FormWindowState.Normal),"open cancels queued minimize");
                w.HideToNotificationTray();
                WaitUi(()=>!w.Visible&&!IsWindowVisible(w.Handle),"explicit hide");
                w.RevealFromNotificationTray();
                WaitUi(()=>Restored(w,FormWindowState.Normal),"explicit hide restores");
                w.Close();
            }
        }
        public static void Run(){AppBrand.AssertExecutableIcon();TestTrayCycle();Assert(Dashboard.ClockText(600000)=="10:00"&&Dashboard.ClockText(90000)=="01:30"&&Dashboard.ClockText(60000)=="01:00"&&Dashboard.ClockText(1)=="00:01"&&Dashboard.ClockText(-1)=="00:00","visual countdown formatting");foreach(int size in new[]{16,32,48}){using(var icon=AppBrand.LoadIcon(size)){Assert(icon.Width==size&&icon.Height==size,"ROR embedded icon size "+size);}}var p=Parse(Xml);var v=p.Desired("fast");Assert(v.Count==6&&v["coremin"]=="1111"&&v["core"]=="3144"&&v["volt"]=="1095"&&v["vram"]=="2710"&&v["power"]=="15"&&v["memtiming"]=="fast","decode user's schema and ignore CPU/fan");
            // Round-trip persisted configuration without touching the user's actual settings.
            var saved=Settings.Imported("test.xml",Encoding.UTF8.GetBytes(Xml),123);
            Assert(saved.NeedsVerification&&!saved.Armed&&saved.LastAttemptUtcTicks==123,"new import persists in a safe unarmed state");
            using(var ms=new MemoryStream()){
                var serializer=new System.Xml.Serialization.XmlSerializer(typeof(Settings));
                serializer.Serialize(ms,saved);ms.Position=0;
                var reopened=(Settings)serializer.Deserialize(ms);
                Assert(reopened.ProfileName=="test.xml"&&reopened.ReadProfile().KnownTiming=="fast"&&reopened.NeedsVerification&&!reopened.Armed,"import survives config reload without original XML");
                reopened.NeedsVerification=false;reopened.Armed=true;reopened.Timing="fast";reopened.DriverVersion="test-driver";reopened.PnpId="test-device";reopened.EngineHash="test-engine";
                ms.SetLength(0);ms.Position=0;serializer.Serialize(ms,reopened);ms.Position=0;
                var armed=(Settings)serializer.Deserialize(ms);
                Assert(armed.Armed&&!armed.NeedsVerification&&armed.ReadProfile().Desired(armed.Timing)["core"]=="3144","armed profile survives config reload");
            }
            using(var guideIcon=AppBrand.LoadIcon(48))using(var guide=new GuideWindow(guideIcon)){
                Assert(guide.GuideText.Contains("First-time setup")&&guide.GuideText.Contains("Startup check — 01:30")&&guide.GuideText.Contains("Learn stock settings")&&guide.GuideText.Contains("Tweak Mode")&&guide.GuideText.Contains("Restore Now")&&guide.GuideText.Contains("Apply Profile Now")&&guide.GuideText.Contains("Reset Settings")&&!guide.GuideText.Contains("Profile tested")&&guide.GuideText.Contains("End Program")&&guide.GuideText.Contains("Troubleshooting and updates"),"embedded guide populated");
            }
            // The real monotonic session schedule drives both displayed time
            // and actual polling. Exercise startup gate, pause, completion,
            // unchanged poll deadline, and recurring ten-minute periods.
            var schedule=new SessionSchedule();
            Assert(!schedule.StartupComplete&&!schedule.CanPoll(true,true,true,false,false,false),"poll gated before startup");
            Assert(schedule.BeginStartup(1234)&&schedule.StartupDeadline==91234,"startup begins at arm/launch");
            Assert(!schedule.BeginStartup(9999)&&SessionSchedule.Remaining(schedule.StartupDeadline,31234)==60000,"startup deadline does not restart on refresh");
            Assert(schedule.BeginStartupCheck()&&schedule.StartupChecking&&!schedule.StartupComplete,"startup is checking, not complete");
            Assert(!schedule.CanPoll(true,true,true,false,false,false),"checking blocks poll");
            schedule.FinishStartup(false);Assert(!schedule.StartupComplete&&schedule.BeginStartup(91234),"failed check may restart");
            Assert(schedule.BeginStartupCheck(),"retry startup");schedule.FinishStartup(true);
            Assert(schedule.StartupComplete&&!schedule.StartupChecking&&!schedule.BeginStartup(400000)&&schedule.CanPoll(true,true,true,false,false,false),"startup complete stays complete for session");
            schedule.StartPoll(400000);Assert(schedule.PollDeadline==1000000&&SessionSchedule.Remaining(schedule.PollDeadline,460000)==540000,"ten-minute deadline visible");
            schedule.StartPoll(460000);Assert(schedule.PollDeadline==1000000,"UI refresh cannot extend poll");
            Assert(schedule.KeepPollForVerification(true,true,true,true,false,false)&&!schedule.CanPoll(true,true,true,false,true,false),"diagnostic preserves deadline while preventing concurrent engine polling");
            Assert(!schedule.KeepPollForVerification(false,true,true,true,false,false)&&!schedule.KeepPollForVerification(true,false,true,true,false,false)&&!schedule.KeepPollForVerification(true,true,true,true,true,false)&&!schedule.KeepPollForVerification(true,true,false,true,false,false),"new fault, pause or invalid binding supersedes diagnostic deadline preservation");
            Assert(schedule.PollDeadline==1000000&&SessionSchedule.Remaining(schedule.PollDeadline,550000)==450000,"successful diagnostic leaves the original countdown unchanged");
            schedule.StartPoll(550000);Assert(schedule.PollDeadline==1000000,"resuming poll after verification cannot reset its deadline");
            Assert(!schedule.CanPoll(true,true,true,true,false,false)&&!schedule.CanPoll(false,true,true,false,false,false),"pending or paused stops poll");
            schedule.StopPoll();Assert(schedule.PollDeadline<0&&schedule.StartupComplete,"poll stop preserves startup complete");
            schedule.StartPoll(701234);Assert(schedule.PollDeadline==1301234,"next ten-minute cycle after readback");
            schedule.Reset();
            Assert(!schedule.StartupComplete&&!schedule.StartupChecking&&schedule.StartupDeadline==-1&&schedule.PollDeadline==-1&&!schedule.CanPoll(true,true,true,false,false,false),"reset clears both session schedules");
            Assert(schedule.BeginStartup(800000)&&schedule.StartupDeadline==890000,"new setup after reset starts a new 90-second startup initialization");
            // Startup Check Now must only advance the initialization/read
            // timer, never the separate restoration timer created on mismatch.
            var startupMismatch=new SessionSchedule();
            Assert(startupMismatch.BeginStartup(5000)&&!CountdownAdvance.IsRestoreTimer(startupMismatch.StartupDeadline,false,false,false,true,false),"startup timer is Check Now");
            startupMismatch.ShortenStartup(7000);
            Assert(startupMismatch.StartupDeadline==8000&&startupMismatch.BeginStartupCheck()&&!startupMismatch.StartupRestorePending&&!startupMismatch.StartupComplete,"Check Now expires only the read-only startup stage");
            // Read-only decision uses the same eligibility rule as recovery.
            var startupLive=new Dictionary<string,string>(v);startupLive["coremin"]="500";
            var startupObservation=PollRules.Observe(v,startupLive,null);
            Assert(PollRules.WantsRestore(new Settings(),startupObservation),"normal-mode startup mismatch needs a restore");
            long startupRestoreAt=startupMismatch.DeferStartupRestore(8500);
            Assert(startupRestoreAt==68500&&startupMismatch.StartupRestorePending&&startupMismatch.StartupChecking&&!startupMismatch.StartupComplete,"first startup read starts a fresh 60-second restore timer");
            Assert(CountdownAdvance.IsRestoreTimer(startupRestoreAt,false,false,false,false,false)&&!startupMismatch.CanPoll(true,true,true,true,false,false),"button becomes Restore Now while startup and poll wait");
            Assert(CountdownAdvance.Shorten(startupRestoreAt,9500)==10500&&startupRestoreAt==68500,"only separate Restore Now may shorten the restoration deadline");
            startupMismatch.FinishStartup(true);startupMismatch.StartPoll(68500);
            Assert(startupMismatch.StartupComplete&&!startupMismatch.StartupRestorePending&&startupMismatch.PollDeadline==668500,"startup restoration completion starts normal ten-minute poll");
            var startupAlreadyMatches=new SessionSchedule();startupAlreadyMatches.BeginStartup(0);startupAlreadyMatches.BeginStartupCheck();
            Assert(!PollRules.WantsRestore(new Settings(),PollRules.Observe(v,v,null)),"startup matching profile needs no write");startupAlreadyMatches.FinishStartup(true);
            Assert(startupAlreadyMatches.StartupComplete&&!startupAlreadyMatches.StartupRestorePending,"startup matching check completes immediately");
            var startupPauseDuringRestore=new SessionSchedule();startupPauseDuringRestore.BeginStartup(0);startupPauseDuringRestore.BeginStartupCheck();startupPauseDuringRestore.DeferStartupRestore(90000);startupPauseDuringRestore.CancelStartup();
            Assert(!startupPauseDuringRestore.StartupRestorePending&&!startupPauseDuringRestore.StartupChecking&&!startupPauseDuringRestore.StartupComplete&&startupPauseDuringRestore.BeginStartup(91000),"pausing startup restore cancels both stages");
            var startupUpdateDuringRestore=new SessionSchedule();startupUpdateDuringRestore.BeginStartup(0);startupUpdateDuringRestore.BeginStartupCheck();startupUpdateDuringRestore.DeferStartupRestore(90000);startupUpdateDuringRestore.RequeueStartup(92000);
            Assert(!startupUpdateDuringRestore.StartupRestorePending&&!startupUpdateDuringRestore.StartupChecking&&startupUpdateDuringRestore.StartupDeadline==92000,"update hold requeues startup without a stale restoration stage");
            Assert(!CountdownAdvance.IsRestoreTimer(10000,false,true,false,false,false)&&CountdownAdvance.IsRestoreTimer(10000,false,true,true,false,false)&&!CountdownAdvance.IsRestoreTimer(10000,true,false,false,false,false),"diagnostic and update timers remain nonwriting; final fault countdown is restore");
            var advanceSchedule=new SessionSchedule();
            Assert(advanceSchedule.BeginStartup(5000),"startup manual advance test");
            advanceSchedule.ShortenStartup(7000);Assert(advanceSchedule.StartupDeadline==8000,"Check Now shortens actual startup deadline");
            advanceSchedule.BeginStartupCheck();advanceSchedule.FinishStartup(true);advanceSchedule.StartPoll(10000);
            advanceSchedule.ShortenPoll(15000);Assert(advanceSchedule.PollDeadline==16000,"Check Now shortens actual recurring poll deadline");
            advanceSchedule.ShortenPoll(15500);Assert(advanceSchedule.PollDeadline==16000,"second press cannot lengthen countdown");
            advanceSchedule.StopPoll();advanceSchedule.ShortenPoll(17000);Assert(advanceSchedule.PollDeadline==-1,"manual advance cannot create an idle timer");
            Assert(CountdownAdvance.Shorten(80000,1000)==2000&&CountdownAdvance.Shorten(1500,1000)==1500,"restore countdown shortens to one second and never extends");
            Assert(CountdownAdvance.Available(true,true,true,false,false,5000,1000)&&!CountdownAdvance.Available(true,true,true,false,true,5000,1000)&&!CountdownAdvance.Available(false,true,true,false,false,5000,1000)&&!CountdownAdvance.Available(true,true,true,true,false,5000,1000),"no manual advance when paused, busy or update-held");
            Assert(CountdownAdvance.SameFault(5,1234,5,1234)&&!CountdownAdvance.SameFault(5,1234,6,1235)&&!CountdownAdvance.SameFault(5,1234,5,1235)&&!CountdownAdvance.SameFault(-1,-1,-1,-1),"manual restore is bound to current fault; new events invalidate");
            var pausedSchedule=new SessionSchedule();pausedSchedule.BeginStartup(1);pausedSchedule.CancelStartup();
            Assert(!pausedSchedule.StartupComplete&&pausedSchedule.StartupDeadline<0&&pausedSchedule.BeginStartup(999),"canceled startup restarts after re-arm");
            // Fault-event bursts and delayed resets: no probes or writes overlap.
            Assert(SessionSchedule.StartupDelayMs==90000,"90-second startup delay");
            var gate=new FaultBurstGate();
            Assert(gate.Accept(false,false,1000),"unattributed WER starts read-only diagnostics");
            for(int i=0;i<100;i++)Assert(!gate.Accept(false,false,1001+i),"duplicate WER reports coalesced");
            Assert(gate.Accept(false,true,1100)&&!gate.Accept(false,true,1101),"AMD attribution upgrade preserved once");
            Assert(gate.Accept(true,true,1102),"System fault is never dropped by WER coalescing");
            var sequence=new FaultSequence();
            Assert(sequence.Signal(1000,false,false)&&sequence.Active&&!sequence.Attributed&&sequence.NextDeadline==1000,"initial timeout hint requests immediate read");
            int generation=sequence.Generation;
            for(int i=0;i<FaultSequence.ProbeCount;i++){
                long target=1000+i*15000L;
                Assert(sequence.NextDeadline==target&&!sequence.FinalWait,"probe schedule 0/15/30/45/60 seconds");
                Assert(sequence.FinishProbe(generation,target),"one completed read-only probe");
                if(i==1)Assert(!sequence.Signal(target+100,false,false)&&sequence.Generation==generation,"WER duplicate does not restart sequence");
            }
            Assert(!sequence.Active&&!sequence.FinalWait&&sequence.NextDeadline==-1,"five checks with no eligible mismatch end diagnostics without restoration");
            var afterClean=new SessionSchedule();afterClean.BeginStartup(0);afterClean.BeginStartupCheck();afterClean.FinishStartup(true);
            Assert(afterClean.ResumeStartupAfterFault(61000)==-1&&afterClean.CanPoll(true,true,true,sequence.Active,false,false),"clean fault sequence allows regular monitoring");
            afterClean.StartPoll(61000);
            Assert(afterClean.PollDeadline==661000,"clean fault sequence restarts full ten-minute interval");
            var interruptedStartup=new SessionSchedule();interruptedStartup.BeginStartup(0);
            Assert(interruptedStartup.ResumeStartupAfterFault(61000)==90000&&!interruptedStartup.StartupComplete&&!interruptedStartup.CanPoll(true,true,true,false,false,false),"clean diagnostics preserve pending startup check");
            interruptedStartup.BeginStartupCheck();interruptedStartup.DeferStartupRestore(90000);
            Assert(interruptedStartup.ResumeStartupAfterFault(151000)==151000&&!interruptedStartup.StartupRestorePending&&!interruptedStartup.StartupChecking,"interrupted startup restoration resumes as read-only check");
            Assert(sequence.Signal(75000,false,false)&&sequence.NextDeadline==75000&&!sequence.FinishProbe(generation,75001),"new timeout starts fresh diagnostics and stale probe cannot advance");
            int secondGeneration=sequence.Generation;
            Assert(sequence.FinishProbe(secondGeneration,75001,true)&&sequence.FinalWait&&sequence.NextDeadline==135001,"an eligible mismatch still starts a fresh minute");
            Assert(!sequence.Signal(76000,false,false)&&sequence.NextDeadline==136000,"new hint extends an actual recovery countdown");
            Assert(sequence.Signal(91000,true,true)&&sequence.Attributed&&sequence.NextDeadline==91000&&!sequence.FinishProbe(secondGeneration,91001),"new System TDR restarts and stale probe cannot advance");
            int newGeneration=sequence.Generation;sequence.Clear();Assert(!sequence.Active&&!sequence.FinishProbe(newGeneration,91002),"pause cancels fault sequence");
            var lastMismatch=new FaultSequence();lastMismatch.Signal(0,false,false);
            int lastGeneration=lastMismatch.Generation;
            for(int i=0;i<FaultSequence.ProbeCount-1;i++)Assert(lastMismatch.FinishProbe(lastGeneration,i*15000L,false)&&lastMismatch.Active&&!lastMismatch.FinalWait,"no write or restore wait during first four clean probes");
            Assert(lastMismatch.FinishProbe(lastGeneration,60000,true)&&lastMismatch.Active&&lastMismatch.FinalWait&&lastMismatch.NextDeadline==120000,"fifth probe mismatch still begins a fresh 60-second restoration countdown");
            var early=new FaultSequence();
            Assert(early.Signal(1000,false,false),"early reset test starts");
            Assert(early.FinishProbe(early.Generation,1000,false)&&early.NextDeadline==16000&&!early.FinalWait,"first matching probe waits for the next");
            Assert(early.FinishProbe(early.Generation,16000,true)&&early.Completed==2&&early.FinalWait&&early.NextDeadline==76000,"confirmed reset skips remaining checks and starts a fresh minute");
            Assert(!early.FinishProbe(early.Generation,31000,true),"no additional probes during final countdown");
            var guard=new DriverQuietGate();
            Assert(guard.Ready("old","old",false,0),"healthy unchanged driver does not wait");
            Assert(!guard.Ready("old","old",true,5000),"Radeon installation or AMD setup blocks write");
            Assert(!guard.Ready("old","old",false,20000)&&!guard.Ready("old","old",false,79999),"installation exit requires full quiet minute");
            Assert(guard.Ready("old","old",false,80000),"unchanged driver resumes automatically");
            Assert(!guard.Ready("new","old",false,90000)&&!guard.Ready("new","old",false,149999),"new version enters quiet period, not permanent pause");
            Assert(guard.Ready("new","old",false,150000)&&guard.Ready("new","old",false,150001),"stable new version accepted before config rebind");
            Assert(!guard.Ready("new","old",true,151000)&&!guard.Ready("new","old",false,166000),"new installer activity restarts quiet period");
            Assert(!guard.Ready("another","old",false,200000)&&!guard.Ready("another","old",false,259999)&&guard.Ready("another","old",false,260000),"version change restarts quiet interval");
            Assert(DriverGuard.InstallerName("AMDSoftwareInstaller",null)&&DriverGuard.InstallerName("setup",@"C:\AMD\package\setup.exe")&&!DriverGuard.InstallerName("RadeonSoftware",null)&&!DriverGuard.InstallerName("setup",@"C:\Other\setup.exe"),"installer hints exclude ordinary Adrenalin and unrelated setup processes");
            Assert(DriverGuard.InstallerName("AMDInstallManager",null)&&DriverGuard.InstallerName("InstallManagerApp",@"C:\Program Files\AMD\CIM\Bin64\InstallManagerApp.exe"),"AMD install manager is recognized");
            Assert(!DriverGuard.InstallerName("InstallManagerApp",@"C:\Other\InstallManagerApp.exe")&&!DriverGuard.InstallerName("InstallManagerApp",null)&&!DriverGuard.InstallerName("setup",@"C:\NVIDIA\setup.exe")&&!DriverGuard.InstallerName("setup",@"C:\Intel\setup.exe")&&!DriverGuard.InstallerName("msiexec",null),"generic, Intel, NVIDIA and Windows installer processes do not enter hold");
            Assert(DriverGuard.DeviceStatusReason(8,0)==null&&DriverGuard.DeviceStatusReason(8,null)==null,"started Radeon with completed or absent optional install property is ready");
            Assert(DriverGuard.DeviceStatusReason(0,0)!=null&&DriverGuard.DeviceStatusReason(0x408,0)!=null&&DriverGuard.DeviceStatusReason(0x40008,0)!=null,"only the selected GPU stopping, problem or removal blocks");
            Assert(DriverGuard.DeviceStatusReason(8,1)!=null&&DriverGuard.DeviceStatusReason(8,2)!=null&&DriverGuard.DeviceStatusReason(8,3)!=null,"Radeon-local reinstall, failed and incomplete install block");
            var unrelatedInstall=new DriverQuietGate();
            Assert(unrelatedInstall.Ready("same","same",DriverGuard.InstallerName("setup",@"C:\Intel\setup.exe")||DriverGuard.DeviceStatusReason(8,0)!=null,0),"unrelated installation and healthy Radeon do not start quiet hold");
            var retryStartup=new SessionSchedule();retryStartup.BeginStartup(0);retryStartup.BeginStartupCheck();retryStartup.RequeueStartup(100000);
            Assert(!retryStartup.StartupComplete&&!retryStartup.StartupChecking&&retryStartup.StartupDeadline==100000&&retryStartup.BeginStartupCheck(),"driver hold safely requeues in-progress startup");
            // Pure hybrid-monitor tests, no GPU access or writes.
            Assert(PollRules.IntervalMs==600000&&PollRules.RecoveryDelayMs==60000,"ten-minute poll and one-minute recheck");
            Assert(PollRules.CanPoll(true,true,true,false,false,false),"armed idle poll permitted");
            Assert(!PollRules.CanPoll(false,true,true,false,false,false)&&!PollRules.CanPoll(true,true,true,true,false,false)&&!PollRules.CanPoll(true,true,true,false,true,false)&&!PollRules.CanPoll(true,false,true,false,false,false)&&!PollRules.CanPoll(true,true,false,false,false,false)&&!PollRules.CanPoll(true,true,true,false,false,true),"poll suppressed while paused, pending, busy, unverified, unavailable or closing");
            var identical=new Dictionary<string,string>(v);identical["power"]="+15";
            Assert(PollRules.Observe(v,identical,null).Kind==PollKind.Matches,"numeric formatting differences do not trigger restoration");
            var stock=new Dictionary<string,string>(v);stock["power"]="0";stock["memtiming"]="default";stock["core"]="3000";
            var likely=PollRules.Observe(v,stock,null);
            Assert(likely.Kind==PollKind.LikelyReset&&PollRules.CanRestore(likely,likely.Signature),"both stock markers and numeric drift produce a repeatable reset candidate");
            Assert(PollRules.WantsRestore(new Settings(),likely)&&!PollRules.WantsRestore(new Settings(),PollRules.Observe(v,identical,null)),"final fault read allows normal mismatch and rejects matching values regardless of attribution");
            var unrelated=new Dictionary<string,string>(v);unrelated["volt"]="1100";
            Assert(PollRules.WantsRestore(new Settings(),PollRules.Observe(v,unrelated,null)),"normal mode final fault read accepts a valid single-setting difference without a stock pattern");

            var exact=PollRules.CaptureStock(v,stock);var learned=PollRules.Observe(v,stock,exact);
            // Regression from the reported RX 7900 XTX timeout: the learned
            // default max clock was 2965 MHz, but a later reset read 2970 MHz.
            // Normal mode must not require the exact learned stock signature.
            var earlierDefault=new Dictionary<string,string>(v);
            earlierDefault["coremin"]="500";earlierDefault["core"]="2965";earlierDefault["volt"]="1150";earlierDefault["vram"]="2500";earlierDefault["power"]="0";earlierDefault["memtiming"]="default";
            var laterDefault=new Dictionary<string,string>(earlierDefault);laterDefault["core"]="2970";
            string learnedDefault=PollRules.CaptureStock(v,earlierDefault);
            var timeoutNormal=new Settings{AdvancedEnabled=false,TweakMode=false,StockSignature=learnedDefault,DriverVersion="same-driver"};
            var finalFaultRead=PollRules.ObserveDriver(v,laterDefault,timeoutNormal,"same-driver");
            Assert(finalFaultRead.Kind==PollKind.OtherChange&&!finalFaultRead.CanRecover&&PollRules.WantsRestore(timeoutNormal,finalFaultRead),"unattributed final fault read restores a mismatch in normal mode despite changed stock clock");
            timeoutNormal.AdvancedEnabled=true;
            Assert(PollRules.WantsRestore(timeoutNormal,finalFaultRead),"advanced settings alone do not change normal mode recovery");
            timeoutNormal.TweakMode=true;
            Assert(!PollRules.WantsRestore(timeoutNormal,finalFaultRead)&&PollRules.WantsRestore(timeoutNormal,PollRules.ObserveDriver(v,earlierDefault,timeoutNormal,"same-driver")),"Tweak Mode still requires the exact learned signature");
            // Regression: a first probe at 3005 MHz stock max differs from
            // the learned 2965 MHz default and the imported 3144 MHz custom.
            // Mode-specific eligibility must drive the actual fault timer.
            var probeStock=new Dictionary<string,string>(earlierDefault);probeStock["core"]="3005";
            timeoutNormal.AdvancedEnabled=false;timeoutNormal.TweakMode=false;
            var normalProbe=PollRules.ObserveDriver(v,probeStock,timeoutNormal,"same-driver");
            var firstMismatch=new FaultSequence();
            Assert(firstMismatch.Signal(2000,false,false)&&normalProbe.Kind==PollKind.OtherChange&&!normalProbe.CanRecover,"unattributed first fault read is not an exact stock match");
            Assert(firstMismatch.FinishProbe(firstMismatch.Generation,2001,PollRules.WantsRestore(timeoutNormal,normalProbe))&&firstMismatch.Completed==1&&firstMismatch.FinalWait&&firstMismatch.NextDeadline==62001,"Normal Mode skips checks 2 through 5 at the first valid mismatch");
            Assert(!firstMismatch.FinishProbe(firstMismatch.Generation,17000,true),"no more diagnostic probes after recovery starts");
            var delayedMismatch=new FaultSequence();delayedMismatch.Signal(2000,false,false);
            Assert(delayedMismatch.FinishProbe(delayedMismatch.Generation,2001,PollRules.WantsRestore(timeoutNormal,PollRules.ObserveDriver(v,v,timeoutNormal,"same-driver")))&&!delayedMismatch.FinalWait&&delayedMismatch.NextDeadline==17000,"matching first probe continues to the second");
            Assert(delayedMismatch.FinishProbe(delayedMismatch.Generation,17001,PollRules.WantsRestore(timeoutNormal,normalProbe))&&delayedMismatch.Completed==2&&delayedMismatch.NextDeadline==77001,"first eligible delayed mismatch begins a fresh minute");
            timeoutNormal.AdvancedEnabled=true;
            var advancedNormalProbe=new FaultSequence();advancedNormalProbe.Signal(2000,false,false);
            Assert(advancedNormalProbe.FinishProbe(advancedNormalProbe.Generation,2001,PollRules.WantsRestore(timeoutNormal,normalProbe))&&advancedNormalProbe.FinalWait,"Advanced visibility alone does not change early exit");
            timeoutNormal.TweakMode=true;
            var tweakProbe=new FaultSequence();tweakProbe.Signal(2000,false,false);
            Assert(tweakProbe.FinishProbe(tweakProbe.Generation,2001,PollRules.WantsRestore(timeoutNormal,normalProbe))&&!tweakProbe.FinalWait&&tweakProbe.NextDeadline==17000,"Tweak Mode does not early-exit on nondefault tuning");
            Assert(tweakProbe.FinishProbe(tweakProbe.Generation,17001,PollRules.WantsRestore(timeoutNormal,PollRules.ObserveDriver(v,earlierDefault,timeoutNormal,"same-driver")))&&tweakProbe.FinalWait&&tweakProbe.NextDeadline==77001,"Tweak Mode starts countdown on exact learned defaults");
            var preservedTweaks=new FaultSequence();preservedTweaks.Signal(0,false,false);
            int preservedGeneration=preservedTweaks.Generation;
            for(int i=0;i<FaultSequence.ProbeCount;i++)Assert(preservedTweaks.FinishProbe(preservedGeneration,i*15000L,PollRules.WantsRestore(timeoutNormal,normalProbe)),"valid but nondefault tweak does not request restoration");
            Assert(!preservedTweaks.Active&&!preservedTweaks.FinalWait&&preservedTweaks.NextDeadline==-1,"five nondefault Tweak Mode reads return directly to monitoring");


            Assert(learned.Kind==PollKind.KnownStock&&learned.CanRecover,"captured exact stock recognized");
            var changed=new Dictionary<string,string>(stock);changed["volt"]="1100";
            Assert(PollRules.Observe(v,changed,exact).Kind==PollKind.OtherChange&&!PollRules.CanRestore(PollRules.Observe(v,changed,null),likely.Signature),"changed snapshot or nonmatching learned stock blocks recovery");
            var tweak=new Dictionary<string,string>(v);tweak["volt"]="1100";
            Assert(PollRules.Observe(v,tweak,null).Kind==PollKind.OtherChange,"single manual adjustment not overwritten");
            var twoMarkers=new Dictionary<string,string>(v);twoMarkers["power"]="0";twoMarkers["memtiming"]="default";
            Assert(PollRules.Observe(v,twoMarkers,null).Kind==PollKind.OtherChange,"inexact stock markers with no numeric drift do not initiate restoration");
            var oneMarker=new Dictionary<string,string>(stock);oneMarker["memtiming"]="fast";
            Assert(PollRules.Observe(v,oneMarker,null).Kind==PollKind.OtherChange,"single marker plus clocks remains ambiguous");
            bool stockBlocked=false;try{PollRules.CaptureStock(v,identical);}catch(InvalidOperationException){stockBlocked=true;}Assert(stockBlocked,"cannot capture desired OC as stock");
            var incomplete=new Dictionary<string,string>(stock);incomplete.Remove("core");
            bool incompleteBlocked=false;try{PollRules.Observe(v,incomplete,null);}catch(InvalidOperationException){incompleteBlocked=true;}Assert(incompleteBlocked,"missing poll field prevents restoration");
            var powerOnly=new Dictionary<string,string>{{"power","15"}};var powerStock=new Dictionary<string,string>{{"power","0"}};
            Assert(PollRules.Observe(powerOnly,powerStock,null).Kind==PollKind.OtherChange&&PollRules.Observe(powerOnly,powerStock,PollRules.CaptureStock(powerOnly,powerStock)).Kind==PollKind.KnownStock,"exact baseline supports profiles without both reset markers");
            var normalMode=new Settings();
            Assert(!normalMode.AdvancedEnabled&&!normalMode.TweakMode,"advanced and tweak off by default");
            var manualChange=PollRules.Observe(v,tweak,null);
            Assert(PollRules.WantsRestore(normalMode,manualChange)&&PollRules.CanRestoreForMode(normalMode,manualChange,manualChange.Signature),"normal mode enforces a stable valid profile difference without baseline");
            Assert(!PollRules.WantsRestore(normalMode,PollRules.Observe(v,identical,null)),"normal mode avoids writes when profile matches");
            var tweakMode=new Settings{AdvancedEnabled=true,TweakMode=true,StockSignature=exact,DriverVersion="driver"};
            Assert(PollRules.TweakReady(tweakMode)&&PollRules.WantsRestore(tweakMode,learned)&&PollRules.CanRestoreForMode(tweakMode,learned,exact),"Tweak Mode restores exact learned default");
            Assert(!PollRules.WantsRestore(tweakMode,manualChange)&&!PollRules.WantsRestore(tweakMode,likely)&&!PollRules.WantsRestore(tweakMode,PollRules.ObserveDriver(v,changed,tweakMode,"new")),"Tweak Mode preserves manual tweaks and rejects heuristic matches even after driver change");
            Assert(!PollRules.WantsRestore(tweakMode,PollRules.Observe(v,identical,exact))&&!PollRules.CanRestoreForMode(tweakMode,learned,"different"),"Tweak Mode requires exact repeat signature and mismatch");
            Assert(!PollRules.TweakReady(new Settings{AdvancedEnabled=true,TweakMode=true})&&!PollRules.WantsRestore(new Settings{AdvancedEnabled=true,TweakMode=true},learned),"missing baseline in Tweak Mode fails closed");
            using(var modeStream=new MemoryStream()){
                var serializer=new System.Xml.Serialization.XmlSerializer(typeof(Settings));serializer.Serialize(modeStream,tweakMode);modeStream.Position=0;
                var savedMode=(Settings)serializer.Deserialize(modeStream);
                Assert(savedMode.AdvancedEnabled&&savedMode.TweakMode&&savedMode.StockSignature==exact&&PollRules.TweakReady(savedMode),"advanced mode and exact defaults persist across restart");
            }
            var priorBinding=new Settings{ProfileHash="x",Timing="fast",EngineHash="engine",PnpId="gpu",DriverVersion="driver",StockSignature=exact};
            var updatedBinding=new Settings{ProfileHash="x",Timing="fast",EngineHash="engine",PnpId="gpu",DriverVersion="driver"};
            Assert(PollRules.SameBinding(priorBinding,updatedBinding),"stock baseline retained for unchanged verified profile");
            updatedBinding.DriverVersion="new";Assert(!PollRules.SameBinding(priorBinding,updatedBinding),"stock baseline not reused across driver change");
            Assert(PollRules.ObserveDriver(v,stock,priorBinding,"new").Kind==PollKind.KnownStock,"unchanged exact default remains recognized after update");
            Assert(PollRules.ObserveDriver(v,changed,priorBinding,"new").Kind==PollKind.LikelyReset,"new driver can change stock clocks if independent reset indicators agree");
            Assert(PollRules.ObserveDriver(v,changed,priorBinding,"driver").Kind==PollKind.OtherChange,"same-driver stock mismatch remains blocked");
            Assert(PollRules.ObserveDriver(v,tweak,priorBinding,"new").Kind==PollKind.OtherChange,"driver version alone cannot authorize ambiguous tuning overwrite");
            using(var stockStream=new MemoryStream()){
                var ser=new System.Xml.Serialization.XmlSerializer(typeof(Settings));ser.Serialize(stockStream,priorBinding);stockStream.Position=0;
                Assert(((Settings)ser.Deserialize(stockStream)).StockSignature==exact,"learned stock settings survive power cycle");
            }
            Assert(p.KnownTiming=="fast"&&p.ResolveTiming(new Dictionary<string,string>{{"memtiming","fast"}})=="fast","known 7900 XTX timing decoded automatically");
            Reject(()=>p.ResolveTiming(new Dictionary<string,string>{{"memtiming","default"}}),"known fast timing mismatch blocked");
            var unfamiliar=Parse(Xml.Replace("RevID='C8'","RevID='C9'"));
            // Regression: stock capture deliberately invalidates live custom
            // readback; it must not invalidate the learned default baseline.
            var baselineConfig=Settings.Imported("stock-regression.xml",Encoding.UTF8.GetBytes(Xml),123);
            baselineConfig.AdvancedEnabled=true;baselineConfig.StockSignature=exact;baselineConfig.Timing="fast";
            baselineConfig.PnpId="gpu";baselineConfig.GpuName="RX 7900 XTX";baselineConfig.DriverVersion="driver";baselineConfig.EngineHash="engine";
            Assert(baselineConfig.NeedsVerification&&ManualProfileRules.CanEnableTweak(baselineConfig),"learned defaults permit Tweak Mode before reapplying OC");
            baselineConfig.AdvancedEnabled=false;baselineConfig.TweakMode=false;
            Assert(!ManualProfileRules.CanEnableTweak(baselineConfig)&&baselineConfig.StockSignature==exact,"hiding advanced options preserves learned defaults");
            using(var toggleStream=new MemoryStream()){
                var toggleSerializer=new System.Xml.Serialization.XmlSerializer(typeof(Settings));
                toggleSerializer.Serialize(toggleStream,baselineConfig);toggleStream.Position=0;baselineConfig=(Settings)toggleSerializer.Deserialize(toggleStream);
            }
            baselineConfig.AdvancedEnabled=true;
            Assert(ManualProfileRules.CanEnableTweak(baselineConfig)&&baselineConfig.NeedsVerification,"re-enable advanced after restart without relearning");
            baselineConfig.TweakMode=true;
            var manualAdapter=new Adapter{Pnp="gpu",Name="RX 7900 XTX",Driver="driver"};
            var appliedBinding=ManualProfileRules.Bind(baselineConfig,manualAdapter,"engine","fast");
            // Read-only diagnostic evaluations must not rebuild an established
            // configuration or accidentally clear a prior automatic attempt.
            var diagnosticConfig=ManualProfileRules.Bind(baselineConfig,manualAdapter,"engine","fast");
            diagnosticConfig.NeedsVerification=false;diagnosticConfig.ArmExplicitly();diagnosticConfig.LastAttemptUtcTicks=321;
            var diagnosticMatch=VerificationReadback.Evaluate(p,diagnosticConfig,manualAdapter,"engine",v,true);
            Assert(diagnosticMatch.Matches&&diagnosticMatch.InitialBinding==null&&diagnosticConfig.Armed&&diagnosticConfig.TweakMode&&diagnosticConfig.AdvancedEnabled&&diagnosticConfig.StockSignature==exact&&diagnosticConfig.LastAttemptUtcTicks==321,"matching diagnostic leaves established settings and crash-loop marker unchanged");
            var diagnosticMismatch=VerificationReadback.Evaluate(p,diagnosticConfig,manualAdapter,"engine",stock,true);
            Assert(!diagnosticMismatch.Matches&&diagnosticMismatch.InitialBinding==null&&diagnosticConfig.Armed&&!diagnosticConfig.NeedsVerification&&diagnosticConfig.StockSignature==exact,"Tweak Mode mismatch is diagnostic only");
            diagnosticConfig.TweakMode=false;
            Assert(!VerificationReadback.Evaluate(p,diagnosticConfig,manualAdapter,"engine",stock,true).Matches&&diagnosticConfig.Armed&&!diagnosticConfig.NeedsVerification&&diagnosticConfig.LastAttemptUtcTicks==321,"normal mode mismatch is diagnostic only");
            diagnosticConfig.Armed=false;
            Assert(VerificationReadback.Evaluate(p,diagnosticConfig,manualAdapter,"engine",v,true).Matches&&!diagnosticConfig.Armed,"successful diagnostic cannot arm a paused profile");
            bool badEngine=false;try{VerificationReadback.Evaluate(p,diagnosticConfig,manualAdapter,"wrong",v,true);}catch(InvalidOperationException){badEngine=true;}
            bool badGpu=false;try{VerificationReadback.Evaluate(p,diagnosticConfig,new Adapter{Pnp="wrong",Name="RX 7900 XTX",Driver="driver"},"engine",v,true);}catch(InvalidOperationException){badGpu=true;}
            Assert(badEngine&&badGpu,"diagnostic rejects changed GPU or engine identity");
            var initialCheck=VerificationReadback.Evaluate(p,baselineConfig,manualAdapter,"engine",v,false);
            Assert(initialCheck.Matches&&initialCheck.InitialBinding!=null&&!initialCheck.InitialBinding.Armed&&!initialCheck.InitialBinding.NeedsVerification&&initialCheck.InitialBinding.StockSignature==exact,"first successful verification produces a persistent unarmed binding retaining compatible stock defaults");
            Assert(!VerificationReadback.Evaluate(p,baselineConfig,manualAdapter,"engine",stock,false).Matches&&VerificationReadback.Evaluate(p,baselineConfig,manualAdapter,"engine",stock,false).InitialBinding==null&&baselineConfig.NeedsVerification,"unverified mismatch cannot establish a binding");
            Assert(appliedBinding.StockSignature==exact&&appliedBinding.AdvancedEnabled&&appliedBinding.TweakMode&&!appliedBinding.Armed&&appliedBinding.LastAttemptUtcTicks==123&&appliedBinding.ProfileHash==baselineConfig.ProfileHash,"manual apply preserves exact stock, modes, XML and cooldown; never arms");
            // Simulate a successful manual readback immediately following an
            // automatic attempt. Explicit user arming must not depend on the
            // recurring poll timer or the previous automatic attempt's guard.
            var armNow=DateTime.UtcNow;
            appliedBinding.LastAttemptUtcTicks=armNow.AddSeconds(-5).Ticks;
            Assert(Faults.Cooldown(appliedBinding.LastAttemptUtcTicks,armNow),"prior automatic attempt still has repeat-write guard");
            appliedBinding.NeedsVerification=false;
            appliedBinding.ArmExplicitly();
            Assert(appliedBinding.Armed&&!Faults.Cooldown(appliedBinding.LastAttemptUtcTicks,armNow)&&appliedBinding.LastAttemptUtcTicks==0,"explicit arm immediately after verified manual apply opens a new automatic session");
            Assert(appliedBinding.StockSignature==exact&&appliedBinding.TweakMode&&appliedBinding.ProfileHash==baselineConfig.ProfileHash&&PollRules.IntervalMs==600000,"arming preserves tuning, learned defaults, and ten-minute independent poll");
            appliedBinding.LastAttemptUtcTicks=armNow.Ticks;
            Assert(Faults.Cooldown(appliedBinding.LastAttemptUtcTicks,armNow.AddSeconds(60)),"unattended repeat automatic writes remain protected");
            var needsVerify=new Settings{NeedsVerification=true,LastAttemptUtcTicks=armNow.Ticks};
            bool blockedArm=false;try{needsVerify.ArmExplicitly();}catch(InvalidOperationException){blockedArm=true;}
            Assert(blockedArm&&!needsVerify.Armed&&needsVerify.LastAttemptUtcTicks==armNow.Ticks,"explicit arm cannot bypass verification");
            var resetConfig=Settings.ResetDefaults();
            using(var resetStream=new MemoryStream()){
                var resetSerializer=new System.Xml.Serialization.XmlSerializer(typeof(Settings));resetSerializer.Serialize(resetStream,resetConfig);resetStream.Position=0;
                resetConfig=(Settings)resetSerializer.Deserialize(resetStream);
            }
            Assert(!resetConfig.Armed&&!resetConfig.InFlight&&!resetConfig.AdvancedEnabled&&!resetConfig.TweakMode&&resetConfig.LastAttemptUtcTicks==0&&resetConfig.ProfileBase64==null&&resetConfig.ProfileHash==null&&resetConfig.StockSignature==null&&resetConfig.Timing==null&&resetConfig.EngineHash==null&&resetConfig.PnpId==null&&resetConfig.DriverVersion==null,"reset config round trips empty and disarmed");
            Assert(appliedBinding.ProfileBase64!=null&&appliedBinding.StockSignature==exact,"reset creates independent blank configuration without mutating prior data");
            manualAdapter.Pnp="otherGPU";
            Assert(ManualProfileRules.Bind(baselineConfig,manualAdapter,"engine","fast").StockSignature==null,"baseline does not transfer to a different GPU");
            Assert(ManualProfileRules.CanDetermineTiming(p,saved)&&ManualProfileRules.Timing(p,saved)=="fast","known XML can be explicitly applied before first verification");
            Assert(!ManualProfileRules.CanDetermineTiming(unfamiliar,new Settings()),"unknown unverified timing cannot be manually applied");
            Reject(()=>ManualProfileRules.Timing(unfamiliar,new Settings()),"manual action never guesses undocumented timing");
            var verifiedUnknown=Settings.Imported("unknown.xml",Encoding.UTF8.GetBytes(Xml.Replace("RevID='C8'","RevID='C9'")),0);
            verifiedUnknown.PnpId="gpu";verifiedUnknown.GpuName="RX 7900 XTX";verifiedUnknown.DriverVersion="driver";verifiedUnknown.EngineHash="engine";verifiedUnknown.Timing="default";
            Assert(ManualProfileRules.CanDetermineTiming(unfamiliar,verifiedUnknown)&&ManualProfileRules.Timing(unfamiliar,verifiedUnknown)=="default","previously resolved unfamiliar timing remains available after stock capture");

            Assert(unfamiliar.KnownTiming==null&&unfamiliar.ResolveTiming(new Dictionary<string,string>{{"memtiming","default"}})=="default","unfamiliar XML code read from verified active card");
            Reject(()=>unfamiliar.ResolveTiming(new Dictionary<string,string>()),"missing timing readback blocked");
            Reject(()=>unfamiliar.ResolveTiming(new Dictionary<string,string>{{"memtiming","fast2"}}),"unsupported timing blocked");
            foreach(int width in new[]{260,370,480,900,1400})foreach(int height in new[]{38,54,62,92,140})foreach(int fontHeight in new[]{13,18,26}){
                var r=SettingRow.ActionBounds(width,height,fontHeight);Assert(r.X>=0&&r.Y>=0&&r.Width>0&&r.Height>0&&r.Right<=width&&r.Bottom<=height,"row action bounds");
            }
            // Execute the actual WinForms row layout without showing a window.
            using(var row=new SettingRow("Example setting","A description that must not obscure the action",new ActionButton{Text="Verify profile"},System.Drawing.Color.FromArgb(34,34,37),System.Drawing.Color.White,System.Drawing.Color.Gray)){
                row.Dock=System.Windows.Forms.DockStyle.None;
                foreach(var size in new[]{new System.Drawing.Size(330,54),new System.Drawing.Size(920,62),new System.Drawing.Size(480,90)}){
                    row.Size=size;row.PerformLayout();
                    foreach(System.Windows.Forms.Control child in row.Controls)Assert(child.Bounds.X>=0&&child.Bounds.Y>=0&&child.Bounds.Right<=row.ClientSize.Width&&child.Bounds.Bottom<=row.ClientSize.Height,"WinForms row child contained after resizing");
                }
            }
            var inbox=new FaultInbox();for(int i=0;i<1000;i++)inbox.Add("event "+i);Assert(inbox.Count==FaultInbox.Capacity&&inbox.TakeOverflow(),"fault queue bounded on overflow");string queued;int count=0;while(inbox.Take(out queued))count++;Assert(count==FaultInbox.Capacity&&!inbox.Pending,"fault queue drained");
            Assert(Util.BoundedMessage(new string('x',20000)).Length<=Util.MaxLogMessage+32,"bounded log message");
            Reject(()=>p.Desired("default"),"wrong fast timing rejected");Reject(()=>Parse(Xml.Replace("ID='22' Enabled='False'","ID='22' Enabled='True'")),"manual fan profile blocked");Reject(()=>Parse(Xml.Replace("3144","1000")),"invalid min/max blocked");Reject(()=>Parse(Xml.Replace("<GPU DevID='744C' RevID='C8'>","<GPU DevID='744C' RevID='C8'><FEATURE ID='3' Enabled='True'/>")),"duplicate feature blocked");Reject(()=>Parse("<!DOCTYPE SYSTEM [<!ENTITY e SYSTEM 'file:///C:/Windows/win.ini'>]>"+Xml),"DTD prohibited");
            var current=Backend.ParseKV("core=3144\r\ncoremin=1111\r\nvolt=1095\r\nvram=2710\r\nmemtiming=fast\r\npower=+15\r\n");Assert(Backend.Differences(v,current).Count==0,"exact readback");current["volt"]="1100";Assert(Backend.Differences(v,current).Count==1,"mismatch detected");current.Remove("core");bool missing=false;try{Backend.Differences(v,current);}catch(InvalidOperationException){missing=true;}Assert(missing,"missing readback blocks change");
            Assert(Faults.Match("System","Display",4101,"<Event><EventData><Data>amdwddmg</Data></EventData></Event>"),"AMD TDR matched");Assert(Faults.Match("System","Display",4101,"<Event><EventData><Data>amdkmdag</Data></EventData></Event>"),"AMD kernel driver matched");Assert(Faults.Match("System","Display",4101,"<Event><EventData><Data>amduw23g</Data></EventData></Event>"),"AMD newer driver identifier matched");Assert(!Faults.Match("System","Display",4101,"<Data>nvlddmkm</Data>"),"NVIDIA excluded");Assert(Faults.IsTimeout("System","Display",4101,"<Event/>")&&!Faults.Match("System","Display",4101,"<Event/>"),"unattributed timeout diagnostic only");Assert(!Faults.Match("System","Disk",4101,"amdwddmg"),"unrelated provider excluded");var wer="<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><EventData><Data Name='EventName'>LiveKernelEvent</Data><Data Name='P1'>141</Data><Data Name='Bucket'>LKD_0x141_IMAGE_amdkmdag.sys</Data></EventData></Event>";Assert(!Faults.Match("Application","Windows Error Reporting",1001,wer.Replace("amdkmdag","nvlddmkm")),"unattributed WER excluded");Assert(Faults.Match("Application","Windows Error Reporting",1001,wer),"AMD WER matched");Assert(!Faults.Match("Application","Windows Error Reporting",1001,wer.Replace(">141<",">193<")),"unrelated WER excluded");var now=DateTime.UtcNow;Assert(Faults.Cooldown(now.AddMinutes(-9).Ticks,now)&&!Faults.Cooldown(now.AddMinutes(-10).Ticks,now)&&!Faults.Cooldown(0,now),"cooldown boundaries");Assert(Util.Quote("abc d")=="\"abc d\""&&Util.Quote("abc")=="abc","Windows argument quoting");
        }
    }
}
