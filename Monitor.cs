using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Text;

class MonitorWindow : Form {
    static readonly string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string[] roots=new[]{local,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}.Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    readonly RegistryKey prefs=Registry.CurrentUser.CreateSubKey(@"Software\StayGone");
    readonly NotifyIcon tray=new NotifyIcon{Icon=SystemIcons.Information,Text="StayGone",Visible=true};
    readonly ListBox history=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,IntegralHeight=false};
    readonly Label footer=new Label{AutoSize=true};
    readonly Timer clock=new Timer{Interval=60000};
    readonly Label[] status=new Label[2];
    readonly CheckBox[] auto=new CheckBox[2];
    readonly Button[] retry=new Button[2];
    readonly string[] names={"Microsoft Edge","OneDrive"};
    bool busy,quit;
    readonly Label[] policyStatus=new Label[2];
    readonly bool[] protectedApp=new bool[2];
    readonly FlowLayoutPanel policies=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
    static string PolicyPath(int i){
        return i==0?@"SOFTWARE\Policies\Microsoft\EdgeUpdate":@"SOFTWARE\Policies\Microsoft\Windows\OneDrive";
    }
    static string PolicyName(int i){
        return i==0?"Install{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062}":"DisableFileSyncNGSC";
    }
    static RegistryKey Machine(){
        return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,Environment.Is64BitOperatingSystem?RegistryView.Registry64:RegistryView.Registry32);
    }
    static int ChangePolicy(int i,bool block){
        try{
            using(var hive=Machine())
            using(var owner=hive.CreateSubKey(@"SOFTWARE\StayGone\Policies"))
            using(var key=hive.CreateSubKey(PolicyPath(i))){
                string name=PolicyName(i);
                object current=key.GetValue(name);
                bool ours=object.Equals(owner.GetValue(name),1);
                if(block){
                    if(current!=null)return 2;
                    owner.SetValue(name,1);
                    try{key.SetValue(name,i);}
                    catch{owner.DeleteValue(name,false);throw;}
                }else{
                    if(!ours)return current==null?0:2;
                    if(object.Equals(current,i))key.DeleteValue(name,false);
                    owner.DeleteValue(name,false);
                    if(current!=null&&!object.Equals(current,i))return 2;
                }
                return 0;
            }
        }catch{return 3;}
    }
    void RefreshPolicy(int i){
        using(var hive=Machine())
        using(var owner=hive.OpenSubKey(@"SOFTWARE\StayGone\Policies"))
        using(var key=hive.OpenSubKey(PolicyPath(i))){
            string name=PolicyName(i);
            object current=key==null?null:key.GetValue(name);
            bool ours=owner!=null && object.Equals(owner.GetValue(name),1);
            bool active=object.Equals(current,i);
            protectedApp[i]=ours||active;
            string state=ours?(active?"StayGone policy set":"Policy missing or changed"):
                current==null?"No policy":active?"External restriction":"External policy";
            policyStatus[i].Text=names[i]+"   /   "+state;
            TraceLine(name+" = "+(current??"unset")+" | "+state);
            if(ours&&!active && (int)prefs.GetValue("Lost"+i,0)==0)
                Log(names[i]+" policy missing or changed. Review Protection.",true);
            prefs.SetValue("Lost"+i,ours&&!active?1:0);
        }
    }
    async void ApplyPolicy(int i,bool block){
        if(busy)return;
        string prompt=block?(i==0?"Request a machine-wide Edge Stable install block through Edge Update? Unmanaged PCs and Windows servicing may ignore it.":
            "Disable OneDrive file sync for all users? This cannot prevent installation. Verify backups and pending uploads first."):
            "Remove StayGone's restriction for "+names[i]+" and leave auto-remove off? External settings will remain.";
        if(MessageBox.Show(prompt,"Protection",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        busy=true;policies.Enabled=false;
        try{
            auto[i].Checked=false;auto[i].Enabled=false;prefs.SetValue("Auto"+i,0);
            string arg=(block?"/block":"/allow")+i;
            TraceLine("Requesting elevation "+arg+" for "+PolicyPath(i)+" / "+PolicyName(i)+"; auto-remove off");
            using(var proc=Process.Start(new ProcessStartInfo(Application.ExecutablePath,arg){UseShellExecute=true,Verb="runas"})){
                await Task.Run(()=>proc.WaitForExit());
                if(proc.ExitCode!=0)throw new Exception(proc.ExitCode==2?"Existing or changed policy preserved.":"Policy change failed.");
            }
            Log(names[i]+(block?" restriction written. Check Live debug.":" StayGone restriction cleared."),false);
        }catch(Exception ex){Log(names[i]+" - "+ex.Message,true);MessageBox.Show(ex.Message);}
        finally{busy=false;policies.Enabled=true;Scan(-1,"policy review");}
    }
    [STAThread] static void Main(string[] args) {
        if(args.Length==1)for(int i=0;i<2;i++){
            if(args[0]=="/block"+i||args[0]=="/allow"+i){
                Environment.ExitCode=ChangePolicy(i,args[0]=="/block"+i);return;
            }
        }
        using(var mutex=new System.Threading.Mutex(false,@"Local\StayGone.Desktop")) {
            if(!mutex.WaitOne(0,true)){MessageBox.Show("StayGone is already running. Open it from the notification area.");return;}
            Application.EnableVisualStyles();
            Application.Run(new MonitorWindow(args.Contains("/tray")));
        }
    }
    static Label Caption(string s){return new Label{Text=s,AutoSize=true,Anchor=AnchorStyles.Left};}
    static Button ActionButton(string s){return new Button{Text=s,AutoSize=true,Anchor=AnchorStyles.Left};}
    MonitorWindow(bool hidden) {
        Text="StayGone V2"; Font=new Font("Segoe UI",10); BackColor=Color.White;
        ClientSize=new Size(880,600); MinimumSize=new Size(750,490); StartPosition=FormStartPosition.CenterScreen;
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=4,RowCount=7};
        Controls.Add(panel);
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,165));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        foreach(int h in new[]{54,46,46,52,32,0,38})panel.RowStyles.Add(new RowStyle(h==0?SizeType.Percent:SizeType.Absolute,h==0?100:h));
        var title=Caption("StayGone"); title.Font=new Font(Font.FontFamily,19,FontStyle.Bold);
        title.ForeColor=Color.FromArgb(0,105,92);panel.Controls.Add(title,0,0);
        var intro=Caption("Checks every minute. Closing this window keeps monitoring active.");
        panel.Controls.Add(intro,1,0);panel.SetColumnSpan(intro,3);
        for(int k=0;k<2;k++){
            int i=k;
            panel.Controls.Add(Caption(names[i]),0,i+1);
            panel.Controls.Add(status[i]=Caption("Checking"),1,i+1);
            auto[i]=new CheckBox{Text="Auto-remove",AutoSize=true,Anchor=AnchorStyles.Left,Checked=(int)prefs.GetValue("Auto"+i,0)==1};
            auto[i].Click+=delegate{
                if(auto[i].Checked && MessageBox.Show("After an observed absence, automatically uninstall "+names[i]+" if it returns? This may affect other users. "+
                (i==0?"Edge apps may stop working. WebView2 is excluded.":"OneDrive syncing will stop. Check your files first."),
                "Enable automatic removal",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) auto[i].Checked=false;
                prefs.SetValue("Auto"+i,auto[i].Checked?1:0);TraceLine(names[i]+" auto-remove="+auto[i].Checked);
            };
            panel.Controls.Add(auto[i],2,i+1);
            retry[i]=ActionButton("Remove now");retry[i].Enabled=false;
            retry[i].Click+=delegate{if(MessageBox.Show("Uninstall "+names[i]+" now? This can affect other users and dependent apps or file syncing.","Confirm removal",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Scan(i);};
            panel.Controls.Add(retry[i],3,i+1);
        }
        var start=new CheckBox{AutoSize=true,Text="Run at sign-in",Anchor=AnchorStyles.Left};
        using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))start.Checked=key.GetValue("StayGone")!=null;
        start.Click+=delegate{
            try{using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
                if(start.Checked)key.SetValue("StayGone","\""+Application.ExecutablePath+"\" /tray");else key.DeleteValue("StayGone",false);
                TraceLine("Run at sign-in="+start.Checked);
            }}catch(Exception ex){TraceLine(ex.Message);start.Checked=!start.Checked;MessageBox.Show(ex.Message);}
        };
        panel.Controls.Add(start,0,3);
        var scan=ActionButton("Scan now");scan.Click+=delegate{Scan(-1);};panel.Controls.Add(scan,3,3);
        var hint=Caption("Auto-remove applies to future returns.");
        panel.Controls.Add(hint,1,3);panel.SetColumnSpan(hint,2);
        var tabs=new TabControl{Dock=DockStyle.Fill};
        tabs.TabPages.Add("Recent activity");
        tabs.TabPages.Add("Live debug");
        tabs.TabPages.Add("Protection");
        tabs.TabPages[2].Controls.Add(policies);
        policies.Controls.Add(Caption("Machine-wide policies persist after exit. Allow removes only StayGone settings. Both actions turn off auto-remove."));
        for(int j=0;j<2;j++){
            int i=j;
            policyStatus[i]=Caption(names[i]);
            policies.Controls.Add(policyStatus[i]);
            policies.Controls.Add(Caption(i==0?"Edge Update on managed PCs only. Windows servicing can bypass this setting.":"Sync only. OneDrive can still reinstall. Check backups before blocking sync."));
            var row=new FlowLayoutPanel{AutoSize=true};
            var block=ActionButton(i==0?"Block Edge installation":"Block OneDrive sync");
            var allow=ActionButton(i==0?"Allow Edge installation":"Allow OneDrive sync");
            block.Click+=delegate{ApplyPolicy(i,true);};
            allow.Click+=delegate{ApplyPolicy(i,false);};
            row.Controls.Add(block);row.Controls.Add(allow);policies.Controls.Add(row);
        }
        var reports=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false};
        tabs.TabPages.Add("Latest returns");
        tabs.TabPages[3].Controls.Add(reports);
        tabs.SelectedIndexChanged+=delegate{
            if(tabs.SelectedIndex==3)reports.Text=string.Join(Environment.NewLine+Environment.NewLine,
                Enumerable.Range(0,2).Select(i=>names[i]+Environment.NewLine+(string)prefs.GetValue("Report"+i,"No return recorded.")));
        };
        tabs.TabPages[0].Controls.Add(history);
        tabs.TabPages[1].Controls.Add(debug);
        panel.Controls.Add(tabs,0,5);panel.SetColumnSpan(tabs,4);
        var save=ActionButton("Save debug");
        save.Click+=delegate{
            using(var d=new SaveFileDialog{FileName="StayGone-debug.txt",Filter="Text files|*.txt"}){
                if(d.ShowDialog(this)==DialogResult.OK){
                    try{File.WriteAllLines(d.FileName,debug.Items.Cast<string>().ToArray());}
                    catch(Exception e){MessageBox.Show(e.Message);}
                }
            }
        };
        panel.Controls.Add(save,3,4);
        var note=Caption("Debug retains 2,000 lines this session. Exports can include your username.");
        panel.Controls.Add(note,0,4);panel.SetColumnSpan(note,3);
        history.Items.AddRange((string[])prefs.GetValue("History",new string[0]));
        footer.Anchor=AnchorStyles.Left;panel.Controls.Add(footer,0,6);panel.SetColumnSpan(footer,3);
        var exit=ActionButton("Exit");exit.Click+=delegate{Quit();};panel.Controls.Add(exit,3,6);
        tray.ContextMenuStrip=new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Open StayGone",null,delegate{Reveal();});
        tray.ContextMenuStrip.Items.Add("Exit",null,delegate{Quit();});
        tray.DoubleClick+=delegate{Reveal();};tray.BalloonTipClicked+=delegate{Reveal();};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(!quit && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}else tray.Dispose();
        };
        clock.Tick+=delegate{Scan(-1,"timer");};
        Shown+=delegate{if(hidden)Hide();Scan(-1,"startup");clock.Start();};
    }
    void Quit(){if(busy){MessageBox.Show("Wait for the current check to finish.");return;}quit=true;Close();}
    void Reveal(){Show();WindowState=FormWindowState.Normal;Activate();}
    void Log(string message,bool alert){
        TraceLine((alert?"Tray alert requested: ":"Activity: ")+message);
        history.Items.Insert(0,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"   "+message);
        while(history.Items.Count>100)history.Items.RemoveAt(100);
        prefs.SetValue("History",history.Items.Cast<string>().ToArray(),RegistryValueKind.MultiString);
        if(alert)tray.ShowBalloonTip(10000,"StayGone",message,ToolTipIcon.Warning);
    }
    readonly ListBox debug=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,IntegralHeight=false};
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
        policies.Enabled=false;busy=true;footer.Text="Checking installations...";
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
                string next=Rules.Next(prev,path!=null,auto[i].Checked && !protectedApp[i]);
                if(next=="Removing" && prev=="Removing")next="Check removal";
                if(manual==i && path!=null)next="Removing";
                prefs.SetValue(key,next);status[i].Text=next;
                TraceLine(name+" auto-remove="+auto[i].Checked+" | "+prev+" -> "+next);
                if(prev=="Absent" && path!=null){
                    try{TraceLine("Return detected at "+path+" version "+FileVersionInfo.GetVersionInfo(path).ProductVersion+" | modified UTC "+File.GetLastWriteTimeUtc(path).ToString("o")+" | installer source unknown");}
                    catch(Exception e){TraceLine(e.Message);}
                    string report=string.Join(Environment.NewLine,debug.Items.Cast<string>().SkipWhile(line=>!line.EndsWith("#"+marker)));
                    prefs.SetValue("Report"+i,report,RegistryValueKind.String);
                    Log(name+" returned."+(next=="Removing"?" Starting removal.":" See Live debug."),true);}
                else if(prev!=next)Log(name+" - "+next,false);
                if(next=="Removing"){
                    string detail;
                    try{detail=await Task.Run(()=>Uninstall(path,i==0));}
                    catch(Exception ex){detail=ex.Message;TraceLine(ex.ToString());}
                    TraceLine("Verifying removal: "+detail);
                    Inspect(i==0);
                    path=Find(i==0);
                    next=path==null?"Absent":"Still present";
                    prefs.SetValue(key,next);status[i].Text=next;
                    Log(name+" - "+next+". "+detail,path!=null);
                }
            }catch(Exception ex){
                TraceLine(ex.ToString());
                if(status[i].Text!="Check failed")Log(name+" - "+ex.Message,true);
                status[i].Text="Check failed";
            }
        }
        for(int i=0;i<2;i++){auto[i].Enabled=!protectedApp[i];retry[i].Enabled=status[i].Text!="Absent" && status[i].Text!="Check failed";}
        footer.Text="Last check  "+DateTime.Now.ToLongTimeString();busy=false;policies.Enabled=true;TraceLine("Scan complete");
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
