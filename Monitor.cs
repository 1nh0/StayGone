using System.Security.AccessControl;
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Text;

[assembly: System.Reflection.AssemblyVersion("4.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("4.0.0.0")]

partial class MonitorWindow : Form {
    static readonly string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string[] roots=new[]{local,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}.Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    readonly RegistryKey prefs=Registry.CurrentUser.CreateSubKey(@"Software\StayGone");
    readonly NotifyIcon tray=new NotifyIcon{Icon=Ui.AppIcon(),Text="StayGone",Visible=true};
    readonly ListBox history=new ListBox{BorderStyle=BorderStyle.None,HorizontalScrollbar=true,IntegralHeight=false};
    readonly Timer clock=new Timer{Interval=60000};
    readonly string[] found={"Checking","Checking"};
    readonly CheckBox[] auto=new CheckBox[2];
    readonly FlatButton[] retry=new FlatButton[2];
    readonly string[] names={"Microsoft Edge","OneDrive"};
    bool busy,quit;
    readonly string[] policyText={"Microsoft Edge","OneDrive"};
    readonly string[] policyDetail=new string[2];
    readonly bool[] lostApp=new bool[2];
    readonly bool[] policyActive=new bool[2];
    readonly int[] modeOf=new int[2]; // 0 monitor, 1 protect, 2 strict, -1 policy set elsewhere
    readonly bool[] protectedApp=new bool[2];
    static string PolicyPath(int i){
        return i==0?@"SOFTWARE\Policies\Microsoft\EdgeUpdate":@"SOFTWARE\Policies\Microsoft\Windows\OneDrive";
    }
    static string PolicyName(int i){
        return i==0?"Install{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062}":"DisableFileSyncNGSC";
    }
    static RegistryKey Machine(){
        return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,Environment.Is64BitOperatingSystem?RegistryView.Registry64:RegistryView.Registry32);
    }
    readonly CheckBox[] repair=new CheckBox[2];
    readonly bool[] strict=new bool[2];
    readonly bool[] pending=new bool[2];
    readonly string[] last=new string[2];
    readonly Timer watch=new Timer{Interval=2000};
    void RefreshPolicy(int i){
        using(var hive=Machine())
        using(var owner=hive.OpenSubKey(Store))
        using(var key=hive.OpenSubKey(PolicyPath(i))){
            string name=PolicyName(i);
            object current=key==null?null:key.GetValue(name);
            bool ours=owner!=null && object.Equals(owner.GetValue(name),1);
            bool active=object.Equals(current,i);
            strict[i]=owner!=null && owner.GetValue(i==0?"EdgeBefore":"RunData")!=null;
            protectedApp[i]=ours||active||strict[i];
            string state=ours?(active?"policy set":"policy changed"):current==null?"monitoring":"external policy";
            bool lost=ours&&!active;
            bool canRepair=lost && current==null;
            if(strict[i]){
                if(i==0){
                    string path=EdgeFile();
                    string acl=File.Exists(path)?Dacl(File.GetAccessControl(path,AccessControlSections.Access)):null;
                    bool match=acl!=null&&acl==(string)owner.GetValue("EdgeAfter")&&path==(string)owner.GetValue("EdgePath");
                    state+=match?" | interactive execution deny set":" | execution rule missing or changed";
                    lost|=!match;
                    canRepair|=!match && acl!=null && acl==(string)owner.GetValue("EdgeBefore");
                }else{
                    string file=DefaultFile();
                    long stamp=File.GetLastWriteTimeUtc(file).Ticks;
                    bool changed=stamp!=(long)owner.GetValue("RunStamp",0L);
                    state+=changed?" | profile changed or inaccessible, verify startup":" | startup removed at last check";
                    lost|=changed;
                }
            }
            policyText[i]=names[i]+"   /   "+state;
            policyDetail[i]=state.Replace(" | ",", ");
            lostApp[i]=lost;
            policyActive[i]=active;
            modeOf[i]=strict[i]?2:ours?1:current!=null?-1:0;
            if(last[i]!=state){
                TraceLine(name+" = "+(current??"unset")+" | "+state);
                if(last[i]!=null && !lost)Log(names[i]+" protection changed: "+state,true);
                last[i]=state;
            }
            if(lost && (int)prefs.GetValue("Lost"+i,0)==0){
                Log(names[i]+" protection changed. Review it in Overview.",true);
                pending[i]=repair[i].Checked && canRepair;
            }
            if(!lost)pending[i]=false;
            if((int)prefs.GetValue("Lost"+i,0)!=(lost?1:0))prefs.SetValue("Lost"+i,lost?1:0);
        }
    }
    [System.Runtime.InteropServices.DllImport("advapi32.dll")]
    static extern int RegNotifyChangeKeyValue(Microsoft.Win32.SafeHandles.SafeRegistryHandle key,
        bool subtree,int filter,Microsoft.Win32.SafeHandles.SafeWaitHandle signal,bool async);
    readonly System.Threading.AutoResetEvent policyEvent=new System.Threading.AutoResetEvent(false);
    RegistryKey policyRoot;
    System.Threading.RegisteredWaitHandle subscription;
    bool Arm(){
        return RegNotifyChangeKeyValue(policyRoot.Handle,true,5,policyEvent.SafeWaitHandle,true)==0;
    }
    void Subscribe(){
        try{
            using(var hive=Machine())policyRoot=hive.OpenSubKey(@"SOFTWARE\Policies");
            if(policyRoot==null||!Arm())throw new IOException("Registry notifications unavailable.");
            subscription=System.Threading.ThreadPool.RegisterWaitForSingleObject(policyEvent,delegate(object state,bool timeout){
                try{
                    BeginInvoke(new Action(delegate{
                        if(IsDisposed||Disposing)return;
                        if(!Arm())TraceLine("Registry subscription ended. Polling continues.");
                        Watch();
                    }));
                }catch(InvalidOperationException){}
            },null,-1,false);
            TraceLine("Policy notifications enabled. Two-second verification timer active.");
        }catch(Exception ex){TraceLine(ex.Message+" Using polling.");}
        FormClosed+=delegate{
            if(subscription!=null)subscription.Unregister(null);
            if(policyRoot!=null)policyRoot.Dispose();
            policyEvent.Dispose();
        };
    }
    void Watch(){
        if(busy)return;
        for(int i=0;i<2;i++){
            try{
                RefreshPolicy(i);
                auto[i].Enabled=!protectedApp[i];
                if(pending[i] && repair[i].Checked){
                    pending[i]=false;ApplyPolicy(i,strict[i]?2:1,true);return;
                }
            }catch(Exception ex){
                if(policyText[i]!=ex.Message)Log(names[i]+" protection read failed: "+ex.Message,true);
                policyText[i]=policyDetail[i]=ex.Message;lostApp[i]=true;auto[i].Enabled=false;
            }
        }
        RefreshOverview();
    }
    async void ApplyPolicy(int i,int mode,bool automatic=false){
        if(busy)return;
        string arg=i==2?"/restore":mode==3?"/verify1":(mode==2?"/strict":mode==1?"/protect":"/allow")+i;
        string label=i==2?"Restore all":names[i]+" "+(mode==3?"startup check":modeNames[mode]);
        string prompt=i==2?"Restore both apps' saved restrictions and disable automatic removal and repair?":
            mode==3?"Check the default profile startup entry with administrator access?":
            mode==0?"Restore saved settings for "+names[i]+" and leave automatic removal off?":
            (i==0?"Request the Edge installation policy for managed devices.":"Disable OneDrive sync for all users. Confirm files are backed up.")+
            (mode==2?(i==0?" Also deny interactive launches of the machine Edge executable. Links may fail. Close Edge first.":
            " Also remove OneDriveSetup from the default profile for future accounts."):" This also restores any Strict change for this app.");
        if(!automatic && MessageBox.Show(prompt,"StayGone 4.0 experimental",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        busy=true;SetActions(false);
        try{
            if(mode!=3)for(int j=0;j<2;j++)if(i==2||i==j){
                auto[j].Enabled=false;auto[j].Checked=false;prefs.SetValue("Auto"+j,0);
                if(mode==0)repair[j].Checked=false;
                pending[j]=false;
            }
            TraceLine("Requesting elevation "+arg+" automatic="+automatic);
            using(var proc=Process.Start(new ProcessStartInfo(Application.ExecutablePath,arg){UseShellExecute=true,Verb="runas"})){
                await Task.Run(()=>proc.WaitForExit());
                TraceLine(arg+" exit "+proc.ExitCode);
                if(proc.ExitCode!=0)throw new Exception("Check incomplete. Review Overview and saved settings.");
            }
            Log(mode==3?"OneDriveSetup absent in default profile at verification.":label+" completed. External settings preserved.",false);
        }catch(Exception ex){Log(label+" did not finish. "+ex.Message,true);}
        finally{busy=false;SetActions(true);Scan(-1,"policy review");}
    }
    [STAThread] static void Main(string[] args) {
        if(args.Length==1 && new[]{"/restore","/strict0","/strict1","/protect0","/protect1","/allow0","/allow1","/verify1"}.Contains(args[0])){
            Environment.ExitCode=Helper(args[0]);return;
        }
        using(var mutex=new System.Threading.Mutex(false,@"Local\StayGone.Desktop")) {
            if(!mutex.WaitOne(0,true)){MessageBox.Show("StayGone is already running. Open it from the notification area.");return;}
            PrepareDisplay();
            Application.EnableVisualStyles();
            Application.Run(new MonitorWindow(args.Contains("/tray")));
        }
    }
    void Quit(){if(busy){MessageBox.Show("Wait for the current check to finish.");return;}quit=true;Close();}
    void Reveal(){Show();WindowState=FormWindowState.Normal;Activate();}
    void Log(string message,bool alert){
        TraceLine((alert?"Tray alert requested: ":"Activity: ")+message);
        history.Items.Insert(0,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"   "+message);
        while(history.Items.Count>100)history.Items.RemoveAt(100);
        prefs.SetValue("History",history.Items.Cast<string>().ToArray(),RegistryValueKind.MultiString);
        ShowRecent();
        if(alert)tray.ShowBalloonTip(10000,"StayGone",message,ToolTipIcon.Warning);
    }
    readonly ListBox debug=new ListBox{BorderStyle=BorderStyle.None,HorizontalScrollbar=true,IntegralHeight=false};
    void TraceLine(string message){
        if(IsDisposed || Disposing)return;
        if(InvokeRequired){BeginInvoke(new Action<string>(TraceLine),message);return;}
        debug.Items.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+"  "+message);
        if(debug.Items.Count>2000)debug.Items.RemoveAt(0);
        debug.TopIndex=Math.Max(0,debug.Items.Count-Math.Max(1,debug.ClientSize.Height/debug.ItemHeight));
    }
    void Inspect(bool edge){
        string process=edge?"msedge":"OneDrive";
        try{
            var list=Process.GetProcessesByName(process);
            TraceLine(process+".exe running processes = "+list.Length);
            foreach(var item in list)item.Dispose();
        }catch(Exception e){TraceLine("Process check failed: "+e.Message);}
        try{
            string subkey=edge?@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\msedge.exe":
                @"SOFTWARE\Policies\Microsoft\Windows\OneDrive";
            string value=edge?"Debugger":"DisableFileSyncNGSC";
            using(var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,Environment.Is64BitOperatingSystem?RegistryView.Registry64:RegistryView.Registry32))
            using(var key=hive.OpenSubKey(subkey)){
                object data=key==null?null:key.GetValue(value);
                TraceLine(process+" machine setting "+value+" = "+(data==null?"unset":edge?"configured":data.ToString()));
            }
        }catch(Exception e){TraceLine("Registry read failed: "+e.Message);}
    }
    string Find(bool edge){
        foreach(string root in roots){
            string path=Path.Combine(root,Rules.Target(edge));
            TraceLine("Checking "+path);
            try{if((File.GetAttributes(path)&FileAttributes.Directory)==0){TraceLine("Found "+path);return path;}}
            catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
            TraceLine("No executable at this location");
        }
        return null;
    }
    async void Scan(int manual,string source="manual"){
        if(busy){TraceLine("Skipped "+source+" scan while busy");return;}
        TraceLine("Scan started: "+source+(manual>=0?" removal of "+names[manual]:""));
        SetActions(false);busy=true;footer="Checking installations...";ShowSubtitle();
        foreach(var b in retry)b.Enabled=false;
        foreach(var c in auto)c.Enabled=false;
        for(int i=0;i<2;i++){
            string key="State"+i,name=names[i];
            try{
                string marker=Guid.NewGuid().ToString("N").Substring(0,8);
                TraceLine("Inspecting "+name+" #"+marker);
                protectedApp[i]=true;
                RefreshPolicy(i);
                Inspect(i==0);
                string path=Find(i==0),prev=(string)prefs.GetValue(key,"Unknown");
                string next=Rules.Next(prev,path!=null,Rules.MayRemove(auto[i].Checked,protectedApp[i]));
                if(next=="Removing" && prev=="Removing")next="Check removal";
                if(manual==i && path!=null)next="Removing";
                prefs.SetValue(key,next);found[i]=next;RefreshOverview();
                TraceLine(name+" auto-remove="+auto[i].Checked+" | "+prev+" -> "+next);
                if(prev=="Absent" && path!=null){
                    try{TraceLine("Return detected at "+path+" version "+FileVersionInfo.GetVersionInfo(path).ProductVersion+" | modified UTC "+File.GetLastWriteTimeUtc(path).ToString("o")+" | installer source unknown");}
                    catch(Exception e){TraceLine(e.Message);}
                    string report=string.Join(Environment.NewLine,debug.Items.Cast<string>().SkipWhile(line=>!line.EndsWith("#"+marker)));
                    prefs.SetValue("Report"+i,report,RegistryValueKind.String);
                    Log(name+" returned."+(next=="Removing"?" Starting removal.":" See Debug log."),true);}
                else if(prev!=next)Log(name+" - "+next,false);
                if(next=="Removing"){
                    string detail;
                    try{detail=await Task.Run(()=>Uninstall(path,i==0));}
                    catch(Exception ex){detail=ex.Message;TraceLine(ex.ToString());}
                    TraceLine("Verifying removal: "+detail);
                    Inspect(i==0);
                    path=Find(i==0);
                    next=path==null?"Absent":"Still present";
                    prefs.SetValue(key,next);found[i]=next;
                    Log(name+" - "+next+". "+detail,path!=null);
                }
            }catch(Exception ex){
                TraceLine(ex.ToString());
                if(found[i]!="Check failed")Log(name+" - "+ex.Message,true);
                found[i]="Check failed";
            }
        }
        for(int i=0;i<2;i++){auto[i].Enabled=!protectedApp[i];retry[i].Enabled=found[i]!="Absent" && found[i]!="Check failed";}
        footer="Checked at "+DateTime.Now.ToShortTimeString()+".";busy=false;SetActions(true);RefreshOverview();TraceLine("Scan complete");RefreshProcesses();RefreshInfrastructure();
    }
    string Uninstall(string path,bool edge){
        bool machine=!path.StartsWith(local+"\\",StringComparison.OrdinalIgnoreCase);
        string dir=Path.GetDirectoryName(path);
        string version=FileVersionInfo.GetVersionInfo(path).ProductVersion;
        TraceLine("Product version "+version+" | scope "+(machine?"machine":"current user"));
        Version parsed;
        if(!Version.TryParse(version,out parsed))throw new Exception("Unknown application version.");
        string setup=Path.Combine(dir,version,edge?@"Installer\setup.exe":"OneDriveSetup.exe");
        TraceLine("Looking for "+setup);
        if(!edge && !File.Exists(setup))setup=Path.Combine(dir,"OneDriveSetup.exe");
        TraceLine("Selected installer path "+setup);
        if(!File.Exists(setup))throw new Exception("Matching uninstaller unavailable.");
        string script="$s=Get-AuthenticodeSignature -LiteralPath '"+setup.Replace("'","''")+"'; if($s.Status -eq 'Valid' -and $s.SignerCertificate.Subject -match '(^|, )O=Microsoft Corporation(,|$)'){exit 0}; exit 1";
        var verify=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script))){UseShellExecute=false,CreateNoWindow=true};
        TraceLine("PowerShell Authenticode check: "+script);
        using(var p=Process.Start(verify)){
            if(!p.WaitForExit(45000))throw new Exception("Signature check timed out.");
            TraceLine("Signature verification exit code "+p.ExitCode);
            if(p.ExitCode!=0)throw new Exception("Could not confirm Microsoft signature.");
        }
        var info=new ProcessStartInfo(setup,Rules.Arguments(edge,machine)){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(setup)};
        if(machine)info.Verb="runas";
        TraceLine("Requesting launch (elevation="+machine+"): \""+setup+"\" "+info.Arguments);
        using(var p=Process.Start(info)){
            if(p!=null)TraceLine("Setup process ID "+p.Id);
            if(p==null||!p.WaitForExit(180000))return "Setup may still be running.";
            TraceLine("Setup exited with "+p.ExitCode+". Waiting up to 10 seconds for file disappearance.");
            for(int n=0;n<10 && File.Exists(path);n++)System.Threading.Thread.Sleep(1000);
            return "Setup exit code "+p.ExitCode+".";
        }
    }
}
