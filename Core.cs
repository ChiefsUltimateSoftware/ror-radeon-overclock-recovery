using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace RadeonRecovery {
    internal static class Util {
        public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RadeonRecovery");
        public static readonly string Install = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string Engine = Path.Combine(Install, "engine", "RadTune.exe");
        public static readonly string ConfigFile = Path.Combine(Home, "settings.xml");
        public static readonly string LogFile = Path.Combine(Home, "recovery.log");
        static readonly object LogLock = new object();
        internal const int MaxLogMessage=4096, MaxLogBytes=2*1024*1024, MaxEngineOutput=64*1024;
        public static string BoundedMessage(string value){value=value??"";return value.Length<=MaxLogMessage?value:value.Substring(0,MaxLogMessage)+" … [truncated]";}
        public static void Log(string s) {
            lock(LogLock){try{
                string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+BoundedMessage(s)+Environment.NewLine;
                int bytes=Encoding.UTF8.GetByteCount(line)+3;
                Directory.CreateDirectory(Home);
                if(File.Exists(LogFile)&&new FileInfo(LogFile).Length+bytes>MaxLogBytes){var old=LogFile+".old";if(File.Exists(old))File.Delete(old);File.Move(LogFile,old);}
                File.AppendAllText(LogFile,line,Encoding.UTF8);
            }catch{}}
        }
        public static string LogTail(){
            lock(LogLock){
                if(!File.Exists(LogFile))return "";
                using(var stream=new FileStream(LogFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
                    long start=Math.Max(0,stream.Length-24000);stream.Position=start;
                    byte[] buffer=new byte[(int)Math.Min(24000,stream.Length-start)];int n=0,k;
                    while(n<buffer.Length&&(k=stream.Read(buffer,n,buffer.Length-n))>0)n+=k;
                    string content=Encoding.UTF8.GetString(buffer,0,n).TrimStart('\uFEFF');
                    if(start>0){int next=content.IndexOf('\n');if(next>=0)content=content.Substring(next+1);}
                    return content;
                }
            }
        }
        public static string Hash(byte[] raw) { using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        public static string FileHash(string path) { using(var stream=File.OpenRead(path)) using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }
        public static XmlReaderSettings SafeXml() { return new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, MaxCharactersInDocument=1024*1024 }; }
        public static XDocument Xml(byte[] raw) { if(raw==null || raw.Length==0 || raw.Length>512*1024) throw new InvalidDataException("XML must be 1–512 KB or smaller."); using(var ms=new MemoryStream(raw)) using(var reader=XmlReader.Create(ms,SafeXml())) return XDocument.Load(reader); }
        public static string Quote(string value) { // Windows command-line quoting (no shell).
            if(value.Length>0 && !value.Any(c=>char.IsWhiteSpace(c)||c=='"')) return value;
            var b=new StringBuilder("\""); int slashes=0;
            foreach(char c in value) { if(c=='\\') { slashes++; continue; } if(c=='"') { b.Append('\\',2*slashes+1); b.Append('"'); } else { b.Append('\\',slashes); b.Append(c); } slashes=0; }
            b.Append('\\',2*slashes); b.Append('"'); return b.ToString();
        }
        static async Task<string> ReadBounded(StreamReader reader,int limit){
            var result=new StringBuilder(Math.Min(limit,4096));var buffer=new char[2048];bool overflow=false;int n;
            while((n=await reader.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false))>0){
                int room=limit-result.Length,take=Math.Min(room,n);
                if(take>0)result.Append(buffer,0,take);
                if(take<n)overflow=true;
            }
            if(overflow)throw new InvalidDataException("Engine output exceeded the bounded read limit; recovery paused.");
            return result.ToString();
        }
        public static string Exec(string file, IEnumerable<string> args, int seconds) {
            var psi=new ProcessStartInfo(file,String.Join(" ",args.Select(Quote))){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(file)};
            using(var proc=new Process{StartInfo=psi}){
                if(!proc.Start())throw new IOException("Could not launch engine.");
                try{
                    var stdout=ReadBounded(proc.StandardOutput,MaxEngineOutput);var stderr=ReadBounded(proc.StandardError,MaxEngineOutput);
                    if(!proc.WaitForExit(seconds*1000)){try{proc.Kill();proc.WaitForExit(2000);}catch{}throw new TimeoutException("Engine did not finish in "+seconds+" seconds.");}
                    try{if(!Task.WaitAll(new Task[]{stdout,stderr},5000))throw new TimeoutException("Engine output did not close.");}
                    catch(AggregateException ex){throw new InvalidDataException("Engine output could not be verified: "+ex.GetBaseException().Message,ex);}
                    string output=stdout.Result+Environment.NewLine+stderr.Result;
                    if(proc.ExitCode!=0)throw new InvalidOperationException("Engine exit "+proc.ExitCode+": "+BoundedMessage(output.Trim()));
                    return output;
                }finally{try{if(!proc.HasExited){proc.Kill();proc.WaitForExit(2000);}}catch{}}
            }
        }
        public static void AtomicWrite(string path, Action<Stream> write) { Directory.CreateDirectory(Path.GetDirectoryName(path)); string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp"; try { using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){write(fs);fs.Flush(true);} if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path); } finally{if(File.Exists(temp))File.Delete(temp);} }
    }
    public class Settings {
        public int Version=1;
        public bool Armed, InFlight, NeedsVerification;
        public bool AdvancedEnabled, TweakMode; // persisted opt-in; old settings default to false
        public string ProfileName, ProfileBase64, ProfileHash, Timing, EngineHash, PnpId, DriverVersion, GpuName;
        public int Delay=60;
        public long LastAttemptUtcTicks;
        public string PauseReason;
        public string StockSignature; // optional user-captured baseline, bound to verified GPU/driver/profile
        public static Settings Load() { if(!File.Exists(Util.ConfigFile))return new Settings(); using(var reader=XmlReader.Create(Util.ConfigFile,Util.SafeXml())) { var cfg=(Settings)new XmlSerializer(typeof(Settings)).Deserialize(reader); if(cfg.Version!=1)throw new InvalidDataException("Unsupported configuration version."); return cfg; } }
        public void Save() { Util.AtomicWrite(Util.ConfigFile,s=>new XmlSerializer(typeof(Settings)).Serialize(s,this)); }
        // An explicit user arm begins a new recovery session. Never carry a
        // repeat-write cooldown across this intentional intervention. Automatic
        // recovery itself still records and checks every automatic write attempt.
        internal void ArmExplicitly(){
            if(NeedsVerification||InFlight)throw new InvalidOperationException("Verify the saved tuning before arming.");
            Armed=true;InFlight=false;LastAttemptUtcTicks=0;PauseReason=null;
        }
        internal static Settings ResetDefaults(){
            return new Settings{PauseReason="Settings reset. Import and verify a tuning XML to begin."};
        }
        internal static Settings Imported(string name,byte[] bytes,long priorAttempt){
            Profile.Parse(bytes); // validate before allowing a new persisted profile
            return new Settings{ProfileName=name,ProfileBase64=Convert.ToBase64String(bytes),ProfileHash=Util.Hash(bytes),
                NeedsVerification=true,Armed=false,LastAttemptUtcTicks=priorAttempt,PauseReason="Imported profile saved. Verify its active values before arming."};
        }

        internal Profile ReadProfile() { var bytes=Convert.FromBase64String(ProfileBase64??""); if(Util.Hash(bytes)!=ProfileHash)throw new InvalidDataException("Saved profile checksum mismatch; import again."); return Profile.Parse(bytes); }
    }
    internal sealed class Profile {
        public string Device, Revision;
        public readonly Dictionary<string,string> Values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public string TimingCode;
        public bool HasVram;
        public bool ManualFan;
        static bool Enabled(XElement e) { return e!=null && (String.Equals((string)e.Attribute("Enabled"),"True",StringComparison.OrdinalIgnoreCase)||(string)e.Attribute("Enabled")=="1"); }
        static int Value(XElement feature,int id) { if(feature==null)throw new InvalidDataException("Required XML feature missing."); var states=feature.Elements("STATES").Elements("STATE").Where(x=>(string)x.Attribute("ID")==id.ToString(CultureInfo.InvariantCulture)).ToArray(); int n; if(states.Length!=1||!Int32.TryParse((string)states[0].Attribute("Value"),NumberStyles.Integer,CultureInfo.InvariantCulture,out n))throw new InvalidDataException("Missing/ambiguous integer in feature "+(string)feature.Attribute("ID")+", state "+id+".");return n; }
        void Add(string k,int v,int min,int max) { if(v<min||v>max)throw new InvalidDataException(k+" is outside the importer sanity limits. No tuning will be applied."); Values.Add(k,v.ToString(CultureInfo.InvariantCulture)); }
        public static Profile Parse(byte[] raw) {
            var doc=Util.Xml(raw); if(doc.Root==null||doc.Root.Name!="SYSTEM")throw new InvalidDataException("Expected an AMD Adrenalin SYSTEM export.");
            var gpus=doc.Root.Elements("GPU").ToArray(); if(gpus.Length!=1)throw new InvalidDataException("Export must contain exactly one GPU. CPU data is ignored.");var gpu=gpus[0];
            string dev=(string)gpu.Attribute("DevID")??"",rev=(string)gpu.Attribute("RevID")??"";
            if(!Regex.IsMatch(dev,"^[0-9a-fA-F]{4}$")||!Regex.IsMatch(rev,"^[0-9a-fA-F]{2}$"))throw new InvalidDataException("GPU device/revision ID missing or malformed.");
            var p=new Profile {Device=dev.ToUpperInvariant(),Revision=rev.ToUpperInvariant()}; var fs=new Dictionary<int,XElement>();
            foreach(var f in gpu.Elements("FEATURE")) { int id; if(!Int32.TryParse((string)f.Attribute("ID"),out id)||fs.ContainsKey(id))throw new InvalidDataException("Duplicate or invalid GPU feature ID.");fs.Add(id,f); }
            Func<int,XElement> get=id=>fs.ContainsKey(id)?fs[id]:null;
            // Known absolute-value RDNA2/3 schema; confirmed against the attached 744C export.
            // State Enabled flags are NOT mode flags: Adrenalin exports enabled core tuning with False states.
            if(Enabled(get(26))) { int min=Value(get(26),3), max=Value(get(26),4), volt=Value(get(12),0); if(min>max)throw new InvalidDataException("Core minimum exceeds maximum.");p.Add("coremin",min,1,5000);p.Add("core",max,1,5000);p.Add("volt",volt,1,2000); }
            else if(Enabled(get(12))) throw new InvalidDataException("Unrecognized standalone voltage-tuning format; export manual advanced core controls.");
            if(Enabled(get(5))) {p.Add("vram",Value(get(5),0),1,5000);p.HasVram=true; p.TimingCode=Value(get(27),0).ToString(CultureInfo.InvariantCulture);}
            if(Enabled(get(3)))p.Add("power",Value(get(3),0),-100,100);
            // Fan data is often emitted even while disabled. Refuse enabled fan domains in v1 rather than partially apply.
            p.ManualFan=new[]{8,17,18,19,20,21,22}.Any(id=>Enabled(get(id)));
            if(p.ManualFan)throw new InvalidDataException("This version does not restore manual fan tuning. Disable fan tuning in Adrenalin and re-export; automatic fan control will be preserved.");
            // Unknown enabled feature domains are deliberately refused. IDs 100-102 are tuning-mode metadata only.
            int[] known={3,5,8,12,17,18,19,20,21,22,26,27,100,101,102};
            foreach(var f in fs)if(!known.Contains(f.Key)&&Enabled(f.Value))throw new InvalidDataException("Unsupported enabled GPU feature ID "+f.Key+"; import blocked.");
            if(p.Values.Count==0)throw new InvalidDataException("No enabled supported manual GPU tuning in this XML.");return p;
        }
        public string KnownTiming {
            get { return HasVram&&Device=="744C"&&Revision=="C8"&&TimingCode=="3"?"fast":null; }
        }
        public string ResolveTiming(Dictionary<string,string> current){
            if(!HasVram)return null;
            string live;
            if(!current.TryGetValue("memtiming",out live))throw new InvalidDataException("ADLX did not return memory timing. No profile will be armed.");
            live=(live??"").Trim().ToLowerInvariant();
            if(live!="fast"&&live!="default")throw new InvalidDataException("Unsupported memory timing from ADLX: "+live+". No profile will be armed.");
            if(KnownTiming!=null&&live!=KnownTiming)throw new InvalidDataException("XML specifies Fast Timing for this GPU/export. ADLX reports "+live+". Apply the exported profile in Adrenalin, then verify again.");
            // For undocumented XML codes, capture the active timing only after the
            // user confirms the exact exported profile is active; all numeric values
            // must match independently. This is not a guessed XML-to-enum mapping.
            return KnownTiming??live;
        }
        public Dictionary<string,string> Desired(string timing) {
            var v=new Dictionary<string,string>(Values,StringComparer.OrdinalIgnoreCase);
            if(HasVram){
                if(timing!="fast"&&timing!="default")throw new InvalidDataException("Memory timing must be verified against the active GPU.");
                if(KnownTiming!=null&&timing!=KnownTiming)throw new InvalidDataException("The saved timing conflicts with the recognized XML code.");
                v["memtiming"]=timing;
            }
            return v;
        }
        public string Summary(string timing) { var labels=new Dictionary<string,string>{{"coremin","Minimum GPU clock"},{"core","Maximum GPU clock"},{"volt","Voltage slider"},{"vram","VRAM max clock"},{"power","Power limit"}};var units=new Dictionary<string,string>{{"coremin"," MHz"},{"core"," MHz"},{"volt"," mV"},{"vram"," MHz"},{"power","%"}};var s=new StringBuilder("PCI device "+Device+" / revision "+Revision+"\r\n");foreach(var k in new[]{"coremin","core","volt","vram","power"})if(Values.ContainsKey(k))s.AppendLine(labels[k]+": "+(k=="power"&&Int32.Parse(Values[k])>0?"+":"")+Values[k]+units[k]);if(HasVram)s.AppendLine("Memory timing: "+(timing=="fast"?"Fast Timing":timing=="default"?"Default":KnownTiming=="fast"?"Fast Timing (from XML; verify live)":"Read by ADLX during verification")+"  (XML code "+TimingCode+")");s.AppendLine("Fan control: unchanged (automatic)");s.Append("CPU section: ignored");return s.ToString(); }
    }
    // A learned baseline is separate from the active custom-profile match.
    // The manual action may use a known XML timing or a previously resolved
    // timing bound to this same saved XML/GPU/engine, never guess an enum.
    internal static class ManualProfileRules {
        internal static bool HasBinding(Settings cfg){
            return cfg!=null&&!String.IsNullOrEmpty(cfg.ProfileHash)&&!String.IsNullOrEmpty(cfg.PnpId)
                &&!String.IsNullOrEmpty(cfg.GpuName)&&!String.IsNullOrEmpty(cfg.DriverVersion)&&!String.IsNullOrEmpty(cfg.EngineHash);
        }
        internal static bool CanEnableTweak(Settings cfg){return HasBinding(cfg)&&PollRules.TweakReady(cfg);}
        internal static bool CanDetermineTiming(Profile p,Settings cfg){
            return !p.HasVram||p.KnownTiming!=null||(HasBinding(cfg)&&(cfg.Timing=="fast"||cfg.Timing=="default"));
        }
        internal static string Timing(Profile p,Settings cfg){
            if(!p.HasVram)return null;
            if(p.KnownTiming!=null)return p.KnownTiming;
            if(HasBinding(cfg)&&(cfg.Timing=="fast"||cfg.Timing=="default"))return cfg.Timing;
            throw new InvalidDataException("This XML has an unfamiliar memory timing code. Apply it once in Adrenalin and verify the exact profile in ROR. ROR will then remember the timing.");
        }
        internal static Settings Bind(Settings prior,Adapter adapter,string hash,string mode){
            var next=new Settings{ProfileName=prior.ProfileName,ProfileBase64=prior.ProfileBase64,ProfileHash=prior.ProfileHash,
                Timing=mode,EngineHash=hash,PnpId=adapter.Pnp,DriverVersion=adapter.Driver,GpuName=adapter.Name,
                LastAttemptUtcTicks=prior.LastAttemptUtcTicks,AdvancedEnabled=prior.AdvancedEnabled,TweakMode=prior.TweakMode,
                Armed=false,NeedsVerification=true,PauseReason="Profile needs live verification."};
            if(PollRules.SameBinding(prior,next))next.StockSignature=prior.StockSignature;
            return next;
        }
    }
    // Diagnostic verification is independent of arming. An established profile
    // is never rebuilt merely because its live settings match or differ.
    internal sealed class VerificationReadback {
        internal Adapter Adapter;
        internal string Timing;
        internal List<string> Differences;
        internal Settings InitialBinding;
        internal bool Matches {get{return Differences.Count==0;}}
        internal static VerificationReadback Evaluate(Profile profile,Settings prior,Adapter adapter,string hash,Dictionary<string,string> live,bool established){
            if(established&&(!ManualProfileRules.HasBinding(prior)
                ||!String.Equals(hash,prior.EngineHash,StringComparison.OrdinalIgnoreCase)
                ||!String.Equals(adapter.Pnp,prior.PnpId,StringComparison.OrdinalIgnoreCase)
                ||!String.Equals(adapter.Name,prior.GpuName,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Verified GPU or ADLX engine identity changed. Verify the correct profile before arming.");
            string mode=ManualProfileRules.CanDetermineTiming(profile,prior)?ManualProfileRules.Timing(profile,prior):profile.ResolveTiming(live);
            var result=new VerificationReadback{Adapter=adapter,Timing=mode,Differences=Backend.Differences(profile.Desired(mode),live)};
            if(!established&&result.Matches){
                result.InitialBinding=ManualProfileRules.Bind(prior,adapter,hash,mode);
                result.InitialBinding.NeedsVerification=false;
                result.InitialBinding.PauseReason="Profile verified. Switch automatic recovery on when ready.";
            }
            return result;
        }
    }
    internal sealed class Adapter {
        public string Name,Pnp,Driver; public int Index;
    }
    internal static class Backend {
        static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        static string Model(string name){var m=Regex.Match(name??"",@"\bRX\s*([67][0-9]{3})\s*(XTX|XT|GRE)?\b",RegexOptions.IgnoreCase);return m.Success?m.Groups[1].Value+(m.Groups[2].Value??"").ToUpperInvariant():null;}
        public static Dictionary<string,string> ParseKV(string output) {
            var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(Match m in Regex.Matches(output,@"(?m)(?:^|[ \t])([a-zA-Z][a-zA-Z0-9_]*)\s*=\s*([^\s\r\n]+)")) { string k=m.Groups[1].Value,v=m.Groups[2].Value.Trim();if(map.ContainsKey(k)&&map[k]!=v)throw new InvalidDataException("Conflicting engine result for "+k);map[k]=v; }return map;
        }
        public static Adapter Resolve(Profile profile,Settings cfg,bool allowDriverChange=false) {
            if(!File.Exists(Util.Engine))throw new FileNotFoundException("ADLX engine is not installed. Rerun Install.cmd.");
            if(cfg!=null&&(!Eq(Util.FileHash(Util.Engine),cfg.EngineHash)))throw new InvalidOperationException("ADLX engine changed. Verify profile again before arming.");
            var matches=new List<Adapter>(); using(var q=new ManagementObjectSearcher("SELECT Name,PNPDeviceID,DriverVersion FROM Win32_VideoController"))using(var rows=q.Get())foreach(ManagementObject r in rows){using(r){string id=Convert.ToString(r["PNPDeviceID"]),name=Convert.ToString(r["Name"]); if(Regex.IsMatch(id,@"^PCI\\VEN_1002&DEV_"+profile.Device+@"(?:&|\\)",RegexOptions.IgnoreCase)&&Regex.IsMatch(id,@"&REV_"+profile.Revision+@"(?:&|\\|$)",RegexOptions.IgnoreCase))matches.Add(new Adapter {Name=name,Pnp=id,Driver=Convert.ToString(r["DriverVersion"])});}}
            if(matches.Count!=1)throw new InvalidOperationException("Exactly one physical GPU must match XML device/revision. Found "+matches.Count+". Refusing to guess.");
            var a=matches[0]; var model=Model(a.Name); if(model==null)throw new InvalidOperationException("This version supports the absolute-value RX 6000/7000 tuning schema. RX 9000 XML profiles require separate offset validation.");
            if(cfg!=null&&(!Eq(a.Pnp,cfg.PnpId)||(!allowDriverChange&&!Eq(a.Driver,cfg.DriverVersion))||!Eq(a.Name,cfg.GpuName)))throw new InvalidOperationException("GPU identity or driver version changed. Re-export and verify before arming.");
            var list=Util.Exec(Util.Engine,new[]{"-gpus"},15); var indices=new List<int>(); foreach(Match m in Regex.Matches(list,@"(?im)^\s*gpu(\d+)=(.+)$")){if(Model(m.Groups[2].Value)==model)indices.Add(Int32.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture));}
            if(indices.Count!=1)throw new InvalidOperationException("ADLX GPU listing does not uniquely match Windows GPU: "+a.Name+". Engine output: "+list.Trim()); a.Index=indices[0];return a;
        }
        public static Dictionary<string,string> Read(Adapter a) { return ParseKV(Util.Exec(Util.Engine,new[]{"-get","gpu="+a.Index},20)); }
        public static List<string> Differences(Dictionary<string,string> expected,Dictionary<string,string> current) {
            var diffs=new List<string>();foreach(var kv in expected){string actual;if(!current.TryGetValue(kv.Key,out actual))throw new InvalidOperationException("Engine did not return "+kv.Key+". Refusing an unverified write; rerun setup or report the engine output."); if(kv.Key=="memtiming"){if(!Eq(actual,"fast")&&!Eq(actual,"default"))throw new InvalidOperationException("Unrecognized active memory timing; no tuning write.");if(!Eq(actual,kv.Value))diffs.Add(kv.Key+": "+actual+" → "+kv.Value);}else{int v;if(!Int32.TryParse(actual,NumberStyles.Integer,CultureInfo.InvariantCulture,out v))throw new InvalidOperationException("Unexpected engine value for "+kv.Key+": "+actual);if(v!=Int32.Parse(kv.Value,CultureInfo.InvariantCulture))diffs.Add(kv.Key+": "+actual+" → "+kv.Value);}}
            return diffs;
        }
        public static void RequireTelemetry(Adapter a) { var m=ParseKV(Util.Exec(Util.Engine,new[]{"-monitor","gpu="+a.Index},15));string v;double t;if(!m.TryGetValue("hotspot",out v)||!Double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out t)||Double.IsNaN(t)||Double.IsInfinity(t)||t<0||t>150)throw new InvalidOperationException("No valid hotspot reading; recovery paused.");if(t>90)throw new InvalidOperationException("Hotspot is "+t.ToString(CultureInfo.InvariantCulture)+" °C. Recovery paused above 90 °C."); }
        public static void Apply(Adapter a,Dictionary<string,string> expected) { var args=new List<string>{"-set","gpu="+a.Index};foreach(var key in new[]{"coremin","core","volt","vram","memtiming","power"})if(expected.ContainsKey(key))args.Add(key+"="+expected[key]); Util.Log("ADLX command: "+String.Join(" ",args));string output=Util.Exec(Util.Engine,args,40);Util.Log("Engine: "+output.Trim()); }
    }
    // All installation checks are read-only and only run at scheduled GPU checks.
    // A detected install/driver transition requires a full quiet window before
    // any ADLX write. This is a best-effort interlock, not a Windows installer lock.
    internal sealed class DriverUpdateDeferredException : Exception {
        internal DriverUpdateDeferredException(string reason):base(reason){}
    }
    internal sealed class DriverQuietGate {
        internal const int RetryMs=15000, QuietMs=60000;
        bool holding; long quietSince=-1; string observed;
        internal bool Ready(string installed,string bound,bool blocked,long now) {
            if(blocked||String.IsNullOrEmpty(installed)){holding=true;quietSince=-1;observed=null;return false;}
            if(!holding&&!String.Equals(installed,bound,StringComparison.OrdinalIgnoreCase)&&!String.Equals(installed,observed,StringComparison.OrdinalIgnoreCase)){
                holding=true;quietSince=-1;
            }
            if(!holding){observed=installed;return true;}
            if(quietSince<0||!String.Equals(observed,installed,StringComparison.OrdinalIgnoreCase)){observed=installed;quietSince=now;return false;}
            if(now-quietSince<QuietMs)return false;
            holding=false;return true;
        }
    }
    internal sealed class DriverGuard {
        // Query only the exact verified Radeon PCI device. Do not consult the
        // system-wide pending-device-installation flag, which includes unrelated
        // Intel/NVIDIA/peripheral drivers.
        [System.Runtime.InteropServices.DllImport("cfgmgr32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
        static extern uint CM_Locate_DevNodeW(out uint deviceInstance,string deviceId,uint flags);
        [System.Runtime.InteropServices.DllImport("cfgmgr32.dll",ExactSpelling=true)]
        static extern uint CM_Get_DevNode_Status(out uint status,out uint problem,uint deviceInstance,uint flags);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct DevicePropertyKey { public Guid FormatId; public uint PropertyId; }
        [System.Runtime.InteropServices.DllImport("cfgmgr32.dll",ExactSpelling=true)]
        static extern uint CM_Get_DevNode_PropertyW(uint deviceInstance,ref DevicePropertyKey key,out uint propertyType,out uint propertyValue,ref uint propertySize,uint flags);
        const uint DnStarted=0x00000008,DnHasProblem=0x00000400,DnWillBeRemoved=0x00040000;
        const uint CmSuccess=0,CmNoSuchValue=0x00000025,DevPropTypeUInt32=0x00000007;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly DriverQuietGate gate=new DriverQuietGate();
        internal static bool InstallerName(string name,string path){
            name=(name??"").ToLowerInvariant();
            if(new[]{"amdsoftwareinstaller","amdinstallmanager","amdcleanuputility","amd_cleanup_utility","amddriverinstaller","radeonsoftwareinstaller","radeoninstaller"}.Contains(name))return true;
            if(name=="amd-software-adrenalin-edition"||name.StartsWith("amd-software-adrenalin-edition-",StringComparison.Ordinal))return true;
            // Generic install executable names are not evidence by themselves.
            return (name=="setup"||name=="install"||name=="installmanagerapp")
                &&Regex.IsMatch(path??"",@"(?i)(?:^|[\\/])(?:AMD|AMD Software|AMDSoftware|Radeon Software)(?:[\\/]|$)");
        }
        static string AmdInstallationActivity(){
            var processes=Process.GetProcesses();
            try{foreach(var process in processes){
                try{
                    string name=process.ProcessName;
                    string path=null;
                    if(String.Equals(name,"setup",StringComparison.OrdinalIgnoreCase)||String.Equals(name,"install",StringComparison.OrdinalIgnoreCase)||String.Equals(name,"installmanagerapp",StringComparison.OrdinalIgnoreCase)){
                        try{path=process.MainModule.FileName;}catch{}
                    }
                    if(InstallerName(name,path))return "AMD installer or cleanup utility is running.";
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }}finally{foreach(var process in processes)process.Dispose();}
            return null;
        }
        internal static string DeviceStatusReason(uint status,uint? installState){
            if((status&DnWillBeRemoved)!=0)return "The verified Radeon GPU is being removed or reinitialized.";
            if((status&DnStarted)==0||(status&DnHasProblem)!=0)return "The verified Radeon GPU is not started or reports a device problem.";
            if(installState.HasValue&&installState.Value!=0)return "Installation of the verified Radeon GPU is not complete.";
            return null;
        }
        static string RadeonDeviceActivity(string pnpId){
            // Do not accidentally query the root device if the saved ID is empty.
            if(String.IsNullOrEmpty(pnpId)||!pnpId.StartsWith(@"PCI\VEN_1002&",StringComparison.OrdinalIgnoreCase))return "Verified Radeon device identity is unavailable.";
            uint instance,status,problem;
            if(CM_Locate_DevNodeW(out instance,pnpId,0)!=CmSuccess)return "Waiting for the verified Radeon GPU device.";
            if(CM_Get_DevNode_Status(out status,out problem,instance,0)!=CmSuccess)return "Radeon GPU device status is unavailable.";
            var reason=DeviceStatusReason(status,null);
            if(reason!=null)return reason;
            // DEVPKEY_Device_InstallState. Some healthy devices omit this
            // optional property; use their native status and WMI readiness.
            var installKey=new DevicePropertyKey{FormatId=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),PropertyId=36};
            uint type,value,size=4;
            uint result=CM_Get_DevNode_PropertyW(instance,ref installKey,out type,out value,ref size,0);
            if(result==CmNoSuchValue)return null;
            if(result!=CmSuccess||type!=DevPropTypeUInt32||size!=4)return "Radeon GPU installation status is unavailable.";
            return DeviceStatusReason(status,value);
        }
        static string InstallationActivity(Settings cfg){
            return AmdInstallationActivity()??RadeonDeviceActivity(cfg.PnpId);
        }
        internal string Check(Settings cfg){
            string version=null,blocked=null;
            try{
                blocked=InstallationActivity(cfg);
                if(blocked==null){
                    using(var search=new ManagementObjectSearcher("SELECT PNPDeviceID,DriverVersion,ConfigManagerErrorCode FROM Win32_VideoController"))
                    using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){
                        if(!String.Equals(Convert.ToString(row["PNPDeviceID"]),cfg.PnpId,StringComparison.OrdinalIgnoreCase))continue;
                        if(row["ConfigManagerErrorCode"]==null||Convert.ToUInt32(row["ConfigManagerErrorCode"])!=0){blocked="The verified GPU is not ready.";break;}
                        version=Convert.ToString(row["DriverVersion"]);break;
                    }
                    if(String.IsNullOrEmpty(version)&&blocked==null)blocked="Waiting for the verified GPU and its driver.";
                }
            }catch(Exception ex){blocked="Driver installation/readiness check unavailable: "+ex.Message;}
            if(!gate.Ready(version,cfg.DriverVersion,blocked!=null,clock.ElapsedMilliseconds))
                throw new DriverUpdateDeferredException(blocked??"Waiting for 60 seconds of stable driver readiness.");
            return version;
        }
        internal void RequireSame(Settings cfg,Adapter adapter){
            string current=Check(cfg);
            if(!String.Equals(current,adapter.Driver,StringComparison.OrdinalIgnoreCase)){
                gate.Ready(null,cfg.DriverVersion,true,clock.ElapsedMilliseconds);
                throw new DriverUpdateDeferredException("Display driver changed during readback; waiting for it to stabilize.");
            }
        }
        internal void RequireInstallIdle(Settings cfg,Adapter adapter){
            // Revalidate the exact driver version after the persisted write marker.
            RequireSame(cfg,adapter);
            string blocked;try{blocked=InstallationActivity(cfg);}catch(Exception ex){blocked="Installation status unavailable: "+ex.Message;}
            if(blocked!=null){gate.Ready(null,cfg.DriverVersion,true,clock.ElapsedMilliseconds);throw new DriverUpdateDeferredException(blocked);}
        }
        internal Dictionary<string,string> Read(Profile profile,Settings cfg,out Adapter adapter){
            Check(cfg);try{adapter=Backend.Resolve(profile,cfg,true);RequireSame(cfg,adapter);
            var live=Backend.Read(adapter);RequireSame(cfg,adapter);return live;}catch(DriverUpdateDeferredException){throw;}catch{Check(cfg);throw;}
        }
    }
    // One in-memory schedule per process. Monotonic deadlines are the source
    // of truth for both the engine timers and the dashboard countdowns.
    internal sealed class SessionSchedule {
        internal const int StartupDelayMs=90000;
        internal long StartupDeadline {get;private set;}
        internal long PollDeadline {get;private set;}
        internal bool StartupComplete {get;private set;}
        internal bool StartupChecking {get;private set;}
        internal bool StartupRestorePending {get;private set;}
        internal SessionSchedule(){StartupDeadline=PollDeadline=-1;}
        internal bool BeginStartup(long now){
            if(StartupComplete||StartupChecking||StartupDeadline>=0)return false;
            StartupDeadline=now+StartupDelayMs;return true;
        }
        internal bool BeginStartupCheck(){
            if(StartupComplete||StartupDeadline<0)return false;
            StartupDeadline=-1;StartupChecking=true;return true;
        }
        // A successful read-only startup check that needs restoration must
        // start a *new* one-minute deadline, even if Check Now shortened the
        // previous initialization timer. Keep startup incomplete until the
        // final readback/restore finishes. Never start ordinary polling yet.
        internal long DeferStartupRestore(long now){
            if(!StartupChecking||StartupComplete||StartupRestorePending)throw new InvalidOperationException("Startup restore requires a completed read-only startup check.");
            StartupRestorePending=true;return now+PollRules.RecoveryDelayMs;
        }
        internal void FinishStartup(bool success){
            if(StartupChecking&&success)StartupComplete=true;
            StartupChecking=false;StartupRestorePending=false;StartupDeadline=-1;
        }
        internal void RequeueStartup(long now){if(StartupChecking&&!StartupComplete){StartupChecking=false;StartupRestorePending=false;StartupDeadline=now;}}
        // If fault diagnostics finish without a reset, resume the original
        // read-only startup check when it was interrupted. Never invent a
        // restore timer or allow ordinary polling before startup completes.
        internal long ResumeStartupAfterFault(long now){
            if(StartupComplete)return -1;
            RequeueStartup(now);
            if(StartupDeadline<0)BeginStartup(now);
            return Math.Max(now,StartupDeadline);
        }
        internal void CancelStartup(){StartupDeadline=-1;StartupChecking=false;StartupRestorePending=false;}
        internal void Reset(){StartupComplete=false;StartupChecking=false;StartupRestorePending=false;StartupDeadline=-1;PollDeadline=-1;}
        internal bool CanPoll(bool armed,bool verified,bool watcher,bool pending,bool busy,bool closing){
            return StartupComplete&&PollRules.CanPoll(armed,verified,watcher,pending,busy,closing);
        }
        // During a manual read-only verification, leave the monotonic poll
        // deadline intact while suspending the actual engine-start timer.
        // A new fault, pause or unavailable monitor still cancels it normally.
        internal bool KeepPollForVerification(bool verifying,bool armed,bool verified,bool watcher,bool pending,bool closing){
            return verifying&&PollDeadline>=0&&CanPoll(armed,verified,watcher,pending,false,closing);
        }
        internal void StartPoll(long now){if(StartupComplete&&PollDeadline<0)PollDeadline=now+PollRules.IntervalMs;}
        internal void StopPoll(){PollDeadline=-1;}
        internal void ShortenStartup(long now){StartupDeadline=CountdownAdvance.Shorten(StartupDeadline,now);}
        internal void ShortenPoll(long now){PollDeadline=CountdownAdvance.Shorten(PollDeadline,now);}
        internal static long Remaining(long deadline,long now){return deadline<0?0:Math.Max(0,deadline-now);}
    }
    // Manual advance shortens only an existing deadline. It never creates
    // a timer, extends a nearly expired one, starts an engine command or
    // overrides the driver-update interlock.
    internal static class CountdownAdvance {
        internal static bool IsRestoreTimer(long deadline,bool updateHold,bool faultActive,bool faultFinal,bool startupPending,bool silentPending){
            return deadline>=0&&!updateHold&&(faultActive?faultFinal:silentPending||!startupPending);
        }
        internal static long Shorten(long deadline,long now){return deadline<0?deadline:Math.Min(deadline,now+1000);}
        internal static bool Available(bool armed,bool verified,bool watcher,bool busy,bool updateHold,long deadline,long now){
            return armed&&verified&&watcher&&!busy&&!updateHold&&deadline>now+1000;
        }
        internal static bool SameFault(long requestEpoch,long requestFault,long currentEpoch,long latestFault){
            return requestEpoch>=0&&requestEpoch==currentEpoch&&requestFault==latestFault;
        }
    }
    internal enum PollKind { Matches, KnownStock, LikelyReset, OtherChange }
    internal sealed class PollObservation {
        public PollKind Kind; public string Signature, Details;
        public bool CanRecover {get{return Kind==PollKind.KnownStock||Kind==PollKind.LikelyReset;}}
    }
    internal static class PollRules {
        internal const int IntervalMs=600000, RecoveryDelayMs=60000;
        internal static bool CanPoll(bool armed,bool verified,bool watcher,bool pending,bool busy,bool closing){
            return armed&&verified&&watcher&&!pending&&!busy&&!closing;
        }
        internal static bool CanRestore(PollObservation current,string expectedSignature){
            return current!=null&&current.CanRecover&&!String.IsNullOrEmpty(expectedSignature)&&current.Signature==expectedSignature;
        }
        internal static bool TweakReady(Settings cfg){return cfg!=null&&cfg.AdvancedEnabled&&!String.IsNullOrEmpty(cfg.StockSignature);}
        internal static bool WantsRestore(Settings cfg,PollObservation current){
            if(cfg==null||current==null||current.Kind==PollKind.Matches)return false;
            if(!cfg.TweakMode)return true;
            // Tweak Mode fails closed if the learned baseline is missing.
            return TweakReady(cfg)&&current.Kind==PollKind.KnownStock&&current.Signature==cfg.StockSignature;
        }
        internal static bool CanRestoreForMode(Settings cfg,PollObservation current,string expectedSignature){
            return WantsRestore(cfg,current)&&!String.IsNullOrEmpty(expectedSignature)&&current.Signature==expectedSignature;
        }
        // Only keys the verified XML owns. Include all of them in a deterministic
        // signature; normalize signed integers and case, never use telemetry.
        internal static string Signature(Dictionary<string,string> desired,Dictionary<string,string> live){
            Backend.Differences(desired,live); // reject missing/malformed values
            return String.Join(";",desired.Keys.OrderBy(k=>k,StringComparer.Ordinal).Select(k=>k+"="+
                (k=="memtiming"?live[k].Trim().ToLowerInvariant():Int32.Parse(live[k],CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture))));
        }
        internal static PollObservation Observe(Dictionary<string,string> desired,Dictionary<string,string> live,string stock){
            var diffs=Backend.Differences(desired,live);
            var o=new PollObservation{Signature=Signature(desired,live),Details=String.Join(", ",diffs),Kind=PollKind.OtherChange};
            if(diffs.Count==0){o.Kind=PollKind.Matches;return o;}
            if(!String.IsNullOrEmpty(stock)){
                if(o.Signature==stock)o.Kind=PollKind.KnownStock;
                return o; // exact baseline takes precedence over heuristic
            }
            // No per-card defaults are hardcoded. Only infer a reset if TWO
            // independent known stock indicators revert together AND at least
            // one configured numeric clock/voltage setting also changed.
            string v;
            bool power=desired.TryGetValue("power",out v)&&Int32.Parse(v,CultureInfo.InvariantCulture)!=0&&Int32.Parse(live["power"],CultureInfo.InvariantCulture)==0;
            bool memory=desired.TryGetValue("memtiming",out v)&&String.Equals(v,"fast",StringComparison.OrdinalIgnoreCase)&&String.Equals(live["memtiming"],"default",StringComparison.OrdinalIgnoreCase);
            bool clock=new[]{"coremin","core","volt","vram"}.Any(k=>desired.ContainsKey(k)&&Int32.Parse(live[k],CultureInfo.InvariantCulture)!=Int32.Parse(desired[k],CultureInfo.InvariantCulture));
            if(power&&memory&&clock)o.Kind=PollKind.LikelyReset;
            return o;
        }
        internal static PollObservation ObserveDriver(Dictionary<string,string> desired,Dictionary<string,string> live,Settings cfg,string driver){
            var observation=Observe(desired,live,cfg.StockSignature);
            // Driver updates can change the stock frequencies. The old exact
            // fingerprint remains valid evidence; otherwise require the
            // independent conservative reset pattern for the new driver.
            if(!cfg.TweakMode&&observation.Kind==PollKind.OtherChange&&!String.Equals(cfg.DriverVersion,driver,StringComparison.OrdinalIgnoreCase))
                return Observe(desired,live,null);
            return observation;
        }
        internal static string CaptureStock(Dictionary<string,string> desired,Dictionary<string,string> live){
            if(Backend.Differences(desired,live).Count==0)throw new InvalidOperationException("The active values still match the imported profile. Select Default in Adrenalin before capturing stock values.");
            string v;
            if(desired.ContainsKey("power")&&live.TryGetValue("power",out v)&&Int32.Parse(v,CultureInfo.InvariantCulture)!=0)throw new InvalidOperationException("Power limit is not at 0%. Select Default in Adrenalin first.");
            if(desired.ContainsKey("memtiming")&&live.TryGetValue("memtiming",out v)&&!String.Equals(v,"default",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Memory timing is not Default. Select Default in Adrenalin first.");
            return Signature(desired,live);
        }
        internal static bool SameBinding(Settings before,Settings after){
            return before!=null&&after!=null&&!String.IsNullOrEmpty(before.StockSignature)
                &&before.ProfileHash==after.ProfileHash&&before.Timing==after.Timing
                &&String.Equals(before.EngineHash,after.EngineHash,StringComparison.OrdinalIgnoreCase)
                &&String.Equals(before.PnpId,after.PnpId,StringComparison.OrdinalIgnoreCase)
                &&String.Equals(before.DriverVersion,after.DriverVersion,StringComparison.OrdinalIgnoreCase);
        }
    }
    // WER often emits a burst of reports for one TDR. Coalesce before the
    // bounded UI inbox; preserve a later AMD attribution and every System TDR.
    internal sealed class FaultBurstGate {
        readonly object gate=new object();
        long lastWer=-1;bool lastAttributed;
        internal bool Accept(bool system,bool attributed,long now){
            if(system)return true;
            lock(gate){
                if(lastWer>=0&&now-lastWer<15000&&(!attributed||lastAttributed))return false;
                lastWer=now;lastAttributed=attributed;return true;
            }
        }
    }
    internal sealed class FaultSequence {
        internal const int ProbeCount=5, ProbeIntervalMs=15000;
        internal bool Active {get;private set;}
        internal bool Attributed {get;private set;}
        internal int Completed {get;private set;}
        internal int Generation {get;private set;}
        internal long Started {get;private set;}
        internal long FinalDeadline {get;private set;}
        internal bool FinalWait {get{return Active&&FinalDeadline>=0;}}
        internal long NextDeadline {get{return !Active?-1:FinalWait?FinalDeadline:Started+(long)Completed*ProbeIntervalMs;}}
        // Returns true for a new sequence. A clearly new System TDR after
        // the initial burst restarts the probes; WER reports merge.
        internal bool Signal(long now,bool attributed,bool direct){
            if(!Active||(direct&&now-Started>=ProbeIntervalMs)){
                Active=true;Attributed=attributed;Started=now;Completed=0;FinalDeadline=-1;Generation++;return true;
            }
            Attributed=Attributed||attributed;
            if(FinalWait)ExtendFinal(now+PollRules.RecoveryDelayMs);
            return false;
        }
        internal bool FinishProbe(int generation,long now,bool restoreEligible=false){
            if(!Active||FinalWait||generation!=Generation)return false;
            Completed++;
            // Only a positively observed, mode-eligible mismatch can start
            // restoration. Five probes without one end the fault sequence.
            if(restoreEligible)FinalDeadline=now+PollRules.RecoveryDelayMs;
            else if(Completed>=ProbeCount)Clear();
            return true;
        }
        internal void ExtendFinal(long deadline){if(FinalWait)FinalDeadline=Math.Max(FinalDeadline,deadline);}
        internal void Clear(){Active=false;Attributed=false;Completed=0;FinalDeadline=-1;Generation++;}
    }
    internal static class Faults {
        public static bool IsAmd(string s){return Regex.IsMatch(s??"",@"(?i)(?<![a-z0-9])(?:amdwddmg|amduw\d+g|amdkmdag|amdkmdap|atikmdag|atikmpag|amdfendr|amd_watchdog)(?![a-z0-9])");}
        public static bool IsTimeout(string log,string provider,int id,string xml){
            if(log=="System"&&id==4101&&String.Equals(provider,"Display",StringComparison.OrdinalIgnoreCase))return true;
            if(log!="Application"||id!=1001||!String.Equals(provider,"Windows Error Reporting",StringComparison.OrdinalIgnoreCase))return false;
            try{var doc=Util.Xml(Encoding.UTF8.GetBytes(xml));var data=doc.Descendants().Where(x=>x.Name.LocalName=="Data").ToList();
                bool live=data.Any(x=>String.Equals(x.Value.Trim(),"LiveKernelEvent",StringComparison.OrdinalIgnoreCase));bool code=data.Any(x=>String.Equals((string)x.Attribute("Name"),"P1",StringComparison.OrdinalIgnoreCase)&&(x.Value.Trim()=="141"||x.Value.Trim()=="117"||String.Equals(x.Value.Trim(),"0x141",StringComparison.OrdinalIgnoreCase)||String.Equals(x.Value.Trim(),"0x117",StringComparison.OrdinalIgnoreCase)));
                return live&&code;
            }catch{return false;}
        }
        public static bool Match(string log,string provider,int id,string xml){return IsAmd(xml)&&IsTimeout(log,provider,id,xml);}
        public static bool Cooldown(long lastTicks,DateTime utc){if(lastTicks<=0)return false;return utc.Ticks<lastTicks||utc.Ticks-lastTicks<TimeSpan.FromMinutes(10).Ticks;}
    }
}
