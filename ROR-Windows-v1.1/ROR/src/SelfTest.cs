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
        public static void Run(){AppBrand.AssertExecutableIcon();TestTrayCycle();Assert(Dashboard.ClockText(90000)=="01:30"&&Dashboard.ClockText(60000)=="01:00"&&Dashboard.ClockText(1)=="00:01"&&Dashboard.ClockText(-1)=="00:00","visual countdown formatting");foreach(int size in new[]{16,32,48}){using(var icon=AppBrand.LoadIcon(size)){Assert(icon.Width==size&&icon.Height==size,"ROR embedded icon size "+size);}}var p=Parse(Xml);var v=p.Desired("fast");Assert(v.Count==6&&v["coremin"]=="1111"&&v["core"]=="3144"&&v["volt"]=="1095"&&v["vram"]=="2710"&&v["power"]=="15"&&v["memtiming"]=="fast","decode user's schema and ignore CPU/fan");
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
                Assert(guide.GuideText.Contains("First-time setup")&&guide.GuideText.Contains("Startup check — 01:30")&&guide.GuideText.Contains("Learn stock settings")&&guide.GuideText.Contains("End Program")&&guide.GuideText.Contains("Troubleshooting and updates"),"embedded guide populated");
            }
            // The real monotonic session schedule drives both displayed time
            // and actual polling. Exercise startup gate, pause, completion,
            // unchanged poll deadline, and recurring five-minute periods.
            var schedule=new SessionSchedule();
            Assert(!schedule.StartupComplete&&!schedule.CanPoll(true,true,true,false,false,false),"poll gated before startup");
            Assert(schedule.BeginStartup(1234)&&schedule.StartupDeadline==91234,"startup begins at arm/launch");
            Assert(!schedule.BeginStartup(9999)&&SessionSchedule.Remaining(schedule.StartupDeadline,31234)==60000,"startup deadline does not restart on refresh");
            Assert(schedule.BeginStartupCheck()&&schedule.StartupChecking&&!schedule.StartupComplete,"startup is checking, not complete");
            Assert(!schedule.CanPoll(true,true,true,false,false,false),"checking blocks poll");
            schedule.FinishStartup(false);Assert(!schedule.StartupComplete&&schedule.BeginStartup(91234),"failed check may restart");
            Assert(schedule.BeginStartupCheck(),"retry startup");schedule.FinishStartup(true);
            Assert(schedule.StartupComplete&&!schedule.StartupChecking&&!schedule.BeginStartup(400000)&&schedule.CanPoll(true,true,true,false,false,false),"startup complete stays complete for session");
            schedule.StartPoll(400000);Assert(schedule.PollDeadline==700000&&SessionSchedule.Remaining(schedule.PollDeadline,460000)==240000,"five-minute deadline visible");
            schedule.StartPoll(460000);Assert(schedule.PollDeadline==700000,"UI refresh cannot extend poll");
            Assert(!schedule.CanPoll(true,true,true,true,false,false)&&!schedule.CanPoll(false,true,true,false,false,false),"pending or paused stops poll");
            schedule.StopPoll();Assert(schedule.PollDeadline<0&&schedule.StartupComplete,"poll stop preserves startup complete");
            schedule.StartPoll(701234);Assert(schedule.PollDeadline==1001234,"next five-minute cycle after readback");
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
            Assert(sequence.FinalWait&&sequence.NextDeadline==121000&&!sequence.Attributed,"60-second final wait after five probes");
            Assert(!sequence.Signal(75000,false,false)&&sequence.NextDeadline==135000,"new hint extends final wait without replaying probes");
            Assert(sequence.Signal(80000,true,true)&&sequence.Attributed&&sequence.NextDeadline==80000&&!sequence.FinishProbe(generation,80001),"new System TDR restarts and stale probe cannot advance");
            int newGeneration=sequence.Generation;sequence.Clear();Assert(!sequence.Active&&!sequence.FinishProbe(newGeneration,80002),"pause cancels fault sequence");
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
            Assert(PollRules.IntervalMs==300000&&PollRules.RecoveryDelayMs==60000,"five-minute poll and one-minute recheck");
            Assert(PollRules.CanPoll(true,true,true,false,false,false),"armed idle poll permitted");
            Assert(!PollRules.CanPoll(false,true,true,false,false,false)&&!PollRules.CanPoll(true,true,true,true,false,false)&&!PollRules.CanPoll(true,true,true,false,true,false)&&!PollRules.CanPoll(true,false,true,false,false,false)&&!PollRules.CanPoll(true,true,false,false,false,false)&&!PollRules.CanPoll(true,true,true,false,false,true),"poll suppressed while paused, pending, busy, unverified, unavailable or closing");
            var identical=new Dictionary<string,string>(v);identical["power"]="+15";
            Assert(PollRules.Observe(v,identical,null).Kind==PollKind.Matches,"numeric formatting differences do not trigger restoration");
            var stock=new Dictionary<string,string>(v);stock["power"]="0";stock["memtiming"]="default";stock["core"]="3000";
            var likely=PollRules.Observe(v,stock,null);
            Assert(likely.Kind==PollKind.LikelyReset&&PollRules.CanRestore(likely,likely.Signature),"both stock markers and numeric drift produce a repeatable reset candidate");
            Assert(FaultSequence.MayRestore(false,likely)&&!FaultSequence.MayRestore(false,PollRules.Observe(v,identical,null)),"unattributed timeout can restore only on recognized final reset, not matching values");
            var unrelated=new Dictionary<string,string>(v);unrelated["volt"]="1100";
            Assert(!FaultSequence.MayRestore(false,PollRules.Observe(v,unrelated,null))&&FaultSequence.MayRestore(true,PollRules.Observe(v,unrelated,null)),"unknown attribution cannot authorize arbitrary tuning changes");

            var exact=PollRules.CaptureStock(v,stock);var learned=PollRules.Observe(v,stock,exact);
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
