using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("ROR - Radeon Overclock Recovery Utility")]
[assembly: AssemblyProduct("ROR - Radeon Overclock Recovery Utility")]
[assembly: AssemblyDescription("Windows AMD Radeon driver-timeout tuning recovery utility")]
[assembly: AssemblyCompany("ROR")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: AssemblyInformationalVersion("1.1")]

namespace RadeonRecovery {
    internal static class Startup {
        static string Sid { get { return WindowsIdentity.GetCurrent().User.Value; } }
        static string Name { get { return "ROR-"+Sid; } }
        const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName="ROR";
        static string LaunchCommand { get { return Util.Quote(Assembly.GetExecutingAssembly().Location)+" --launch-task"; } }
        static dynamic Root(){dynamic svc=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));svc.Connect();return svc.GetFolder("\\");}
        public static bool Exists(){try{dynamic task=Root().GetTask(Name);using(var key=Registry.CurrentUser.OpenSubKey(RunPath)){return (bool)task.Enabled&&key!=null&&String.Equals(Convert.ToString(key.GetValue(RunName)),LaunchCommand,StringComparison.OrdinalIgnoreCase);}}catch{return false;}}
        public static void Enable(){dynamic svc=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));svc.Connect();dynamic def=svc.NewTask(0);def.RegistrationInfo.Description="Elevated, demand-start ROR (Radeon Overclock Recovery Utility) monitor. Launched by the user's visible Windows Startup Apps entry.";def.Principal.UserId=Sid;def.Principal.LogonType=3;def.Principal.RunLevel=1;def.Settings.Enabled=true;def.Settings.DisallowStartIfOnBatteries=false;def.Settings.StopIfGoingOnBatteries=false;def.Settings.StartWhenAvailable=true;def.Settings.ExecutionTimeLimit="PT0S";def.Settings.MultipleInstances=2;def.Settings.AllowDemandStart=true;dynamic action=def.Actions.Create(0);action.Path=Assembly.GetExecutingAssembly().Location;action.Arguments="--tray";action.WorkingDirectory=Util.Install;svc.GetFolder("\\").RegisterTaskDefinition(Name,def,6,Sid,null,3,null);if(LaunchCommand.Length>260)throw new InvalidOperationException("Startup command exceeds Windows Run-key length limit.");using(var key=Registry.CurrentUser.CreateSubKey(RunPath)){key.SetValue(RunName,LaunchCommand,RegistryValueKind.String);}}
        public static void Launch(){dynamic task=Root().GetTask(Name);task.Run(null);}
        public static void Disable(){using(var key=Registry.CurrentUser.OpenSubKey(RunPath,true)){if(key!=null)key.DeleteValue(RunName,false);}try{Root().DeleteTask(Name,0);}catch{/* Run key is already removed; demand task won't launch by itself. */}}
    }
    internal static class AppBrand {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern uint ExtractIconEx(string file,int index,out IntPtr large,out IntPtr small,uint iconCount);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        public static System.Drawing.Icon LoadIcon(int size) {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("RadeonRecovery.AppIcon.ico")) {
                if(stream==null) throw new InvalidOperationException("ROR icon resource is missing. Reinstall the complete package.");
                using(var icon=new System.Drawing.Icon(stream,size,size)) return (System.Drawing.Icon)icon.Clone();
            }
        }
        public static void SetWindowIcons(IntPtr hwnd,System.Drawing.Icon small,System.Drawing.Icon big) {
            // Explicitly set both WM_SETICON sizes for the window chrome and taskbar.
            SendMessage(hwnd,0x0080,IntPtr.Zero,small.Handle);
            SendMessage(hwnd,0x0080,new IntPtr(1),big.Handle);
        }
        public static void AssertExecutableIcon() {
            IntPtr large=IntPtr.Zero,small=IntPtr.Zero;
            try {
                if(ExtractIconEx(Assembly.GetExecutingAssembly().Location,0,out large,out small,1)==0||large==IntPtr.Zero||small==IntPtr.Zero)
                    throw new InvalidOperationException("Windows could not extract the shell icon from the ROR executable.");
                foreach(IntPtr handle in new[]{large,small}) {
                    using(var icon=System.Drawing.Icon.FromHandle(handle))
                    using(var bitmap=icon.ToBitmap()) {
                        int red=0;
                        for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++){
                            var p=bitmap.GetPixel(x,y);
                            if(p.A>100&&p.R>120&&p.R>p.G*1.8&&p.R>p.B*1.8)red++;
                        }
                        if(red<bitmap.Width*bitmap.Height/12)throw new InvalidOperationException("Windows extracted an unexpected, non-ROR icon.");
                    }
                }
            } finally {
                if(large!=IntPtr.Zero)DestroyIcon(large);
                if(small!=IntPtr.Zero&&small!=large)DestroyIcon(small);
            }
        }
    }
    // A keyboard-accessible native CheckBox with a custom rectangular-track presentation.
    internal sealed class ToggleSwitch : CheckBox {
        readonly string onLabel,offLabel;
        public ToggleSwitch(string onText,string offText,string accessibleName) {
            onLabel=onText;offLabel=offText;
            AutoCheck=false;Appearance=System.Windows.Forms.Appearance.Button;FlatStyle=System.Windows.Forms.FlatStyle.Flat;
            AccessibleName=accessibleName;AccessibleRole=System.Windows.Forms.AccessibleRole.CheckButton;
            Cursor=Cursors.Hand;TabStop=true;Text=accessibleName;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            CheckedChanged+=(s,e)=>Invalidate();EnabledChanged+=(s,e)=>Invalidate();GotFocus+=(s,e)=>Invalidate();LostFocus+=(s,e)=>Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;g.Clear(Parent!=null?Parent.BackColor:Color.FromArgb(34,34,37));g.SmoothingMode=SmoothingMode.AntiAlias;
            float scale=g.DpiX/96F;
            int w=Math.Min((int)Math.Round(48*scale),Width-8),h=Math.Min((int)Math.Round(24*scale),Height-6);
            if(w<8||h<6)return;h=Math.Min(h,w-3);
            int right=Width-4,x=right-w,y=Math.Max(1,(Height-h)/2);
            Color track=Checked?Color.FromArgb(219,0,45):Color.FromArgb(93,93,100);
            if(!Enabled)track=Checked?Color.FromArgb(149,30,52):Color.FromArgb(65,65,71);
            using(var path=new GraphicsPath())using(var brush=new SolidBrush(track)){
                path.AddArc(x,y,h,h,90,180);path.AddArc(x+w-h,y,h,h,270,180);path.CloseFigure();g.FillPath(brush,path);
            }
            float inset=Math.Min(3*scale,h/4F),diameter=h-inset*2;
            using(var knob=new SolidBrush(Enabled?Color.White:Color.FromArgb(176,176,181)))g.FillEllipse(knob,Checked?x+w-inset-diameter:x+inset,y+inset,diameter,diameter);
            Color ink=Enabled?Color.FromArgb(248,248,249):Color.FromArgb(155,155,162);
            TextRenderer.DrawText(g,Checked?onLabel:offLabel,Font,new Rectangle(0,0,Math.Max(0,x-5),Height),ink,TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(Math.Max(0,x-3),Math.Max(0,y-3),w+6,h+6));
        }
    }
    // Owner-drawn native buttons keep enabled/disabled text centered and readable.
    // Existing actions retain the graphite palette; the timer action opts into red.
    internal sealed class ActionButton : Button {
        bool hover,pressed;
        public bool Primary {get;set;}
        public ActionButton(){
            FlatStyle=System.Windows.Forms.FlatStyle.Flat;UseVisualStyleBackColor=false;UseMnemonic=false;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        }
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
        protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
        protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
        protected override void OnPaint(PaintEventArgs e){
            if(Width<2||Height<2)return;
            Color bg=!Enabled?Color.FromArgb(32,32,35):Primary?(pressed?Color.FromArgb(170,0,34):hover?Color.FromArgb(237,16,63):Color.FromArgb(219,0,45)):pressed?Color.FromArgb(59,59,64):hover?Color.FromArgb(48,48,52):Color.FromArgb(36,36,39);
            Color edge=Enabled&&(hover||Focused)?Color.FromArgb(219,0,45):Color.FromArgb(65,65,70);
            e.Graphics.Clear(bg);
            using(var pen=new Pen(edge))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
            TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(4,0,Math.Max(1,Width-8),Height),Enabled?(Primary?Color.White:Color.FromArgb(248,248,249)):Color.FromArgb(159,159,165),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            if(Focused&&ShowFocusCues&&Width>8&&Height>8)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(3,3,Width-6,Height-6));
        }
    }
    // Explicitly bounded row layout. A nested auto-sized table previously assigned
    // buttons and switches a height larger than the enclosing row on some DPI settings.
    internal sealed class SettingRow : Panel {
        readonly Label title,description;
        readonly Control action;
        bool arranging;
        public SettingRow(string heading,string detail,Control control,Color bg,Color ink,Color muted){
            BackColor=bg;Dock=DockStyle.Fill;Margin=new Padding(0,0,0,2);Padding=new Padding(0);DoubleBuffered=true;
            title=new Label{Text=heading,AutoSize=false,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Font=new Font("Segoe UI Semibold",9.5F),ForeColor=ink,Margin=new Padding(0)};
            if(detail!=null)description=new Label{Text=detail,AutoSize=false,TextAlign=ContentAlignment.TopLeft,AutoEllipsis=true,Font=new Font("Segoe UI",8.5F),ForeColor=muted,Margin=new Padding(0)};
            action=control; action.Dock=DockStyle.None;action.Anchor=AnchorStyles.Top|AnchorStyles.Left;action.Margin=new Padding(0);action.AutoSize=false;
            Controls.Add(title);if(description!=null)Controls.Add(description);Controls.Add(action);
        }
        internal static Rectangle ActionBounds(int width,int height,int fontHeight){
            int pad=Math.Max(4,Math.Min(12,fontHeight/2));
            int usable=Math.Max(1,width-2*pad);
            int aw=Math.Max(1,Math.Min(usable,Math.Min(Math.Max(145,(int)(usable*0.42)),Math.Max(210,fontHeight*15))));
            int ah=Math.Max(1,Math.Min(height-2*pad,Math.Max(34,fontHeight+16)));
            return new Rectangle(Math.Max(0,width-pad-aw),Math.Max(0,(height-ah)/2),aw,ah);
        }
        protected override void OnLayout(LayoutEventArgs e){
            base.OnLayout(e);if(arranging||action==null||title==null||ClientSize.Width<1||ClientSize.Height<1)return;
            arranging=true;
            try{
                int w=ClientSize.Width,h=ClientSize.Height,fh=action.Font.Height;
                var bounds=ActionBounds(w,h,fh);action.Bounds=bounds;
                int pad=Math.Max(4,Math.Min(12,fh/2)),textWidth=Math.Max(1,bounds.X-pad*2);
                int y=pad,space=Math.Max(1,h-2*pad);
                if(description==null)title.Bounds=new Rectangle(pad,y,textWidth,space);
                else{
                    int main=Math.Min(space,Math.Max(title.Font.Height+3,space/2));
                    title.Bounds=new Rectangle(pad,y,textWidth,main);
                    description.Bounds=new Rectangle(pad,y+main,textWidth,Math.Max(1,space-main));
                }
            }finally{arranging=false;}
        }
    }
    // The only background inbox is bounded. Overflow is a fail-closed condition.
    internal sealed class FaultInbox {
        internal const int Capacity=64;
        readonly object gate=new object();readonly Queue<string> queue=new Queue<string>();
        bool overflow;
        public void Add(string value){lock(gate){if(queue.Count>=Capacity){overflow=true;return;}queue.Enqueue(Util.BoundedMessage(value));}}
        public bool Take(out string value){lock(gate){if(queue.Count==0){value=null;return false;}value=queue.Dequeue();return true;}}
        public bool TakeOverflow(){lock(gate){bool value=overflow;overflow=false;return value;}}
        public bool Pending {get{lock(gate)return queue.Count>0||overflow;}}
        public int Count {get{lock(gate)return queue.Count;}}
    }
    internal sealed class CountdownTrack : Control {
        double fraction;
        public CountdownTrack(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);AccessibleName="Countdown elapsed progress";AccessibleRole=System.Windows.Forms.AccessibleRole.ProgressBar;}
        public double Fraction {get{return fraction;}set{if(Math.Abs(fraction-value)>0.001){fraction=value;Invalidate();}}}
        protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Color.FromArgb(66,66,71));int w=(int)Math.Round(Width*fraction);if(w>0)using(var fill=new SolidBrush(Color.FromArgb(219,0,45)))g.FillRectangle(fill,0,0,w,Height);}
    }
    internal class RecoveryResult { public string Info; public bool Wrote,Deferred; }
    // Intercept the native minimize command BEFORE WinForms/DefWindowProc
    // enters the minimized state. Never hide a window synchronously inside
    // WM_SIZE/Resize, and never change ShowInTaskbar on an existing window.
    internal class TrayWindow : Form {
        const int WmSysCommand=0x0112, ScMinimize=0xF020, WmSize=0x0005, SizeMinimized=1, SwRestore=9;
        [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool ShowWindow(IntPtr hwnd,int command);
        [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] static extern bool SetForegroundWindow(IntPtr hwnd);
        FormWindowState visibleState=FormWindowState.Normal;
        bool hideQueued,hiding,restoring;int hideTicket;
        internal bool NativeMinimized {get{return IsHandleCreated&&IsIconic(Handle);}}
        void RememberState(){if(!NativeMinimized&&(WindowState==FormWindowState.Normal||WindowState==FormWindowState.Maximized))visibleState=WindowState;}
        void CancelQueuedHide(){hideQueued=false;unchecked{hideTicket++;}}
        void QueueHide(){
            if(hideQueued||hiding||restoring||IsDisposed||Disposing||!IsHandleCreated||!Visible)return;
            RememberState();hideQueued=true;int ticket=unchecked(++hideTicket);
            try{
                BeginInvoke((MethodInvoker)(()=>{
                    if(!hideQueued||ticket!=hideTicket||IsDisposed||Disposing)return;
                    hideQueued=false;HideToNotificationTray();
                }));
            }catch(InvalidOperationException){CancelQueuedHide();}
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==WmSysCommand&&(m.WParam.ToInt64()&0xfff0)==ScMinimize&&!IsDisposed&&!Disposing){
                // The titlebar, system menu and usual shell minimize path must
                // all use the same tray action. Do not call the base handler.
                QueueHide();m.Result=IntPtr.Zero;return;
            }
            base.WndProc(ref m);
            // Some shell actions bypass WM_SYSCOMMAND and go straight to WM_SIZE.
            if(m.Msg==WmSize&&m.WParam.ToInt64()==SizeMinimized)QueueHide();
        }
        protected override void OnResize(EventArgs e){
            base.OnResize(e);
            if(hiding||restoring||IsDisposed||Disposing||!Visible)return;
            // Shell APIs can minimize without sending WM_SYSCOMMAND. Defer
            // this fallback until after the native WM_SIZE has returned.
            if(WindowState==FormWindowState.Minimized)QueueHide();
            else RememberState();
        }
        internal void HideToNotificationTray(){
            CancelQueuedHide();
            if(hiding||restoring||IsDisposed||Disposing)return;
            hiding=true;
            try{RememberState();Hide();}
            finally{hiding=false;}
        }
        internal void RevealFromNotificationTray(){
            // A newer request to reopen wins over an already queued minimize.
            CancelQueuedHide();
            if(restoring||IsDisposed||Disposing)return;
            restoring=true;
            try{
                FormWindowState target=visibleState==FormWindowState.Maximized?FormWindowState.Maximized:FormWindowState.Normal;
                if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
                Show();
                // Unminimize an HWND even if managed WindowState has gone out
                // of sync with the shell. This is the native restore action.
                if(NativeMinimized)ShowWindow(Handle,SwRestore);
                WindowState=target;
                if(NativeMinimized){ShowWindow(Handle,SwRestore);WindowState=target;}
                Activate();BringToFront();if(IsHandleCreated)SetForegroundWindow(Handle);
            }finally{restoring=false;}
        }
    }
    // In-app help is modeless so the user can return to the recovery switch
    // immediately. It contains no network content or automatic actions.
    internal sealed class GuideWindow : Form {
        readonly RichTextBox content=new RichTextBox();
        readonly System.Drawing.Font headingFont=new System.Drawing.Font("Segoe UI Semibold",13F);
        readonly System.Drawing.Font bodyFont=new System.Drawing.Font("Segoe UI",10.5F);
        static readonly Color Background=Color.FromArgb(17,17,19), Surface=Color.FromArgb(29,29,32), Ink=Color.FromArgb(245,245,247), Muted=Color.FromArgb(182,182,188), Red=Color.FromArgb(255,101,126);
        internal GuideWindow(Icon icon){
            Text="ROR — Instructions";Icon=icon;ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;
            MinimumSize=new Size(680,560);Size=new Size(870,760);BackColor=Background;ForeColor=Ink;
            Font=bodyFont;AutoScaleMode=AutoScaleMode.Dpi;
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(18,14,18,12),BackColor=Background};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,59));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
            Controls.Add(layout);
            layout.Controls.Add(new Label{Text="Instructions   ·   ROR 1.1",Font=new Font("Segoe UI Semibold",20F),ForeColor=Ink,TextAlign=ContentAlignment.MiddleLeft,Dock=DockStyle.Fill,Margin=new Padding(0)},0,0);
            content.Dock=DockStyle.Fill;content.BackColor=Surface;content.ForeColor=Ink;content.BorderStyle=BorderStyle.FixedSingle;
            content.ReadOnly=true;content.DetectUrls=false;content.ScrollBars=RichTextBoxScrollBars.Vertical;content.WordWrap=true;content.Font=bodyFont;content.Margin=new Padding(0,0,0,7);layout.Controls.Add(content,0,1);
            var back=new ActionButton{Text="Back to dashboard",Dock=DockStyle.Right,Width=190,Font=new Font("Segoe UI Semibold",10F),Margin=new Padding(0),Cursor=Cursors.Hand};
            back.Click+=(s,e)=>Close();layout.Controls.Add(back,0,2);
            Add("1  First-time setup", @"1. Open AMD Software: Adrenalin Edition. Go to Performance → Tuning → Custom and configure your own daily-use GPU settings.
2. Apply Changes. Test stability in the games and workloads you actually use. Do not arm an unstable or untested overclock.
3. Export the tuning profile to an XML file. Keep those exact settings active in Adrenalin.
4. In ROR, use Open Adrenalin if needed, then Import XML. Review the values and GPU identity shown in the Imported tuning profile panel. ROR saves its own copy immediately; the original file is no longer needed by ROR.
5. Click Verify profile for a read-only comparison. Once verified, checking again never changes arming, countdowns, saved tuning or learned defaults merely because settings match or differ. A genuine identity/readback validation failure pauses recovery; AMD installation activity uses the normal safety hold. With recovery paused, Apply Profile Now writes the saved XML and verifies the result. On a first import with an unfamiliar memory timing code, apply it once in Adrenalin, then verify in ROR; ROR remembers the resolved timing and does not guess.
6. After testing stability, switch Automatic recovery to ARMED (red/right). Start with Windows is enabled automatically when arming. The tray icon keeps ROR running even when the dashboard is hidden.");
            Add("2  Understanding the countdowns", @"Startup check — 01:30. Once per armed ROR session, including a manual launch, the utility waits 90 seconds to allow Windows and the driver to initialize. If launched paused, it waits to start until armed. It then performs a read-only check. If restoration is needed, a separate 60-second countdown begins and the button changes to Restore Now. Check Now never starts a write. At the end of the restore countdown ROR reads the live tuning again, restores only if necessary and verifies the result. When successful, the row changes to Complete for the rest of that session. A failed or canceled startup check is not marked Complete. Re-arming before completion starts a fresh 90-second countdown.
Silent reset check — 10:00. Once startup is Complete, the ten-minute read-only timer counts down visibly. It checks only configured tuning values, not changing live clocks or voltage. If settings match, the timer starts again without a GPU write or routine log entry. After any recovery, the poll restarts at ten minutes. While paused, checking or recovering, polling waits rather than overlapping engine operations. A manual Verify profile diagnostic keeps the existing poll deadline so the timer does not restart.
Driver fault checks. While healthy the row says No fault detected. On a Windows GPU timeout (even if AMD attribution is absent), the row turns red and displays five read-only checks: immediately, +15, +30, +45 and +60 seconds. These are minimum target times; an unavailable driver may delay the checks. The ten-minute poll pauses. If any check finds a validated mismatch in Normal Mode, or exact learned defaults in Tweak Mode, the remaining checks are skipped and the 60-second reset countdown begins immediately. If all five checks finish without a recovery-eligible mismatch, ROR clears the fault and resumes regular monitoring without a restoration countdown or GPU write. If a read is unavailable, ROR logs it and continues normal monitoring rather than assuming a reset. If startup was interrupted, its read-only check resumes first. The final readback before an eligible restore detects further changes. A new confirmed AMD System fault can restart the sequence; duplicate WER reports are grouped. At final readback, Normal Mode restores any validated tuning mismatch, even for an unattributed timeout; Tweak Mode still requires the exact learned default signature. A mismatch eligible for recovery from regular polling uses a single 60-second countdown. The red Check Now / Restore Now button beside the timer advances the current eligible timer to 00:01. Check Now runs the next existing check; Restore Now runs the normal final validation and restore if still needed. It is disabled while paused, working, or in a driver update hold. A newer fault can supersede the manual request. All write safeguards and any required signature comparisons still apply.");
            Add("3  Automatic recovery and safety", @"ARMED means ROR is authorized to restore only the verified XML. PAUSED means no automatic writes, no polling and no pending recovery. Apply Profile Now is a separate explicit one-shot action while paused; you can arm immediately afterward, and does not bypass AMD installation or temperature safeguards. In normal mode, the saved profile is enforced on the next check, so switch left before editing settings. Use Advanced Tweak Mode if you want to keep non-default manual tuning while armed. If an ADLX write has already started, the stop control prevents further automatic writes but cannot interrupt that command.
ROR verifies the GPU identity, driver version, engine and expected values before writing. It does nothing when settings already match. It checks hotspot temperature before a restore and reads back the resulting values after a write. A repeat reset within ten minutes of an automatic write attempt pauses unattended recovery. Deliberately switching recovery back to ARMED starts a new automatic recovery session immediately; no ten-minute wait is required. Manual Apply Profile Now does not impose a cooldown on arming. Missing information, a changed GPU or engine, failed verification or a suspicious tuning change may also pause it. A new driver version alone does not disarm ROR. During recognized AMD installer activity, a Radeon GPU device installation or a Radeon driver transition, ROR stays armed in Update hold and retries every 15 seconds. Unrelated Windows driver/application installs do not trigger this hold if the verified Radeon GPU remains ready. After 60 seconds of stable readiness, it checks the saved profile on the same GPU. If the active settings require restoration under the selected mode, it starts a fresh 60-second recovery countdown. The installer guard is best-effort, not a guarantee; pause ROR manually during AMD driver installation if you want maximum protection. Review the Recovery history before re-arming.
The Windows event monitor is not a universal crash detector. Unattributed timeout events start read-only checks but cannot authorize a write by themselves. The final verified read for a timeout must confirm a mismatch eligible under the active mode, regardless of event attribution. Normal Mode does not require a learned stock pattern; Tweak Mode still requires exact learned defaults. Normal profile enforcement also runs on the independent poll. The independent ten-minute check covers further silent resets.");
            Add("4  Advanced settings and Tweak Mode", @"Normal mode (default) enforces the exact saved XML on startup and after valid readback of any difference at a regular check. No stock capture is required. To allow manual tweaks without replacing them, opt into the advanced controls:
1. Import and verify your tested custom XML. Switch Automatic recovery to PAUSED.
2. Enable advanced settings to reveal Learn default settings and Tweak Mode (Advanced).
3. In Adrenalin, choose Default tuning. Then click Learn stock settings and confirm that Default is active. ROR saves the exact configured values for every field owned by your saved XML. No values are written.
4. Enable Tweak Mode (Advanced) while paused. Your learned defaults remain saved even when Advanced settings is hidden. No custom-profile readback is needed merely to turn this option on.
5. Click Apply Profile Now to restore and verify the saved XML (or reapply in Adrenalin and click Verify profile). After stability testing, arm recovery. ROR preserves any custom differences; only the exact learned default signature can trigger a restore, including on startup, after a timeout and after driver updates. It never substitutes a guessed stock pattern in Tweak Mode.
6. Advanced settings, Tweak Mode, baseline and profile are saved across Windows restarts. If a new profile, GPU, engine or driver changes the defaults, learn them again as needed. Tweak Mode cannot be armed without a valid baseline. If the driver has new defaults that do not match, they are left untouched until you relearn. Switch Tweak Mode off while paused to return to normal enforcement.");
            Add("5  Test recovery", @"To test a silent reset, complete setup, wait for startup to show Complete, and deliberately choose Default in Adrenalin while ROR is armed. Click Check Now or wait for the repeating ten-minute check, then click Restore Now or wait for the 60-second countdown. Look for “Profile restored and verified” in Recovery history. In Tweak Mode, restoration requires the exact learned default values. Do not deliberately destabilize hardware to test recovery; driver-event detection can be tested independently with official Windows diagnostics, where available.");
            Add("6  Dashboard, tray and Windows startup", @"Start with Windows controls launch at your account's sign-in. Windows may delay startup items; ROR's 90-second timer begins when the utility launches and is armed, not when you press the power button.
Hide to tray, minimize, and the X close the dashboard view but leave monitoring active. Double-click the ROR cube in the notification area (look under the up-arrow), or right-click and choose Open ROR dashboard. Reopening does not reset timers. Right-click Stop auto-application to pause without opening the dashboard.
Reset Settings asks for confirmation, then pauses recovery, forgets the saved XML and learned default baseline, resets advanced preferences and disables Start with Windows. The active GPU tuning, original XML and recovery history are left unchanged. End Program stops the process completely. It retains the saved XML, baseline, settings and armed/paused state for the next enabled startup or manual launch. Instructions opens this guide without stopping recovery. Use Back to dashboard to return to the controls.");
            Add("7  Troubleshooting and updates", @"Recovery history records setup, detected events, checks that require action, restoration results and pauses. An ordinary successful poll does not add log lines. The status line shows Windows TDR/WER monitoring, polling and startup state. “No write” during a successful matching check is expected.
If verification fails: make sure your exact exported XML is applied in Adrenalin; confirm every value and memory timing. Driver versions are accepted automatically after the same GPU, saved tuning and installation readiness have been checked. Verify again if the engine/GPU identity changes or incompatible tuning is reported. Some driver failures cannot be detected by Windows events; not every GPU or tuning feature is supported. RX 6000/7000 absolute-value profiles are supported; RX 9000 tuning restoration is not validated in this version. Manual fan curves and CPU tuning are not restored.
To update, End Program, extract the entire new installer and run Install.cmd. Existing saved profiles remain in place. Logs and settings: %LOCALAPPDATA%\RadeonRecovery\. If a problem persists, provide the relevant Recovery history lines. ROR uses event subscriptions and occasional read-only queries; it does not continuously poll the GPU or upload your settings.");
            content.Select(0,0);content.ScrollToCaret();
        }
        internal string GuideText {get{return content.Text;}}
        void Add(string heading,string body){
            content.SelectionStart=content.TextLength;content.SelectionFont=headingFont;content.SelectionColor=Red;content.AppendText(heading+Environment.NewLine);
            content.SelectionStart=content.TextLength;content.SelectionFont=bodyFont;content.SelectionColor=Ink;content.AppendText(body+Environment.NewLine+Environment.NewLine);
        }
        protected override void Dispose(bool disposing){base.Dispose(disposing);if(disposing){headingFont.Dispose();bodyFont.Dispose();}}
    }
    internal sealed class Dashboard : TrayWindow {
        // ROR graphite/red palette, with settings rows rather than a clone of the AMD UI.
        static readonly Color Bg=Color.FromArgb(17,17,19), PanelBg=Color.FromArgb(34,34,37), PanelDark=Color.FromArgb(26,26,29), Edge=Color.FromArgb(63,63,68), Ink=Color.FromArgb(248,248,249), Muted=Color.FromArgb(181,181,187), Accent=Color.FromArgb(219,0,45), AccentText=Color.FromArgb(255,101,126), Warn=Color.FromArgb(255,184,88);
        readonly Label status=new Label(),sub=new Label(),startStatus=new Label(),fileLabel=new Label(),timerValue=new Label(),timerMode=new Label(),profileState=new Label(),timingDisplay=new Label();
        readonly TextBox preview=new TextBox(),history=new TextBox();
        readonly ToggleSwitch arm,startup,advanced,tweak;
        readonly ActionButton timerAction;
        readonly TableLayoutPanel settingsTable; readonly Control baselineRow,tweakRow; readonly int baselineIndex,tweakIndex; readonly CountdownTrack countdown=new CountdownTrack();
        readonly Button import,verify,openAmd,hide,exit,stockCapture,instructions,applyProfile,resetSettings;
        readonly Label startupClock=new Label(),driverClock=new Label(),pollClock=new Label();
        GuideWindow guide;
        readonly NotifyIcon tray=new NotifyIcon(); readonly System.Drawing.Icon appIcon,smallIcon,trayIcon; readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer(),pollTimer=new System.Windows.Forms.Timer(),displayTimer=new System.Windows.Forms.Timer();
        readonly Stopwatch clock=Stopwatch.StartNew();readonly SessionSchedule schedule=new SessionSchedule();readonly FaultSequence fault=new FaultSequence();readonly DriverGuard driverGuard=new DriverGuard();readonly FaultBurstGate faultGate=new FaultBurstGate();readonly FaultInbox events=new FaultInbox();readonly List<EventLogWatcher> watchers=new List<EventLogWatcher>();
        SynchronizationContext ui;RegisteredWaitHandle showWait;int drainPosted;long lastFaultMs=-1;
        bool engineAvailable,werWatcher,polling,probing,faultRestoring,updateWaiting;string updateReason;int pollFailures;string silentSignature;DateTime? lastPollOk;
        Settings cfg=new Settings(); Profile candidate; string candidateName,resolvedTiming; bool verified,busy,allowExit,manualApplying,resetConfirming,verifying;volatile bool closing; long due=-1,countdownDuration=1; long epoch,manualRestoreEpoch=-1,manualRestoreFaultMs=-1; bool startupPending; readonly object writeGate=new object(); volatile bool cancelRequested; bool writeInProgress; bool systemWatcher, startupEnabled; DateTime watchStart=DateTime.UtcNow; string fatalMonitor;

        public Dashboard(bool hidden,EventWaitHandle signal,bool upgrading) {
            engineAvailable=File.Exists(Util.Engine);
            appIcon=AppBrand.LoadIcon(48);smallIcon=AppBrand.LoadIcon(16);trayIcon=AppBrand.LoadIcon(32);
            Icon=appIcon;ShowIcon=true;ShowInTaskbar=true;Text="ROR — Radeon Overclock Recovery Utility";
            MinimumSize=new Size(980,770);Size=new Size(1160,900);
            StartPosition=FormStartPosition.CenterScreen;BackColor=Bg;ForeColor=Ink;
            Font=new Font("Segoe UI",10F);AutoScaleMode=AutoScaleMode.Dpi;
            // Five-row dashboard: header, live recovery controls, settings/profile, history, actions.
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(20,12,20,10),BackColor=Bg};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,140));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,73));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,27));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,58));
            Controls.Add(layout);

            var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0,0,0,12)};
            header.RowStyles.Add(new RowStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,76));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
            var logoPanel=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};
            var logo=new PictureBox{Image=appIcon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Size=new Size(64,64),Location=new Point(0,0),Anchor=AnchorStyles.Top|AnchorStyles.Left,BackColor=Color.Transparent};
            logo.Disposed+=(sender,e)=>{if(logo.Image!=null)logo.Image.Dispose();};logoPanel.Controls.Add(logo);header.Controls.Add(logoPanel,0,0);
            var namePanel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0,0,0,0)};
            namePanel.RowStyles.Add(new RowStyle(SizeType.Absolute,37));namePanel.RowStyles.Add(new RowStyle(SizeType.Absolute,22));namePanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            namePanel.Controls.Add(new Label{Text="ROR",Font=new Font("Segoe UI Semibold",23),ForeColor=Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
            namePanel.Controls.Add(new Label{Text="Radeon Overclock Recovery Utility  ·  1.1",Font=new Font("Segoe UI",10),ForeColor=Muted,Dock=DockStyle.Fill,TextAlign=ContentAlignment.TopLeft},0,1);
            namePanel.Controls.Add(new Label{Text="Don’t let driver crashes slow you down.",Font=new Font("Segoe UI",10,FontStyle.Italic),ForeColor=AccentText,Dock=DockStyle.Fill,TextAlign=ContentAlignment.TopLeft,AutoEllipsis=true,Margin=new Padding(3,0,0,0)},0,2);header.Controls.Add(namePanel,1,0);
            var brand=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0,7,0,0)};
            brand.RowStyles.Add(new RowStyle(SizeType.Absolute,28));brand.RowStyles.Add(new RowStyle(SizeType.Absolute,21));brand.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            brand.Controls.Add(new Label{Text="Built for RDNA",Font=new Font("Segoe UI Semibold",16),TextAlign=ContentAlignment.MiddleRight,Dock=DockStyle.Fill,ForeColor=AccentText},0,0);
            brand.Controls.Add(new Label{Text="With ADLX Engine",Font=new Font("Segoe UI",10),TextAlign=ContentAlignment.MiddleRight,Dock=DockStyle.Fill,ForeColor=Ink},0,1);
            header.Controls.Add(brand,2,0);layout.Controls.Add(header,0,0);

            // Explicit live state and armed switch on the left; prominent timer/progress on the right.
            var live=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,0,0,9)};
            live.RowStyles.Add(new RowStyle(SizeType.Percent,100));live.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));live.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));
            var stateCard=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,BackColor=PanelBg,Padding=new Padding(15,10,15,10),Margin=new Padding(0,0,6,0)};
            stateCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,54));stateCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));
            stateCard.RowStyles.Add(new RowStyle(SizeType.Absolute,43));stateCard.RowStyles.Add(new RowStyle(SizeType.Absolute,29));stateCard.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var stateTitle=new Label{Text="Automatic recovery",ForeColor=Ink,Font=new Font("Segoe UI Semibold",12),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
            stateCard.Controls.Add(stateTitle,0,0);
            arm=new ToggleSwitch("ARMED","PAUSED","Automatic recovery armed or paused"){Dock=DockStyle.Fill,Margin=new Padding(0,0,0,0)};
            arm.Click+=async(s,e)=>await ToggleRecovery();stateCard.Controls.Add(arm,1,0);
            status.Dock=DockStyle.Fill;status.Font=new Font("Segoe UI Semibold",12);status.TextAlign=ContentAlignment.MiddleLeft;status.ForeColor=AccentText;stateCard.SetColumnSpan(status,2);stateCard.Controls.Add(status,0,1);
            sub.Dock=DockStyle.Fill;sub.ForeColor=Muted;sub.Font=new Font("Segoe UI",9);sub.TextAlign=ContentAlignment.TopLeft;sub.AutoEllipsis=true;stateCard.SetColumnSpan(sub,2);stateCard.Controls.Add(sub,0,2);live.Controls.Add(stateCard,0,0);

            var timerCard=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,BackColor=PanelDark,Padding=new Padding(16,10,16,12),Margin=new Padding(6,0,0,0)};
            timerCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));timerCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,134));
            timerCard.RowStyles.Add(new RowStyle(SizeType.Absolute,23));timerCard.RowStyles.Add(new RowStyle(SizeType.Percent,100));timerCard.RowStyles.Add(new RowStyle(SizeType.Absolute,10));
            timerMode.Dock=DockStyle.Fill;timerMode.ForeColor=Muted;timerMode.Font=new Font("Segoe UI Semibold",9);timerMode.TextAlign=ContentAlignment.MiddleLeft;timerCard.Controls.Add(timerMode,0,0);timerCard.SetColumnSpan(timerMode,2);
            timerValue.Dock=DockStyle.Fill;timerValue.Font=new Font("Consolas",32,FontStyle.Bold);timerValue.ForeColor=Ink;timerValue.TextAlign=ContentAlignment.MiddleLeft;timerCard.Controls.Add(timerValue,0,1);
            timerAction=new ActionButton{Primary=true,Text="Check Now",Font=new Font("Segoe UI Semibold",10F),Anchor=AnchorStyles.Left|AnchorStyles.Right,Height=44,Margin=new Padding(4,0,0,0),Enabled=false,Cursor=Cursors.Hand,AccessibleName="Check or restore now"};
            timerAction.Click+=(s,e)=>AdvanceCountdown();timerCard.Controls.Add(timerAction,1,1);
            countdown.Dock=DockStyle.Fill;countdown.Margin=new Padding(0);timerCard.Controls.Add(countdown,0,2);timerCard.SetColumnSpan(countdown,2);live.Controls.Add(timerCard,1,0);layout.Controls.Add(live,0,1);

            var mid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,0,0,8)};
            mid.RowStyles.Add(new RowStyle(SizeType.Percent,100));mid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,51));mid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,49));layout.Controls.Add(mid,0,2);
            var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=new Padding(0,0,6,0),BackColor=Bg};mid.Controls.Add(scroll,0,0);
            var left=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=0,Padding=new Padding(0,0,2,0),BackColor=Bg};left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));scroll.Controls.Add(left);settingsTable=left;
            AddRow(left,Section("Recovery settings"),27);
            startup=new ToggleSwitch("Enabled","Disabled","Start ROR with Windows"){Dock=DockStyle.Fill};startup.Click+=(s,e)=>ToggleStartup();
            AddRow(left,Setting("Start with Windows","Launch into the notification tray",startup),62);
            ConfigureClockLabel(startupClock);ConfigureClockLabel(driverClock);ConfigureClockLabel(pollClock);
            AddRow(left,Setting("Startup check","One-time 90-second initialization check",startupClock),54);
            AddRow(left,Setting("Driver fault checks","0 / 15 / 30 / 45 / 60s; skip on reset",driverClock),54);
            AddRow(left,Setting("Silent reset check","Repeats every 10 minutes after startup",pollClock),54);
            AddRow(left,Section("Profile setup"),32);

            // The workflow is kept distinct from AMD's pages, with clearly named native actions.
            openAmd=Btn("Open Adrenalin");openAmd.Click+=(s,e)=>OpenAdrenalin();
            AddRow(left,Setting("1. Export your XML","Performance → Tuning → Custom; test and export",openAmd),64);
            import=Btn("Import XML");import.Click+=(s,e)=>ImportProfile();
            AddRow(left,Setting("2. Select tuning profile","Choose your saved AMD tuning profile",import),62);
            verify=Btn("Verify profile");verify.Click+=async(s,e)=>{await Verify(true);};
            AddRow(left,Setting("3. Check live settings","Read-only comparison with saved XML",verify),62);
            advanced=new ToggleSwitch("Enabled","Disabled","Enable advanced settings");advanced.Click+=(s,e)=>ToggleAdvanced();
            AddRow(left,Setting("Enable advanced settings","Optional exact default baseline and Tweak Mode",advanced),62);
            stockCapture=Btn("Learn stock settings");stockCapture.Click+=async(s,e)=>{await CaptureStock();};
            baselineIndex=left.RowCount;baselineRow=Setting("Learn default settings","Capture exact stock values while paused",stockCapture);AddRow(left,baselineRow,0);
            tweak=new ToggleSwitch("Enabled","Disabled","Tweak Mode advanced");tweak.Click+=(s,e)=>ToggleTweak();
            tweakIndex=left.RowCount;tweakRow=Setting("Tweak Mode (Advanced)","Keep manual tweaks; recover only learned defaults",tweak);AddRow(left,tweakRow,0);
            baselineRow.Visible=false;tweakRow.Visible=false;

            var right=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Margin=new Padding(6,0,0,0)};
            right.RowStyles.Add(new RowStyle(SizeType.Absolute,27));right.RowStyles.Add(new RowStyle(SizeType.Absolute,32));right.RowStyles.Add(new RowStyle(SizeType.Absolute,27));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.Absolute,58));right.RowStyles.Add(new RowStyle(SizeType.Absolute,75));mid.Controls.Add(right,1,0);
            right.Controls.Add(Section("Imported tuning profile"),0,0);
            fileLabel.Dock=DockStyle.Fill;fileLabel.ForeColor=Ink;fileLabel.BackColor=PanelBg;fileLabel.Padding=new Padding(11,0,6,0);fileLabel.TextAlign=ContentAlignment.MiddleLeft;fileLabel.AutoEllipsis=true;fileLabel.Margin=new Padding(0,0,0,1);right.Controls.Add(fileLabel,0,1);
            profileState.Dock=DockStyle.Fill;profileState.ForeColor=Muted;profileState.Font=new Font("Segoe UI",9);profileState.TextAlign=ContentAlignment.MiddleLeft;profileState.BackColor=PanelDark;profileState.Padding=new Padding(11,0,0,0);profileState.Margin=new Padding(0,0,0,1);right.Controls.Add(profileState,0,2);
            preview.Dock=DockStyle.Fill;preview.Multiline=true;preview.ReadOnly=true;preview.ScrollBars=ScrollBars.Vertical;preview.BackColor=PanelDark;preview.ForeColor=Ink;preview.BorderStyle=BorderStyle.FixedSingle;preview.Font=new Font("Consolas",10);preview.Margin=new Padding(0,0,0,1);right.Controls.Add(preview,0,3);
            timingDisplay.ForeColor=Ink;timingDisplay.Font=new Font("Segoe UI Semibold",10F);timingDisplay.TextAlign=ContentAlignment.MiddleRight;timingDisplay.AutoEllipsis=true;
            right.Controls.Add(Setting("Memory timing","Detected from the XML and live GPU",timingDisplay),0,4);
            applyProfile=Btn("Apply Profile Now");applyProfile.Click+=async(s,e)=>await ApplyProfileNow();
            right.Controls.Add(Setting("Apply saved profile","Write and verify the imported GPU tuning while paused",applyProfile),0,5);

            var logPanel=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,BackColor=Bg,Margin=new Padding(0,0,0,5)};
            logPanel.RowStyles.Add(new RowStyle(SizeType.Absolute,29));logPanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var logsHead=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,0,0,0)};logsHead.RowStyles.Add(new RowStyle(SizeType.Percent,100));logsHead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));logsHead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));
            logsHead.Controls.Add(Section("Recovery history"),0,0);startStatus.ForeColor=Muted;startStatus.Font=new Font("Segoe UI",8.5F);startStatus.AutoEllipsis=true;startStatus.Dock=DockStyle.Fill;startStatus.TextAlign=ContentAlignment.MiddleRight;logsHead.Controls.Add(startStatus,1,0);logPanel.Controls.Add(logsHead,0,0);
            history.Dock=DockStyle.Fill;history.Multiline=true;history.ReadOnly=true;history.ScrollBars=ScrollBars.Vertical;history.BackColor=PanelDark;history.ForeColor=Muted;history.BorderStyle=BorderStyle.FixedSingle;history.Font=new Font("Consolas",9);logPanel.Controls.Add(history,0,1);layout.Controls.Add(logPanel,0,3);
            var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Padding=new Padding(0,5,0,2),Margin=new Padding(0)};
            for(int i=0;i<4;i++)actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25F));actions.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.Controls.Add(actions,0,4);
            instructions=Btn("Instructions");resetSettings=Btn("Reset Settings");hide=Btn("Hide to tray");exit=Btn("End Program");
            actions.Controls.Add(instructions,0,0);actions.Controls.Add(resetSettings,1,0);actions.Controls.Add(hide,2,0);actions.Controls.Add(exit,3,0);
            instructions.Click+=(s,e)=>ShowInstructions();resetSettings.Click+=(s,e)=>ResetSettings();hide.Click+=(s,e)=>HideToTray();exit.Click+=(s,e)=>Quit();
            var tips=new ToolTip();tips.SetToolTip(timerAction,"Shorten the active check or restore countdown to one second. All GPU and update safety checks still run.");tips.SetToolTip(advanced,"Show optional stock baseline and Tweak Mode controls. Pause before changing modes.");tips.SetToolTip(tweak,"Requires a learned default baseline. While enabled, only that exact default pattern is restored.");tips.SetToolTip(arm,"Click to arm a verified, stability-tested profile or pause and cancel its countdown. Right/red: armed; left/gray: paused.");tips.SetToolTip(startup,"Start ROR at your Windows sign-in. Arming enables startup; you can switch startup off afterward. An armed launch starts a 90-second check.");tips.SetToolTip(applyProfile,"Apply the saved XML while paused, verify readback, and then arm immediately if desired.");tips.SetToolTip(resetSettings,"Forget saved tuning, learned defaults and preferences. Does not change current GPU tuning.");tips.SetToolTip(hide,"Hide this window; ROR will stay running in the system tray.");tips.SetToolTip(exit,"End the ROR process and stop monitoring until the next enabled startup or manual launch.");Disposed+=(s,e)=>tips.Dispose();

            tray.Icon=trayIcon;tray.Text="ROR — paused";tray.Visible=true;var menu=new ContextMenuStrip();menu.Items.Add("Open ROR dashboard",null,(s,e)=>RequestOpenDashboard());menu.Items.Add("Stop auto-application",null,(s,e)=>Pause("Auto-application stopped from tray."));menu.Items.Add("End Program",null,(s,e)=>Quit());tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>RequestOpenDashboard();
            FormClosing+=(s,e)=>{if(!allowExit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;HideToTray();}};
            try {
                cfg=Settings.Load();
                if(cfg.ProfileBase64!=null){
                    candidate=cfg.ReadProfile();candidateName=cfg.ProfileName;resolvedTiming=cfg.Timing;
                    verified=!cfg.NeedsVerification;
                    if(verified){try{candidate.Desired(resolvedTiming);if(String.IsNullOrEmpty(cfg.EngineHash)||String.IsNullOrEmpty(cfg.PnpId)||String.IsNullOrEmpty(cfg.DriverVersion))throw new InvalidDataException("Saved verification identity missing.");}
                    catch(Exception ex){verified=false;cfg.Armed=false;cfg.NeedsVerification=true;cfg.PauseReason="Saved profile needs verification: "+ex.Message;cfg.Save();}}
                }
                if(upgrading&&cfg.ProfileBase64!=null){cfg.Armed=false;cfg.NeedsVerification=true;verified=false;cfg.PauseReason="Upgraded to ROR 1.1. Verify your saved profile and switch recovery on again.";cfg.Save();}
            }catch(Exception ex){cfg=new Settings();verified=false;Record("Configuration load blocked: "+ex.Message);}
            startupEnabled=Startup.Exists();
            if(cfg.Armed&&cfg.TweakMode&&!PollRules.TweakReady(cfg)){cfg.Armed=false;cfg.PauseReason="Tweak Mode requires a learned default baseline. Capture defaults before re-arming.";cfg.Save();}
            if(cfg.Armed&&cfg.NeedsVerification){cfg.Armed=false;cfg.PauseReason="Saved profile requires verification before arming.";cfg.Save();}
            if(cfg.Armed&&!startupEnabled){cfg.Armed=false;cfg.PauseReason="Automatic startup is not registered. Switch recovery on to arm ROR again.";cfg.Save();}
            if(cfg.ProfileBase64!=null&&!String.IsNullOrEmpty(cfg.EngineHash)&&(!engineAvailable||!String.Equals(Util.FileHash(Util.Engine),cfg.EngineHash,StringComparison.OrdinalIgnoreCase))){cfg.Armed=false;cfg.NeedsVerification=true;verified=false;cfg.PauseReason="Engine installation changed. Verify the live profile again.";cfg.Save();}
            if(cfg.InFlight){cfg.Armed=false;cfg.NeedsVerification=true;cfg.InFlight=false;cfg.PauseReason="An earlier restore did not finish. Verify settings before re-arming.";verified=false;cfg.Save();}
            RefreshPreview();
            try{history.Text=Util.LogTail();history.SelectionStart=history.TextLength;history.ScrollToCaret();}catch{}
            timer.Interval=1000;timer.Tick+=async(s,e)=>await Tick();
            pollTimer.Interval=PollRules.IntervalMs;pollTimer.Tick+=async(s,e)=>await PollTick();
            displayTimer.Interval=1000;displayTimer.Tick+=(s,e)=>RefreshTimerLabels();
            VisibleChanged+=(s,e)=>{if(!closing){if(!Visible&&guide!=null&&!guide.IsDisposed)guide.Close();RefreshTimerLabels();SyncDisplayTimer();}};
            ui=SynchronizationContext.Current as WindowsFormsSynchronizationContext??new WindowsFormsSynchronizationContext();
            showWait=ThreadPool.RegisterWaitForSingleObject(signal,(state,timedOut)=>{PostUi(()=>BringUp());},null,Timeout.Infinite,false);
            StartWatchers();if(!systemWatcher&&cfg.Armed)Pause("Windows System event subscription could not start.");
            StartSessionCheck();
            RefreshControls();Record("ROR monitor started. New AMD fault events and ten-minute read-only checks while armed; startup check is delayed.");
            if(hidden){Opacity=0;Shown+=(s,e)=>{HideToTray();Opacity=1;};}
        }

        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);ApplyWindowIcons();}
        void ApplyWindowIcons(){if(IsHandleCreated&&appIcon!=null&&smallIcon!=null){AppBrand.SetWindowIcons(Handle,smallIcon,appIcon);}}
        void HideToTray(){
            if(!closing){if(guide!=null&&!guide.IsDisposed)guide.Close();HideToNotificationTray();}
        }
        void ShowInstructions(){
            if(guide==null||guide.IsDisposed){guide=new GuideWindow(appIcon);guide.FormClosed+=(s,e)=>guide=null;guide.Show(this);}
            else{guide.Show();guide.Activate();}
        }
        void AddRow(TableLayoutPanel table,Control c,int height){int index=table.RowCount;table.RowCount=index+1;table.RowStyles.Add(new RowStyle(SizeType.Absolute,height));table.Controls.Add(c,0,index);}
        Label Section(string t){return new Label{Text=t,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI Semibold",11),ForeColor=Ink,Margin=new Padding(0)};}
        void ConfigureClockLabel(Label label){label.Font=new Font("Segoe UI Semibold",11);label.ForeColor=Ink;label.Dock=DockStyle.Fill;label.TextAlign=ContentAlignment.MiddleRight;label.Padding=new Padding(0,0,10,0);label.AutoEllipsis=true;}
        void StartSessionCheck(){
            if(cfg.Armed&&verified&&systemWatcher&&!busy&&schedule.BeginStartup(clock.ElapsedMilliseconds)){
                startupPending=true;ScheduleCountdown(schedule.StartupDeadline);
                Record("Startup check scheduled for 90 seconds. Switch recovery off to cancel.");
            }
        }
        void StopPoll(){if(pollTimer.Enabled)pollTimer.Stop();schedule.StopPoll();}
        void SyncPoll(){
            if(schedule.KeepPollForVerification(verifying,cfg.Armed,verified,systemWatcher,due>=0,closing)){
                if(pollTimer.Enabled)pollTimer.Stop();
                return;
            }
            bool can=schedule.CanPoll(cfg.Armed,verified,systemWatcher,due>=0,busy,closing);
            if(!can){StopPoll();return;}
            if(schedule.PollDeadline<0)schedule.StartPoll(clock.ElapsedMilliseconds);
            if(!pollTimer.Enabled){
                pollTimer.Interval=(int)Math.Max(1,Math.Min(PollRules.IntervalMs,SessionSchedule.Remaining(schedule.PollDeadline,clock.ElapsedMilliseconds)));
                pollTimer.Start();
            }
        }
        void SyncDisplayTimer(){
            if(closing)return;
            // Visual-only timer only runs while the dashboard can actually be seen.
            bool show=Visible&&(due>=0||schedule.PollDeadline>=0);
            if(show&&!displayTimer.Enabled)displayTimer.Start();
            else if(!show&&displayTimer.Enabled)displayTimer.Stop();
        }
        void SetClock(Label label,string value,Color color){if(label.Text!=value)label.Text=value;if(label.ForeColor!=color)label.ForeColor=color;}
        void RefreshTimerLabels(){
            if(closing)return;
            long now=clock.ElapsedMilliseconds;bool pending=due>=0,active=cfg.Armed;
            long left=SessionSchedule.Remaining(due,now),pollLeft=SessionSchedule.Remaining(schedule.PollDeadline,now);
            string startupText=schedule.StartupComplete?"Complete":!active?"Paused":updateWaiting?"Update hold":schedule.StartupRestorePending&&pending&&!fault.Active?"Restore "+ClockText(left):schedule.StartupChecking?"Checking…":schedule.StartupDeadline>=0&&pending?ClockText(left):"Waiting";
            SetClock(startupClock,startupText,schedule.StartupComplete?Color.FromArgb(116,211,158):active?AccentText:Muted);
            string pollText=!active?"Paused":updateWaiting?"Waiting":!schedule.StartupComplete?"After startup":polling?"Checking…":pending||(busy&&!verifying)?"Waiting":schedule.PollDeadline>=0?ClockText(pollLeft):"Waiting";
            SetClock(pollClock,pollText,active&&schedule.PollDeadline>=0?AccentText:Muted);
            bool driverPending=fault.Active||faultRestoring||updateWaiting;
            string driverText=updateWaiting?"Update hold":faultRestoring?"Restoring…":fault.Active?(fault.FinalWait?"Reset "+ClockText(left):"Check "+Math.Min(FaultSequence.ProbeCount,fault.Completed+1)+"/"+FaultSequence.ProbeCount):active?"No fault detected":"Paused";
            SetClock(driverClock,driverText,driverPending?AccentText:Muted);
            bool showPoll=!pending&&(!busy||verifying)&&active&&schedule.PollDeadline>=0;
            timerMode.Text=updateWaiting?"DRIVER UPDATE SAFETY HOLD":faultRestoring?"FAULT RECOVERY — VERIFYING":fault.Active?(fault.FinalWait?"DRIVER RESET COUNTDOWN":(probing?"READING GPU — CHECK ":"FAULT DETECTED — CHECK ")+Math.Min(FaultSequence.ProbeCount,fault.Completed+1)+"/"+FaultSequence.ProbeCount):pending?(startupPending?"STARTUP CHECK":schedule.StartupRestorePending?"STARTUP RESTORE COUNTDOWN":silentSignature!=null?"SILENT RESET":"DRIVER RECOVERY"):showPoll?"NEXT SILENT RESET CHECK":busy?(polling?"READ-ONLY TUNING CHECK":schedule.StartupChecking?"STARTUP VERIFICATION":"CHECKING GPU"):"NO PENDING RECOVERY";
            timerValue.Text=pending?ClockText(left):showPoll?ClockText(pollLeft):busy?"00:00":"--:--";
            timerValue.ForeColor=pending||showPoll||driverPending?AccentText:Ink;
            RefreshTimerAction(now,pending,showPoll);
            countdown.Fraction=pending?Math.Max(0,Math.Min(1,1.0-(double)left/countdownDuration)):showPoll?Math.Max(0,Math.Min(1,1.0-(double)pollLeft/PollRules.IntervalMs)):0;
        }
        Control Setting(string title,string description,Control action){return new SettingRow(title,description,action,PanelBg,Ink,Muted);}
        Button Btn(string t){return new ActionButton{Text=t,Dock=DockStyle.Fill,Font=new Font("Segoe UI Semibold",10F),Margin=new Padding(3),Cursor=Cursors.Hand};}
        void RefreshPreview(){
            fileLabel.Text=candidateName??"No XML selected";
            string mode=verified?resolvedTiming:ManualProfileRules.HasBinding(cfg)?cfg.Timing:null;
            preview.Text=candidate==null?"Import an AMD Adrenalin tuning export.\r\n\r\nROR restores your own verified values.":candidate.Summary(mode);
            timingDisplay.Text=candidate==null||!candidate.HasVram?"Not applicable":mode=="fast"?"Fast Timing":mode=="default"?"Default":candidate.KnownTiming=="fast"?"Fast Timing (XML)":"Read at verification";
        }
        void ScheduleCountdown(long deadline){manualRestoreEpoch=-1;manualRestoreFaultMs=-1;due=deadline;countdownDuration=Math.Max(1,due-clock.ElapsedMilliseconds);if(!timer.Enabled)timer.Start();}
        bool IsRestoreTimer(){return CountdownAdvance.IsRestoreTimer(due,updateWaiting,fault.Active,fault.FinalWait,startupPending,silentSignature!=null);}
        void RefreshTimerAction(long now,bool pending,bool showPoll){
            if(timerAction==null)return;
            string label=IsRestoreTimer()?"Restore Now":"Check Now";
            if(timerAction.Text!=label)timerAction.Text=label;
            long deadline=pending?due:showPoll?schedule.PollDeadline:-1;
            timerAction.Enabled=CountdownAdvance.Available(cfg.Armed,verified,systemWatcher,busy,updateWaiting,deadline,now);
        }
        void AdvanceCountdown(){
            if(closing)return;
            // A queued/new fault owns its own timing. Never advance stale UI.
            if(events.Pending){DrainEvents();return;}
            long now=clock.ElapsedMilliseconds,deadline=due>=0?due:schedule.PollDeadline;
            if(!CountdownAdvance.Available(cfg.Armed,verified,systemWatcher,busy,updateWaiting,deadline,now))return;
            bool restore=IsRestoreTimer();
            if(due<0){
                schedule.ShortenPoll(now);pollTimer.Stop();SyncPoll();
            }else{
                if(startupPending&&!fault.Active)schedule.ShortenStartup(now);
                due=CountdownAdvance.Shorten(due,now);
                if(restore){manualRestoreEpoch=Interlocked.Read(ref epoch);manualRestoreFaultMs=Interlocked.Read(ref lastFaultMs);}
                timer.Stop();timer.Start();
            }
            Record((restore?"Restore Now":"Check Now")+" requested; active countdown shortened to one second.");
            RefreshControls();
        }
        void SetAdvancedRows(){
            if(settingsTable==null||baselineRow==null||tweakRow==null)return;
            bool show=cfg.AdvancedEnabled;
            if(settingsTable.RowStyles[baselineIndex].Height!=(show?62:0)){
                settingsTable.SuspendLayout();
                settingsTable.RowStyles[baselineIndex].Height=show?62:0;settingsTable.RowStyles[tweakIndex].Height=show?62:0;
                baselineRow.Visible=show;tweakRow.Visible=show;settingsTable.ResumeLayout(true);
            }
            advanced.Checked=show;tweak.Checked=cfg.TweakMode;
            advanced.Enabled=!busy&&due<0&&(!cfg.Armed||!cfg.TweakMode);
            tweak.Enabled=show&&!busy&&due<0&&!cfg.Armed;
        }
        void ToggleAdvanced(){
            if(!advanced.Enabled)return;
            bool old=cfg.AdvancedEnabled,oldTweak=cfg.TweakMode;
            cfg.AdvancedEnabled=!old;if(!cfg.AdvancedEnabled)cfg.TweakMode=false;
            try{cfg.Save();Record(cfg.AdvancedEnabled?"Advanced settings enabled.":"Advanced settings disabled; normal profile enforcement active.");}
            catch(Exception ex){cfg.AdvancedEnabled=old;cfg.TweakMode=oldTweak;MessageBox.Show(ex.Message,"Could not save advanced settings");}
            RefreshControls();
        }
        void ToggleTweak(){
            if(!tweak.Enabled)return;
            bool old=cfg.TweakMode;
            if(!old&&!ManualProfileRules.CanEnableTweak(cfg)){MessageBox.Show("Learn the factory-default settings while paused before enabling Tweak Mode.","Default baseline required");return;}
            cfg.TweakMode=!old;
            try{cfg.Save();Record(cfg.TweakMode?"Tweak Mode enabled; only the exact learned default pattern will be restored.":"Tweak Mode disabled; normal profile enforcement active.");}
            catch(Exception ex){cfg.TweakMode=old;MessageBox.Show(ex.Message,"Could not save Tweak Mode");}
            RefreshControls();
        }
        void RefreshControls(){
            if(import==null||arm==null||exit==null||applyProfile==null||resetSettings==null||closing)return;
            bool active=cfg.Armed,pending=due>=0;
            arm.Checked=active;arm.Enabled=active||!busy;startup.Checked=startupEnabled;startup.Enabled=!busy;
            status.Text=updateWaiting?"Armed · driver update safety hold":busy?(cancelRequested?"Stop requested":manualApplying?"Applying saved profile":verifying?"Verifying profile · read-only":probing?"Fault detected · checking tuning":faultRestoring?"Driver fault · restoring / verifying":polling?"Checking saved tuning":"Checking GPU / recovery"):pending?(fault.Active?(fault.FinalWait?"Driver fault · reset countdown":"Driver fault · read-only checks"):startupPending?"Startup tuning check":schedule.StartupRestorePending?"Startup · reset countdown":silentSignature!=null?"Silent reset countdown":"Driver recovery countdown"):active?(cfg.TweakMode?"Armed · Tweak Mode":"Armed · driver and tuning checks"):"Paused · automatic recovery off";
            status.ForeColor=active||busy||pending?AccentText:Warn;
            sub.Text=updateWaiting?(updateReason??"Waiting for the driver to stabilize.")+" No writes; retrying automatically.":pending?"Switch recovery left to cancel.":busy?(cancelRequested?"Stopping at the next safe point. A write that already started cannot be interrupted.":verifying?"Checking configured tuning only. Existing recovery state and countdown are retained.":active?"Validating GPU and tuning. Switch recovery left to cancel before writing.":manualApplying?"Applying and verifying imported tuning. No automatic recovery will be armed.":"Read-only GPU verification in progress."):active?(pollFailures>0?"Tuning check unavailable; retry in ten minutes.":lastPollOk.HasValue?"Watching AMD timeouts · last tuning check "+lastPollOk.Value.ToString("HH:mm:ss"):"Watching AMD timeouts and checking saved tuning every ten minutes."):cfg.PauseReason??"Import and verify your tested XML, then switch recovery on.";

            import.Enabled=!busy;verify.Enabled=!busy&&!updateWaiting&&candidate!=null&&engineAvailable;
            SetAdvancedRows();
            stockCapture.Enabled=cfg.AdvancedEnabled&&!busy&&!pending&&!active&&ManualProfileRules.HasBinding(cfg)&&engineAvailable;
            stockCapture.Text=String.IsNullOrEmpty(cfg.StockSignature)?"Learn stock settings":"Relearn stock settings";
            exit.Enabled=!busy;resetSettings.Enabled=!busy&&!resetConfirming;hide.Enabled=true;applyProfile.Enabled=!busy&&!active&&!pending&&candidate!=null&&engineAvailable;
            profileState.Text=!engineAvailable?"ADLX engine unavailable — rerun setup":busy?"Checking profile…":candidate==null?"RX 6000 / 7000 XML · RDNA4 restore not enabled":verified?(cfg.TweakMode?(PollRules.TweakReady(cfg)?"Profile verified · Tweak Mode":"Tweak Mode · learn default settings"):String.IsNullOrEmpty(cfg.StockSignature)?"Profile verified · profile enforcement":"Profile verified · exact stock baseline saved"):!String.IsNullOrEmpty(cfg.StockSignature)?"Default baseline saved · apply or verify your XML":"Not verified — apply or verify your XML";
            profileState.ForeColor=verified?Ink:Muted;
            startStatus.Text=(systemWatcher?"TDR: active":"TDR: unavailable")+(werWatcher?"  ·  WER: active":"  ·  WER: unavailable")+(active?(schedule.StartupComplete?"  ·  Poll: 10 min":"  ·  Poll: waiting"):"  ·  Poll: off")+(startupEnabled?"  ·  Startup: on":"  ·  Startup: off");
            string trayState=active?(updateWaiting?"ROR — ARMED (driver update hold)":"ROR — ARMED"):"ROR — PAUSED";if(tray.Text!=trayState)tray.Text=trayState;
            if(!pending&&timer.Enabled)timer.Stop();
            // One low-frequency check, stopped during pauses, countdowns, and
            // all engine work. No hidden heartbeat or routine successful-check logs.
            SyncPoll();RefreshTimerLabels();SyncDisplayTimer();
        }
        internal static string ClockText(long ms){long seconds=(long)Math.Ceiling(Math.Max(0,ms)/1000.0);return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");}
        void Record(string msg){msg=Util.BoundedMessage(msg);Util.Log(msg);if(history.TextLength>19500)history.Text=history.Text.Substring(Math.Max(0,history.TextLength-14000));history.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+msg+Environment.NewLine);history.SelectionStart=history.TextLength;history.ScrollToCaret();}
        void Notify(string title,string msg){try{tray.ShowBalloonTip(5000,title,msg,ToolTipIcon.Info);}catch{}}
        void RequestOpenDashboard(){if(!PostUi(BringUp))BringUp();}
        void BringUp(){
            if(closing)return;
            Opacity=1;RevealFromNotificationTray();ApplyWindowIcons();
        }
        void OpenAdrenalin(){var roots=new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)};foreach(var root in roots){string path=Path.Combine(root,"AMD","CNext","CNext","RadeonSoftware.exe");if(File.Exists(path)){try{Process.Start(path);return;}catch(Exception ex){MessageBox.Show(ex.Message);return;}}}MessageBox.Show("Open AMD Software: Adrenalin Edition from the Start menu.");}
        void Pause(string reason){lock(writeGate){cancelRequested=true;Interlocked.Increment(ref epoch);due=-1;schedule.CancelStartup();fault.Clear();startupPending=false;silentSignature=null;updateWaiting=false;updateReason=null;StopPoll();if(busy){fatalMonitor=reason;cfg.Armed=false;cfg.PauseReason=reason;try{cfg.Save();}catch(Exception ex){Record("Could not persist stop: "+ex.Message);}Record(writeInProgress?"Stop requested; the current ADLX write already began. No further automatic writes.":"Stop requested; pending write cancelled.");RefreshControls();return;}cfg.Armed=false;cfg.PauseReason=reason;try{cfg.Save();}catch(Exception ex){Record("Could not persist pause: "+ex.Message);}}Record(reason);RefreshControls();}
        void ImportProfile(){
            using(var dlg=new OpenFileDialog{Title="Import AMD Adrenalin tuning XML",Filter="AMD tuning XML (*.xml)|*.xml",CheckFileExists=true}){
                if(dlg.ShowDialog()!=DialogResult.OK)return;
                try{
                    if(new FileInfo(dlg.FileName).Length>512*1024)throw new InvalidDataException("XML is too large.");
                    var bytes=File.ReadAllBytes(dlg.FileName);var p=Profile.Parse(bytes);
                    if(cfg.Armed||due>=0)Pause("A different XML was imported. Verify and re-arm before restoring.");
                    var imported=Settings.Imported(Path.GetFileName(dlg.FileName),bytes,cfg.LastAttemptUtcTicks);
                    imported.AdvancedEnabled=cfg.AdvancedEnabled;imported.TweakMode=cfg.TweakMode;
                    if(cfg.ProfileBase64!=null&&cfg.ProfileHash==imported.ProfileHash){
                        // Re-select the identical XML without losing the bound
                        // baseline. Use a separate object until saving succeeds.
                        imported.StockSignature=cfg.StockSignature;imported.Timing=cfg.Timing;
                        imported.EngineHash=cfg.EngineHash;imported.PnpId=cfg.PnpId;imported.DriverVersion=cfg.DriverVersion;imported.GpuName=cfg.GpuName;
                        imported.PauseReason="Same XML selected. Verify active values before arming.";
                    }
                    imported.Save(); // persist the full XML before changing the dashboard
                    cfg=imported;candidate=p;candidateName=imported.ProfileName;resolvedTiming=null;verified=false;
                    engineAvailable=File.Exists(Util.Engine);RefreshPreview();Record("Imported and saved "+candidateName+" for future Windows sessions (no GPU changes).");
                }catch(Exception ex){MessageBox.Show(ex.Message,"Profile import blocked",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            }
            RefreshControls();
        }
        // Explicit, one-shot apply for the imported profile. It does not start
        // automatic recovery, alter a timer, or use the Tweak Mode reset rule.
        // Only the saved XML and confirmed timing can be written.
        async Task ApplyProfileNow(){
            if(busy||cfg.Armed||due>=0||candidate==null||!engineAvailable)return;
            if(!systemWatcher){MessageBox.Show("Windows GPU fault monitoring is unavailable. Restart ROR before writing tuning.","Apply blocked");return;}
            if(!ManualProfileRules.CanDetermineTiming(candidate,cfg)){
                MessageBox.Show("This XML uses an unfamiliar memory timing code. Apply it once in Adrenalin, then click Verify profile. ROR can apply it directly after its actual memory timing is verified.","Memory timing verification required");return;
            }
            if(MessageBox.Show("Apply the imported GPU profile now? This replaces the active tuning with your saved XML. Only apply settings you have tested or intend to test. You can arm automatic recovery immediately after successful verification.","Apply Profile Now",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            if(events.Pending)DrainEvents();
            if(busy||cfg.Armed||!systemWatcher)return;
            var snapshot=cfg;long captured=Interlocked.Read(ref epoch);
            bool marked=false,writeStarted=false,wrote=false;
            cancelRequested=false;busy=true;manualApplying=true;RefreshControls();
            try{
                var next=await Task.Run(()=>{
                    var p=snapshot.ReadProfile();
                    string mode=ManualProfileRules.Timing(p,snapshot);var desired=p.Desired(mode);
                    string hash=Util.FileHash(Util.Engine);
                    // For a previously verified import, require the original GPU
                    // and engine. A fresh recognized XML must uniquely resolve.
                    bool bound=ManualProfileRules.HasBinding(snapshot);
                    var initial=Backend.Resolve(p,bound?snapshot:null,true);
                    var binding=bound?snapshot:ManualProfileRules.Bind(snapshot,initial,hash,mode);
                    Adapter adapter;var current=driverGuard.Read(p,binding,out adapter);
                    var differences=Backend.Differences(desired,current);
                    var result=ManualProfileRules.Bind(snapshot,adapter,hash,mode);
                    if(cancelRequested||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("A new fault or stop request arrived before manual application.");
                    if(differences.Count>0){
                        Backend.RequireTelemetry(adapter);driverGuard.RequireSame(binding,adapter);
                        lock(writeGate){
                            if(cancelRequested||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("Manual application cancelled before the write.");
                            snapshot.InFlight=true;marked=true;snapshot.Save();
                        }
                        driverGuard.RequireInstallIdle(binding,adapter);
                        if(!String.Equals(Util.FileHash(Util.Engine),hash,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("ADLX engine changed before the write.");
                        lock(writeGate){
                            if(cancelRequested||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("Manual application cancelled before the write.");
                            writeStarted=true;writeInProgress=true;
                        }
                        Backend.Apply(adapter,desired);Thread.Sleep(1500);
                        driverGuard.RequireSame(binding,adapter);
                        var after=Backend.Differences(desired,Backend.Read(adapter));
                        if(after.Count>0)throw new InvalidOperationException("Manual profile readback mismatch: "+String.Join(", ",after));
                        driverGuard.RequireSame(binding,adapter);
                        wrote=true;
                    }
                    if(!String.Equals(Util.FileHash(Util.Engine),hash,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("ADLX engine changed during verification.");
                    if(cancelRequested||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("Manual application interrupted by a fault or stop request.");
                    result.NeedsVerification=false;result.InFlight=false;result.PauseReason="Profile applied and verified. Ready to arm automatic recovery.";
                    return result;
                });
                lock(writeGate){
                    if(cancelRequested||closing||Interlocked.Read(ref epoch)!=captured||!Object.ReferenceEquals(cfg,snapshot))throw new OperationCanceledException("Manual application was superseded.");
                    next.Save();cfg=next;resolvedTiming=next.Timing;verified=true;writeInProgress=false;
                }
                RefreshPreview();
                Record(wrote?"Manually applied and verified "+cfg.ProfileName+". Ready to arm automatic recovery.":"Active values already match the saved profile. Verified; ready to arm.");
                Notify("ROR — profile verified",wrote?"Profile applied and verified. You can arm recovery now.":"Profile already matches; no GPU write.");
            }catch(Exception ex){
                if(marked){
                    snapshot.InFlight=false;
                    if(writeStarted){snapshot.NeedsVerification=true;verified=false;snapshot.PauseReason="Manual write interrupted or unverified. Review active tuning and verify before arming.";}
                    try{snapshot.Save();}catch(Exception saveError){Record("Could not save manual application state: "+saveError.Message);}
                    RefreshPreview();
                }
                Record("Manual application blocked or interrupted: "+ex.Message);
                MessageBox.Show(ex.Message,"Apply Profile Now",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }finally{
                manualApplying=false;busy=false;lock(writeGate){writeInProgress=false;}
                if(fatalMonitor!=null){string reason=fatalMonitor;fatalMonitor=null;Pause(reason);}else RefreshControls();
            }
        }
        async Task<bool> Verify(bool notifySuccess){
            if(busy||closing||resetConfirming||updateWaiting||candidate==null)return false;
            if(!ManualProfileRules.CanDetermineTiming(candidate,cfg)&&MessageBox.Show("This XML uses an unfamiliar memory timing code. Is the exact exported profile already active in Adrenalin? ROR will read its actual timing and independently verify the numeric settings.","Verify the active profile",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return false;
            if(busy||closing||updateWaiting||candidate==null)return false;
            if(events.Pending)DrainEvents();
            if(closing||busy||updateWaiting)return false;
            var priorSettings=cfg;bool established=verified&&!cfg.NeedsVerification;long captured=Interlocked.Read(ref epoch);
            cancelRequested=false;busy=true;verifying=true;
            engineAvailable=File.Exists(Util.Engine);RefreshControls();
            bool success=false;string notice=null;string noticeTitle="Verification blocked";
            try{
                var result=await Task.Run(()=>{
                    var p=priorSettings.ReadProfile();
                    string hash=Util.FileHash(Util.Engine);Adapter adapter;
                    Settings binding=priorSettings;
                    if(established){
                        if(!ManualProfileRules.HasBinding(priorSettings)||!String.Equals(hash,priorSettings.EngineHash,StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Verified ADLX engine identity changed. Verify the correct profile before arming.");
                    }else{
                        var initial=Backend.Resolve(p,null);
                        binding=ManualProfileRules.Bind(priorSettings,initial,hash,priorSettings.Timing);
                    }
                    var live=driverGuard.Read(p,binding,out adapter);
                    if(!String.Equals(Util.FileHash(Util.Engine),hash,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("ADLX engine changed during verification.");
                    return VerificationReadback.Evaluate(p,priorSettings,adapter,hash,live,established);
                });
                if(closing||cancelRequested||Interlocked.Read(ref epoch)!=captured||!Object.ReferenceEquals(cfg,priorSettings))
                    throw new OperationCanceledException("Verification superseded by a stop request or new GPU fault.");
                if(!result.Matches){
                    string details=String.Join(", ",result.Differences);
                    Record("Verification: active tuning differs from saved XML: "+details+". No tuning written; "+(established?"existing recovery state unchanged.":"profile still needs verification."));
                    if(established)Notify("ROR — tuning differs","The active settings differ from your saved XML. Monitoring and countdowns are unchanged.");
                    else{notice="The active tuning differs from your imported XML. Apply the saved profile, then verify again.\r\n"+String.Join("\r\n",result.Differences);noticeTitle="Profile differs";}
                }else{
                    if(!established){
                        // Initial verification establishes the saved binding only.
                        result.InitialBinding.Save();cfg=result.InitialBinding;resolvedTiming=cfg.Timing;verified=true;RefreshPreview();
                    }else{
                        // Only persist a genuinely changed, validated driver version.
                        // No replacement of the existing settings object, baseline,
                        // arm state, deadlines or repeat-write timestamp.
                        CommitDriver(priorSettings,result.Adapter,null);
                    }
                    success=true;
                    Record("Verified exact live settings on "+result.Adapter.Name+"; driver "+result.Adapter.Driver+(result.Timing!=null?"; memory timing "+result.Timing:"")+". No tuning written"+(established?"; recovery state unchanged.":"."));
                }
            }catch(DriverUpdateDeferredException ex){
                if(!closing&&!cancelRequested&&Interlocked.Read(ref epoch)==captured&&Object.ReferenceEquals(cfg,priorSettings)){
                    Record("Verification deferred: "+ex.Message);
                    if(cfg.Armed)HoldForUpdate(ex.Message);
                    else{notice=ex.Message;noticeTitle="Verification deferred";}
                }
            }catch(Exception ex){
                if(closing||cancelRequested||Interlocked.Read(ref epoch)!=captured||!Object.ReferenceEquals(cfg,priorSettings)||ex is OperationCanceledException){
                    if(!closing)Record("Verification cancelled or superseded. No tuning written.");
                }else{
                    // Malformed readback or invalid GPU/engine binding is not
                    // simply a tuning mismatch. Suspend automatic writes safely.
                    cfg.NeedsVerification=true;verified=false;RefreshPreview();
                    string reason="Verification needed: "+Util.BoundedMessage(ex.Message);
                    if(cfg.Armed||due>=0)fatalMonitor=reason;
                    else{cfg.Armed=false;cfg.PauseReason=reason;try{cfg.Save();}catch(Exception saveError){Record("Could not persist verification state: "+saveError.Message);}}
                    Record("Verification blocked: "+ex.Message);notice=ex.Message;
                }
            }finally{
                verifying=false;busy=false;lock(writeGate){writeInProgress=false;}
                if(fatalMonitor!=null){string why=fatalMonitor;fatalMonitor=null;Pause(why);}else RefreshControls();
            }
            if(!closing&&notice!=null)MessageBox.Show(notice,noticeTitle,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            if(success&&notifySuccess&&!established&&!cancelRequested)Notify("ROR — profile verified","Live settings match. The automatic recovery switch is ready.");
            return success&&verified&&!cancelRequested;
        }
        async Task ToggleRecovery(){
            if(cfg.Armed||due>=0){Pause("Paused by user. Pending countdown cancelled.");return;}
            if(busy)return;
            if(candidate==null){MessageBox.Show("Import an AMD Adrenalin XML profile first.","ROR — profile needed");import.Focus();return;}
            if(!systemWatcher){MessageBox.Show("The Windows System event watcher is unavailable. Restart ROR before arming.","ROR — event monitor unavailable");return;}
            if(!verified&&!await Verify(false))return;
            if(!verified||!systemWatcher||busy)return;
            Arm();
        }
        void Arm(){
            if(!verified||!systemWatcher||busy)return;
            if(cfg.TweakMode&&!PollRules.TweakReady(cfg)){MessageBox.Show("Tweak Mode requires exact learned defaults for this profile. Learn defaults and verify, or switch Tweak Mode off while paused.","Default baseline required");return;}
            try{
                cfg.ReadProfile();
                engineAvailable=File.Exists(Util.Engine);
                if(!engineAvailable||Util.FileHash(Util.Engine)!=cfg.EngineHash){cfg.NeedsVerification=true;verified=false;resolvedTiming=null;RefreshPreview();throw new InvalidOperationException("Engine changed or is missing. Verify again.");}
                // Preserve the existing default: arming registers startup.
                if(!Startup.Exists())Startup.Enable();startupEnabled=Startup.Exists();
                if(!startupEnabled)throw new InvalidOperationException("Startup task was not created; protection was not armed.");
                cancelRequested=false;pollFailures=0;lastPollOk=null;silentSignature=null;cfg.ArmExplicitly();cfg.Save();due=-1;StartSessionCheck();
                Record("Recovery armed. Listening for AMD driver faults and verifying tuning every ten minutes.");Notify("ROR","Armed — event monitoring and ten-minute tuning checks.");
            }catch(Exception ex){cfg.Armed=false;cfg.PauseReason=ex.Message;try{cfg.Save();}catch{}Record("Could not arm: "+ex.Message);MessageBox.Show(ex.Message);}
            RefreshControls();
        }
        void ResetSettings(){
            if(busy||closing||resetConfirming)return;
            DialogResult choice=DialogResult.No;
            resetConfirming=true;
            try{
                choice=MessageBox.Show(this,"Reset all ROR settings?\r\n\r\nThis will forget your imported tuning profile, learned default settings, Advanced settings, Tweak Mode and Windows startup preference. Automatic recovery will be turned off.\r\n\r\nYour current GPU tuning, original XML files and recovery history will not be changed.",
                    "Reset Settings",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
            }finally{resetConfirming=false;}
            if(closing)return;
            if(choice!=DialogResult.Yes){pollTimer.Stop();RefreshControls();return;}
            if(busy){MessageBox.Show("An engine operation is in progress. Wait for it to finish and try again.","Reset Settings");return;}
            // Cancel pending work first, persist the disarmed state, then commit
            // a fresh configuration atomically before forgetting in-memory data.
            Pause("Settings reset requested; automatic recovery stopped.");
            var fresh=Settings.ResetDefaults();
            try{fresh.Save();}
            catch(Exception ex){
                Record("Settings reset failed: "+ex.Message);
                MessageBox.Show("ROR could not save the reset. Your previous settings are retained and recovery is paused.\r\n"+ex.Message,"Reset Settings",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return;
            }
            cfg=fresh;candidate=null;candidateName=null;resolvedTiming=null;verified=false;
            due=-1;countdownDuration=1;manualRestoreEpoch=-1;manualRestoreFaultMs=-1;startupPending=false;
            schedule.Reset();fault.Clear();silentSignature=null;pollFailures=0;lastPollOk=null;
            updateWaiting=false;updateReason=null;fatalMonitor=null;StopPoll();timer.Stop();
            // Keep the AMD installation quiet gate and any recent actual fault
            // timestamp intact; resetting preferences cannot override GPU safety.
            try{
                Startup.Disable();startupEnabled=Startup.Exists();
                if(startupEnabled)throw new InvalidOperationException("Windows startup is still registered.");
                Record("ROR settings reset: saved XML, learned defaults and preferences cleared. GPU tuning unchanged.");
            }catch(Exception ex){
                startupEnabled=Startup.Exists();
                Record("Settings reset; Windows startup could not be disabled: "+ex.Message);
                MessageBox.Show("Your saved profile and settings were cleared, but ROR could not disable Windows startup.\r\n"+ex.Message,"Reset Settings",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
            RefreshPreview();RefreshControls();
        }
        void ToggleStartup(){
            try{
                if(startupEnabled){Startup.Disable();Record("Automatic startup disabled.");}
                else{Startup.Enable();Record("Automatic startup entry registered at this Windows user's sign-in.");}
                startupEnabled=Startup.Exists();RefreshControls();
            }catch(Exception ex){startupEnabled=Startup.Exists();RefreshControls();MessageBox.Show("Startup registration failed: "+ex.Message);}
        }
        // The Windows event log subscription and single-instance wait handle
        // post immediately to the UI. The separate poll timer runs only while armed.
        bool PostUi(Action action){
            if(closing||ui==null)return false;
            try{ui.Post(_=>{if(!closing)action();},null);return true;}catch(System.ComponentModel.InvalidAsynchronousStateException){return false;}catch(InvalidOperationException){return false;}
        }
        void RequestDrain(){
            if(closing||Interlocked.CompareExchange(ref drainPosted,1,0)!=0)return;
            if(!PostUi(()=>{
                try{DrainEvents();}
                finally{Interlocked.Exchange(ref drainPosted,0);if(events.Pending)RequestDrain();}
            }))Interlocked.Exchange(ref drainPosted,0);
        }
        void QueueEvent(string evt){if(closing)return;events.Add(evt);RequestDrain();}
        void MarkFault(){
            long now=clock.ElapsedMilliseconds,previous;
            // Preserve the newest monotonic timestamp even if callbacks overlap.
            do{previous=Interlocked.Read(ref lastFaultMs);if(previous>=now)break;}
            while(Interlocked.CompareExchange(ref lastFaultMs,now,previous)!=previous);
            Interlocked.Increment(ref epoch);
        }
        void StartWatchers(){
            watchStart=DateTime.UtcNow;
            try{AddWatcher("System","*[System[Provider[@Name='Display'] and EventID=4101]]");systemWatcher=true;}
            catch(Exception ex){Record("System event subscription unavailable: "+ex.Message);}
            try{AddWatcher("Application","*[System[Provider[@Name='Windows Error Reporting'] and EventID=1001]]");werWatcher=true;}
            catch(Exception ex){Record("Optional WER subscription unavailable: "+ex.Message);}
        }
        void AddWatcher(string log,string query){
            var watcher=new EventLogWatcher(new EventLogQuery(log,PathType.LogName,query),null,false);
            watcher.EventRecordWritten+=(s,e)=>{
                try{
                    using(var r=e.EventRecord){
                        if(closing)return;
                        if(e.EventException!=null){if(log=="System")Interlocked.Increment(ref epoch);QueueEvent("!"+log+": "+e.EventException.Message);return;}
                        if(r==null||!r.TimeCreated.HasValue)return;
                        var when=r.TimeCreated.Value.ToUniversalTime();
                        if(when<watchStart.AddSeconds(-1)||when<DateTime.UtcNow.AddMinutes(-2)||when>DateTime.UtcNow.AddMinutes(1))return;
                        string xml=r.ToXml();
                        if(!Faults.IsTimeout(log,r.ProviderName,r.Id,xml))return;
                        bool amd=Faults.IsAmd(xml);
                        if(!amd){try{amd=Faults.IsAmd(r.FormatDescription());}catch{}}
                        // An unattributed 141/117 or Display 4101 is a diagnostic
                        // hint, not permission to write. Group WER duplicate
                        // reports before posting them to the bounded UI inbox.
                        bool system=log=="System";if(!faultGate.Accept(system,amd,clock.ElapsedMilliseconds))return;
                        MarkFault();QueueEvent((amd?"A|":"U|")+log+" event "+r.Id+" / record "+r.RecordId);
                    }
                }catch(Exception ex){if(log=="System")Interlocked.Increment(ref epoch);QueueEvent("!"+log+": "+ex.Message);}
            };
            try{watcher.Enabled=true;watchers.Add(watcher);}catch{watcher.Dispose();throw;}
        }
        void DrainEvents(){
            if(closing)return;
            bool overflow=events.TakeOverflow();
            if(overflow){Interlocked.Increment(ref epoch);cfg.NeedsVerification=true;verified=false;RefreshPreview();Pause("Fault inbox overflow. Recovery paused until profile and monitor are checked.");Notify("ROR — recovery paused","Too many fault events arrived at once.");}
            string evt;int processed=0;
            while(processed++<FaultInbox.Capacity&&events.Take(out evt)){
                if(evt.StartsWith("!")){
                    Record("Event watcher error: "+evt.Substring(1));
                    if(evt.StartsWith("!System")){
                        systemWatcher=false;cfg.NeedsVerification=true;verified=false;RefreshPreview();
                        Pause("System event watcher failed; restart ROR and verify before rearming.");
                        Notify("ROR — event monitor unavailable","Automatic recovery is paused.");
                    }else if(evt.StartsWith("!Application"))werWatcher=false;
                    continue;
                }
                bool attributed=evt.StartsWith("A|"),hint=evt.StartsWith("U|");
                if(!attributed&&!hint)continue;
                string detail=evt.Substring(2);
                Record((attributed?"AMD timeout detected: ":"GPU timeout hint (AMD attribution absent): ")+detail);
                if(!cfg.Armed||updateWaiting)continue;
                if(busy&&!polling&&!probing&&writeInProgress){fatalMonitor="A new GPU fault occurred while checking or restoring tuning; review before re-arming.";continue;}
                bool direct=attributed&&detail.StartsWith("System ");
                bool started=fault.Signal(clock.ElapsedMilliseconds,attributed,direct);
                startupPending=false;silentSignature=null;
                if(fault.FinalWait)fault.ExtendFinal(schedule.StartupDeadline);
                ScheduleCountdown(fault.NextDeadline);
                if(started){
                    Record("Fault diagnostic sequence started: read-only checks at 0, +15, +30, +45, +60 seconds; start the 60-second countdown only if a mismatch eligible under the active mode is detected; otherwise resume normal monitoring.");
                    Notify("ROR — GPU fault detected","Checking configured tuning for delayed reset. No writes during diagnostics.");
                }
            }
            RefreshControls();
        }
        async Task CaptureStock(){
            if(busy||cfg.Armed||due>=0||!ManualProfileRules.HasBinding(cfg)||!cfg.AdvancedEnabled)return;
            if(MessageBox.Show("With recovery paused, select Default tuning in AMD Adrenalin before continuing. ROR only reads the settings and saves the values for this GPU and profile. After capture, use Apply Profile Now to restore and verify your XML, or reapply it in Adrenalin and verify.\r\n\r\nAre the factory-default tuning settings active now?","Learn stock settings",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            var snapshot=cfg;busy=true;cancelRequested=false;RefreshControls();
            try{
                string signature=await Task.Run(()=>{
                    var p=snapshot.ReadProfile();var desired=p.Desired(snapshot.Timing);
                    Adapter adapter;var live=driverGuard.Read(p,snapshot,out adapter);if(!String.Equals(snapshot.DriverVersion,adapter.Driver,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Driver binding changed. Apply or verify your profile before learning the new defaults.");return PollRules.CaptureStock(desired,live);
                });
                if(cancelRequested||!Object.ReferenceEquals(snapshot,cfg))return;
                string oldSignature=snapshot.StockSignature,oldReason=snapshot.PauseReason;bool oldNeeds=snapshot.NeedsVerification;
                snapshot.StockSignature=signature;snapshot.NeedsVerification=true;snapshot.Armed=false;
                snapshot.PauseReason="Stock baseline saved. Enable Tweak Mode if desired, then Apply Profile Now and arm.";
                try{snapshot.Save();}catch{snapshot.StockSignature=oldSignature;snapshot.PauseReason=oldReason;snapshot.NeedsVerification=oldNeeds;throw;}
                verified=false;RefreshPreview();
                Record("Exact stock values saved for the verified GPU/profile. No tuning written.");
                Notify("ROR — stock baseline saved","Enable Tweak Mode if desired, then Apply Profile Now and arm.");
            }catch(Exception ex){Record("Stock capture blocked: "+ex.Message);MessageBox.Show(ex.Message,"Stock capture blocked");}
            finally{busy=false;RefreshControls();}
        }
        async Task ProbeFault(){
            if(busy||!fault.Active||fault.FinalWait||!cfg.Armed)return;
            int generation=fault.Generation,index=fault.Completed+1;bool restoreEligible=false,readSucceeded=false;
            var snapshot=cfg;busy=true;probing=true;cancelRequested=false;RefreshControls();
            try{
                var observed=await Task.Run(()=>{
                    var p=snapshot.ReadProfile();var desired=p.Desired(snapshot.Timing);
                    Adapter adapter;var live=driverGuard.Read(p,snapshot,out adapter);
                    return PollRules.ObserveDriver(desired,live,snapshot,adapter.Driver);
                });
                if(!closing&&!cancelRequested&&cfg.Armed&&fault.Active&&generation==fault.Generation){
                    // The same mode rule is used by the final readback; a
                    // learned stock signature is irrelevant in Normal Mode.
                    restoreEligible=PollRules.WantsRestore(snapshot,observed);readSucceeded=true;
                    string state=observed.Kind==PollKind.Matches?"configured tuning still matches":restoreEligible?(snapshot.TweakMode?"exact learned defaults detected: ":"saved profile differs: ")+observed.Details:"different tuning observed (not eligible in Tweak Mode): "+observed.Details;
                    Record("Fault check "+index+"/"+FaultSequence.ProbeCount+" (+"+((index-1)*15)+"s target): "+state+". Read-only.");
                }
            }catch(DriverUpdateDeferredException ex){HoldForUpdate(ex.Message);}
            catch(Exception ex){
                if(!closing&&!cancelRequested&&cfg.Armed&&fault.Active&&generation==fault.Generation)
                    Record("Fault check "+index+"/"+FaultSequence.ProbeCount+": driver/readback not ready: "+ex.Message+". Continuing diagnostics.");
            }finally{
                probing=false;busy=false;
                if(fatalMonitor!=null){string reason=fatalMonitor;fatalMonitor=null;Pause(reason);}
                else{
                    if(!closing&&cfg.Armed&&fault.Active&&!cancelRequested){
                        bool advanced=fault.FinishProbe(generation,clock.ElapsedMilliseconds,restoreEligible);
                        if(advanced&&!fault.Active){
                            // Fifth probe did not establish an eligible reset.
                            // No countdown, no restore command, no cooldown marker.
                            due=-1;startupPending=false;silentSignature=null;
                            manualRestoreEpoch=-1;manualRestoreFaultMs=-1;
                            long resumeStartup=schedule.ResumeStartupAfterFault(clock.ElapsedMilliseconds);
                            if(resumeStartup>=0){startupPending=true;ScheduleCountdown(resumeStartup);}
                            if(readSucceeded){lastPollOk=DateTime.Now;pollFailures=0;}
                            Record("All five fault checks complete. No recovery-eligible mismatch "+(readSucceeded?"detected.":"confirmed; final readback unavailable.")+" No restoration or GPU write. "+(resumeStartup>=0?"Resuming read-only startup check.":"Next silent reset check in ten minutes."));
                        }else if(fault.Active){
                            if(fault.FinalWait){
                                fault.ExtendFinal(schedule.StartupDeadline);
                                if(advanced){Record("Restoration needed under the active mode; skipping remaining fault checks. Waiting 60 seconds before final readback and any restore.");Notify("ROR — recovery countdown","Switch off to cancel the 60-second reset countdown.");}
                            }
                            ScheduleCountdown(fault.NextDeadline);
                        }
                    }
                    RefreshControls();
                }
            }
        }
        async Task PollTick(){
            if(resetConfirming||verifying)return;
            if(!schedule.CanPoll(cfg.Armed,verified,systemWatcher,due>=0,busy,closing)||schedule.PollDeadline<0){StopPoll();RefreshControls();return;}
            // Never run early if a Windows timer tick arrives before the deadline.
            if(clock.ElapsedMilliseconds<schedule.PollDeadline){pollTimer.Stop();SyncPoll();RefreshTimerLabels();return;}
            StopPoll();
            // Make an event delivered at the same time take priority.
            if(events.Pending)DrainEvents();
            if(!schedule.CanPoll(cfg.Armed,verified,systemWatcher,due>=0,busy,closing)){RefreshControls();return;}
            var snapshot=cfg;long captured=Interlocked.Read(ref epoch);
            busy=true;polling=true;cancelRequested=false;RefreshControls();
            try{
                var readResult=await Task.Run(()=>{
                    var p=snapshot.ReadProfile();var desired=p.Desired(snapshot.Timing);
                    Adapter adapter;var live=driverGuard.Read(p,snapshot,out adapter);
                    return Tuple.Create(adapter,PollRules.ObserveDriver(desired,live,snapshot,adapter.Driver));
                });
                // A newer event or the pause control supersedes this read.
                if(closing||cancelRequested||!cfg.Armed||!Object.ReferenceEquals(cfg,snapshot)||Interlocked.Read(ref epoch)!=captured||due>=0)return;
                var result=readResult.Item2;pollFailures=0;lastPollOk=DateTime.Now;
                if(!PollRules.WantsRestore(snapshot,result)){CommitDriver(snapshot,readResult.Item1,result);return;} // matching or permitted tweak; no write
                if(Faults.Cooldown(cfg.LastAttemptUtcTicks,DateTime.UtcNow)){
                    Pause("Silent tuning reset within ten minutes of a restore attempt. Crash-loop protection paused recovery.");
                    Notify("ROR — repeated reset","Recovery paused; no second automatic write.");
                    return;
                }
                silentSignature=result.Signature;startupPending=false;
                ScheduleCountdown(clock.ElapsedMilliseconds+PollRules.RecoveryDelayMs);
                Record((result.Kind==PollKind.KnownStock?"Exact stock baseline matched":result.Kind==PollKind.LikelyReset?"Likely stock reset pattern detected":"Saved profile differs")+" during read-only check: "+result.Details+". Waiting 60 seconds before rechecking.");
                Notify("ROR — silent tuning reset","Rechecking in 60 seconds. Switch recovery off to cancel.");
            }catch(DriverUpdateDeferredException ex){HoldForUpdate(ex.Message);}
            catch(Exception ex){
                if(!closing&&!cancelRequested&&cfg.Armed&&Object.ReferenceEquals(cfg,snapshot)&&Interlocked.Read(ref epoch)==captured&&due<0){
                    pollFailures++;
                    if(pollFailures>=2){
                        cfg.NeedsVerification=true;verified=false;RefreshPreview();
                        Pause("Two consecutive read-only tuning checks failed. Recovery paused: "+ex.Message);
                        Notify("ROR — tuning check unavailable","Open the dashboard and verify before re-arming.");
                    }else Record("Read-only tuning check unavailable; will retry in ten minutes: "+ex.Message);
                }
            }finally{
                polling=false;busy=false;
                if(fatalMonitor!=null){string reason=fatalMonitor;fatalMonitor=null;Pause(reason);}else RefreshControls();
            }
        }
        // Driver updates defer all automatic writes without disarming. Recheck
        // every 15 seconds, then wait for a new 60-second quiet window.
        void HoldForUpdate(string reason,int retryMs=DriverQuietGate.RetryMs){
            if(!cfg.Armed||cancelRequested||closing)return;
            if(!updateWaiting||updateReason!=reason)Record("Driver update safety hold: "+reason+" Recovery remains armed.");
            updateWaiting=true;updateReason=reason;fault.Clear();silentSignature=null;startupPending=false;
            schedule.RequeueStartup(clock.ElapsedMilliseconds);ScheduleCountdown(clock.ElapsedMilliseconds+retryMs);
        }
        void CommitDriver(Settings snapshot,Adapter adapter,PollObservation observation){
            if(String.Equals(snapshot.DriverVersion,adapter.Driver,StringComparison.OrdinalIgnoreCase))return;
            string previous=snapshot.DriverVersion;
            snapshot.DriverVersion=adapter.Driver;
            if(observation!=null&&observation.CanRecover&&snapshot.StockSignature!=null&&snapshot.StockSignature!=observation.Signature)
                snapshot.StockSignature=null;
            snapshot.Save();
            Util.Log("Display driver "+previous+" → "+adapter.Driver+"; same GPU and engine validated. Recovery remains "+(snapshot.Armed?"armed.":"paused."));
        }
        async Task ResumeAfterUpdate(){
            if(busy||!cfg.Armed)return;
            var snapshot=cfg;long captured=Interlocked.Read(ref epoch);busy=true;cancelRequested=false;RefreshControls();
            try{
                var result=await Task.Run(()=>{
                    var profile=snapshot.ReadProfile();var desired=profile.Desired(snapshot.Timing);Adapter adapter;
                    var live=driverGuard.Read(profile,snapshot,out adapter);
                    return Tuple.Create(adapter,PollRules.ObserveDriver(desired,live,snapshot,adapter.Driver));
                });
                if(cancelRequested||closing||!cfg.Armed||!Object.ReferenceEquals(snapshot,cfg))return;
                if(Interlocked.Read(ref epoch)!=captured){ScheduleCountdown(clock.ElapsedMilliseconds+DriverQuietGate.RetryMs);return;}
                var observation=result.Item2;
                bool restore=PollRules.WantsRestore(snapshot,observation);
                if(!restore)CommitDriver(snapshot,result.Item1,observation);
                updateWaiting=false;updateReason=null;pollFailures=0;
                silentSignature=restore?observation.Signature:null;
                startupPending=false;
                Record(restore?"Driver ready and restoration needed. Starting a fresh 60-second reset countdown.":observation.Kind==PollKind.Matches?"Driver ready; saved tuning still matches. Resuming normal monitoring.":"Driver ready; Tweak Mode preserved non-default settings. Relearn defaults if the new driver changed them.");
                if(restore){ScheduleCountdown(Math.Max(schedule.StartupDeadline,clock.ElapsedMilliseconds+PollRules.RecoveryDelayMs));}
                else if(!schedule.StartupComplete&&schedule.StartupDeadline>clock.ElapsedMilliseconds){
                    startupPending=true;ScheduleCountdown(schedule.StartupDeadline);
                }else{
                    due=-1;
                    if(!schedule.StartupComplete&&schedule.BeginStartupCheck()){schedule.FinishStartup(true);Record("Startup check complete. Next silent reset check in ten minutes.");}
                }
            }catch(DriverUpdateDeferredException ex){HoldForUpdate(ex.Message);}
            catch(Exception ex){
                // Driver install may temporarily make the ADLX engine unavailable.
                // Remain armed and retry, but never write without validated readback.
                HoldForUpdate("Waiting for usable ADLX readback: "+ex.Message,PollRules.IntervalMs);
            }finally{
                busy=false;
                if(fatalMonitor!=null){string reason=fatalMonitor;fatalMonitor=null;Pause(reason);}else RefreshControls();
            }
        }
        async Task Tick(){
            if(closing||resetConfirming)return;
            // Process queued events before an elapsed countdown can start a write.
            if(events.Pending)DrainEvents();
            if(!busy&&due>=0&&clock.ElapsedMilliseconds>=due){
                if(updateWaiting){await ResumeAfterUpdate();return;}
                if(fault.Active&&!fault.FinalWait){
                    await ProbeFault();RefreshControls();return;
                }
                string silent=silentSignature;
                bool fromFault=fault.Active&&fault.FinalWait;
                // Update holds and diagnostic fault probes returned above.
                // The very same predicate that labels the top button decides
                // whether an elapsed startup timer is read-only or a restore.
                bool startupCheckOnly=!IsRestoreTimer();
                long captured=Interlocked.Read(ref epoch),latest=Interlocked.Read(ref lastFaultMs);
                bool manual=CountdownAdvance.SameFault(manualRestoreEpoch,manualRestoreFaultMs,captured,latest);
                manualRestoreEpoch=-1;manualRestoreFaultMs=-1;
                if(cfg.Armed&&!startupCheckOnly&&!manual&&latest>=0&&clock.ElapsedMilliseconds<latest+60000){
                    long waitUntil=Math.Max(schedule.StartupDeadline,latest+60000);
                    if(fromFault){fault.ExtendFinal(waitUntil);waitUntil=fault.NextDeadline;}
                    startupPending=false;ScheduleCountdown(waitUntil);RefreshControls();return;
                }
                bool completesStartup=cfg.Armed&&(schedule.StartupChecking||schedule.BeginStartupCheck());
                due=-1;startupPending=false;silentSignature=null;fault.Clear();faultRestoring=fromFault;timer.Stop();
                if(cfg.Armed)await Restore(captured,silent,completesStartup,startupCheckOnly);
                faultRestoring=false;
            }
            RefreshControls();
        }
        async Task Restore(long captured,string silent,bool completesStartup,bool startupCheckOnly){if(busy)return;cancelRequested=false;busy=true;RefreshControls();var snapshot=cfg;bool succeeded=false,deferredStartup=false;long priorAttempt=snapshot.LastAttemptUtcTicks;try{var result=await Task.Run(()=>{var p=snapshot.ReadProfile();var desired=p.Desired(snapshot.Timing);Adapter adapter=null;Dictionary<string,string> current=null;Exception last=null;
                // Read-only retry if driver is still initializing, never retry a write.
                for(int attempt=0;attempt<3;attempt++){if(cancelRequested||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("Recovery cancelled or a new timeout arrived before restoration.");try{current=driverGuard.Read(p,snapshot,out adapter);last=null;break;}catch(DriverUpdateDeferredException){throw;}catch(Exception ex){last=ex;if(attempt<2){Util.Log("Readiness check failed; retrying in 15 seconds: "+ex.Message);Thread.Sleep(15000);}}}if(last!=null)throw last;
                var diffs=Backend.Differences(desired,current); if(cancelRequested)throw new OperationCanceledException("Recovery stopped by user.");var observation=PollRules.ObserveDriver(desired,current,snapshot,adapter.Driver); bool driverChanged=!String.Equals(snapshot.DriverVersion,adapter.Driver,StringComparison.OrdinalIgnoreCase); if(diffs.Count==0){lock(writeGate){if(cancelRequested||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("Recovery stopped or superseded.");CommitDriver(snapshot,adapter,observation);}return new RecoveryResult{Info="Active settings already match the saved profile; no write necessary."};}
                if(!PollRules.WantsRestore(snapshot,observation)){
                    lock(writeGate){if(cancelRequested||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("Recovery stopped or superseded.");CommitDriver(snapshot,adapter,observation);}
                    return new RecoveryResult{Info="Tweak Mode: active tuning is not the exact learned default. No write; monitoring remains armed."};
                }
                // The initialization countdown is a read-only check, even
                // when its deadline was shortened by Check Now. This return
                // precedes all write paths, and the UI starts a NEW timer.
                if(startupCheckOnly)
                    return new RecoveryResult{Deferred=true,Info="Startup check: "+(snapshot.TweakMode?"exact learned defaults detected":"saved profile differs")+": "+observation.Details+". No tuning written; waiting 60 seconds before final readback."};
                // A timeout hint starts diagnostics, never a write by itself.
                // The fresh, validated final read above uses the same mode rule
                // for attributed and unattributed faults: any mismatch in normal
                // mode, exact learned defaults in Tweak Mode. All subsequent
                // cooldown, driver-update, telemetry and readback guards remain.
                if(Faults.Cooldown(snapshot.LastAttemptUtcTicks,DateTime.UtcNow))throw new InvalidOperationException("Crash-loop cooldown still active.");
                if(driverChanged&&silent==null&&!observation.CanRecover)throw new InvalidOperationException("Driver changed without a confirmed reset or repeat readback. No write; review active tuning.");
                if(silent!=null){
                    if(!PollRules.CanRestoreForMode(snapshot,observation,silent))throw new InvalidOperationException("Tuning changed again during the silent-reset countdown. No write; review your active settings.");
                }
                try{Backend.RequireTelemetry(adapter);}catch{driverGuard.Check(snapshot);throw;}driverGuard.RequireSame(snapshot,adapter);lock(writeGate){if(cancelRequested||!snapshot.Armed||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("Stop requested or another timeout arrived during readiness checks.");snapshot.LastAttemptUtcTicks=DateTime.UtcNow.Ticks;snapshot.InFlight=true;snapshot.Save(); // persist BEFORE making any write
                if(cancelRequested||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("A new fault or stop request arrived before the write; paused for safety.");}
                try{driverGuard.RequireInstallIdle(snapshot,adapter);}
                catch(DriverUpdateDeferredException){lock(writeGate){snapshot.InFlight=false;snapshot.LastAttemptUtcTicks=priorAttempt;snapshot.Save();}throw;}
                lock(writeGate){if(cancelRequested||!snapshot.Armed||Interlocked.Read(ref epoch)!=captured)throw new OperationCanceledException("Stop requested or another timeout arrived before the write.");writeInProgress=true;}
                Backend.Apply(adapter,desired);Thread.Sleep(1500);driverGuard.RequireSame(snapshot,adapter);var afterward=Backend.Differences(desired,Backend.Read(adapter));driverGuard.RequireSame(snapshot,adapter);if(afterward.Count!=0)throw new InvalidOperationException("Readback mismatch after ADLX write: "+String.Join(", ",afterward));if(Interlocked.Read(ref epoch)!=captured)throw new InvalidOperationException("Another GPU fault arrived during restoration; recovery paused.");lock(writeGate){snapshot.InFlight=false;CommitDriver(snapshot,adapter,observation);snapshot.Save();writeInProgress=false;}return new RecoveryResult{Info="Profile restored and verified: "+snapshot.ProfileName,Wrote=true};});
                if(result.Deferred){
                    // If a newer fault or pause superseded the read, it owns
                    // the next timer. Never let a stale result start recovery.
                    if(events.Pending)DrainEvents();
                    if(closing||cancelRequested||!cfg.Armed||!Object.ReferenceEquals(cfg,snapshot)||Interlocked.Read(ref epoch)!=captured||!schedule.StartupChecking)
                        throw new OperationCanceledException("Startup readback superseded by a newer fault or stop.");
                    ScheduleCountdown(schedule.DeferStartupRestore(clock.ElapsedMilliseconds));deferredStartup=true;
                    Record(result.Info);Notify("ROR — startup recovery countdown","Restore Now or wait 60 seconds. Switch recovery off to cancel.");
                }else{
                    Record(result.Info);succeeded=!cancelRequested&&cfg.Armed&&Interlocked.Read(ref epoch)==captured&&fatalMonitor==null;Notify("ROR",result.Info);
                }
            }
            catch(DriverUpdateDeferredException ex){if(!snapshot.InFlight){HoldForUpdate(ex.Message);}else{cfg.Armed=false;cfg.NeedsVerification=true;verified=false;cfg.PauseReason="Driver installation interrupted a write; verify again.";cfg.InFlight=false;try{cfg.Save();}catch{}RefreshPreview();Record(cfg.PauseReason);}}
            catch(Exception ex){if(ex is OperationCanceledException&&cfg.Armed&&!cancelRequested&&!snapshot.InFlight&&fault.Active){schedule.RequeueStartup(clock.ElapsedMilliseconds);Record("Recovery superseded by a newer fault; continuing read-only checks.");}
                else{Record("Restoration blocked or failed: "+ex.Message);due=-1;fault.Clear();silentSignature=null;startupPending=false;updateWaiting=false;updateReason=null;StopPoll();cfg.Armed=false;bool interruptedWrite=cfg.InFlight;cfg.InFlight=false;if(interruptedWrite||!(ex is OperationCanceledException)){cfg.NeedsVerification=true;verified=false;RefreshPreview();}cfg.PauseReason="Recovery paused: "+ex.Message;try{cfg.Save();}catch{}Notify("Recovery paused", "Open the dashboard for details.");}}
            finally{
                if(completesStartup&&!deferredStartup&&!updateWaiting&&schedule.StartupChecking){schedule.FinishStartup(succeeded);if(schedule.StartupComplete)Record("Startup check complete. Next silent reset check in ten minutes.");else if(cfg.Armed&&fatalMonitor==null)fatalMonitor="Startup check was interrupted. Re-arm to retry the initialization check.";}
                faultRestoring=false;busy=false;lock(writeGate){writeInProgress=false;}if(fatalMonitor!=null){string reason=fatalMonitor;fatalMonitor=null;Pause(reason);}else RefreshControls();
            }}
        void Quit(){
            if(busy){MessageBox.Show("Wait until the engine finishes.");return;}
            allowExit=true;closing=true;timer.Stop();timer.Dispose();pollTimer.Stop();pollTimer.Dispose();displayTimer.Stop();displayTimer.Dispose();if(guide!=null&&!guide.IsDisposed)guide.Close();
            if(showWait!=null){showWait.Unregister(null);showWait=null;}
            foreach(var w in watchers){try{w.Enabled=false;w.Dispose();}catch{}}watchers.Clear();
            tray.Visible=false;var menu=tray.ContextMenuStrip;tray.Dispose();if(menu!=null)menu.Dispose();trayIcon.Dispose();
            Record("Monitor stopped until next sign-in or manual launch.");Close();smallIcon.Dispose();appIcon.Dispose();Application.ExitThread();
        }
    }
    internal static class Program {
        [STAThread] static int Main(string[] args){if(args.Contains("--launch-task")){try{Startup.Launch();return 0;}catch(Exception ex){Util.Log("Startup task could not be launched: "+ex.Message);return 4;}}if(args.Contains("--self-test")){try{Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);SelfTest.Run();Util.Log("Self-tests passed.");return 0;}catch(Exception ex){Util.Log("Self-test failure: "+ex);return 1;}}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)){try{Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,String.Join(" ",args.Select(Util.Quote))){UseShellExecute=true,Verb="runas"});return 0;}catch{MessageBox.Show("Administrator permission is required to run the ADLX engine and configure startup.");return 2;}}
            string key="Local\\RadeonRecovery-"+WindowsIdentity.GetCurrent().User.Value;bool first;using(var mutex=new Mutex(true,key,out first))using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,key+"-show")){if(!first){if(!args.Contains("--tray"))signal.Set();return 0;}try{Application.Run(new Dashboard(args.Contains("--tray"),signal,args.Contains("--upgrade")));return 0;}catch(Exception ex){Util.Log("Fatal error: "+ex);MessageBox.Show(ex.Message,"ROR");return 3;}finally{mutex.ReleaseMutex();}}}
    }
}
