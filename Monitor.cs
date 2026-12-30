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
    [STAThread] static void Main(string[] args) {
        using(var mutex=new System.Threading.Mutex(false,@"Local\StayGone.Desktop")) {
            if(!mutex.WaitOne(0,true)){MessageBox.Show("StayGone is already running. Open it from the notification area.");return;}
            Application.EnableVisualStyles();
            Application.Run(new MonitorWindow(args.Contains("/tray")));
        }
    }
    static Label Caption(string s){return new Label{Text=s,AutoSize=true,Anchor=AnchorStyles.Left};}
    static Button ActionButton(string s){return new Button{Text=s,AutoSize=true,Anchor=AnchorStyles.Left};}
    MonitorWindow(bool hidden) {
        Text="StayGone"; Font=new Font("Segoe UI",10); BackColor=Color.White;
        ClientSize=new Size(780,475); MinimumSize=new Size(750,490); StartPosition=FormStartPosition.CenterScreen;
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
                prefs.SetValue("Auto"+i,auto[i].Checked?1:0);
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
            }}catch(Exception ex){start.Checked=!start.Checked;MessageBox.Show(ex.Message);}
        };
        panel.Controls.Add(start,0,3);
        var scan=ActionButton("Scan now");scan.Click+=delegate{Scan(-1);};panel.Controls.Add(scan,3,3);
        var hint=Caption("Auto-remove applies to future returns.");
        panel.Controls.Add(hint,1,3);panel.SetColumnSpan(hint,2);
        panel.Controls.Add(Caption("Recent activity"),0,4);
        panel.Controls.Add(history,0,5);panel.SetColumnSpan(history,4);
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
        clock.Tick+=delegate{Scan(-1);};
        Shown+=delegate{if(hidden)Hide();Scan(-1);clock.Start();};
    }
    void Quit(){if(busy){MessageBox.Show("Wait for the current check to finish.");return;}quit=true;Close();}
    void Reveal(){Show();WindowState=FormWindowState.Normal;Activate();}
    void Log(string message,bool alert){
        history.Items.Insert(0,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"   "+message);
        while(history.Items.Count>100)history.Items.RemoveAt(100);
        prefs.SetValue("History",history.Items.Cast<string>().ToArray(),RegistryValueKind.MultiString);
        if(alert)tray.ShowBalloonTip(10000,"StayGone",message,ToolTipIcon.Warning);
    }
    static string Find(bool edge){
        foreach(string root in roots){
            string path=Path.Combine(root,Rules.Target(edge));
            try{if((File.GetAttributes(path)&FileAttributes.Directory)==0)return path;}
            catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        }
        return null;
    }
    async void Scan(int manual){
        if(busy)return;
        busy=true;footer.Text="Checking installations...";
        foreach(var b in retry)b.Enabled=false;
        foreach(var c in auto)c.Enabled=false;
        for(int i=0;i<2;i++){
            string key="State"+i,name=names[i];
            try{
                string path=Find(i==0),prev=(string)prefs.GetValue(key,"Unknown");
                string next=Rules.Next(prev,path!=null,auto[i].Checked);
                if(next=="Removing" && prev=="Removing")next="Check removal";
                if(manual==i && path!=null)next="Removing";
                prefs.SetValue(key,next);status[i].Text=next;
                if(prev=="Absent" && path!=null)Log(name+" returned."+(next=="Removing"?" Starting removal.":""),true);
                else if(prev!=next)Log(name+" - "+next,false);
                if(next=="Removing"){
                    string detail;
                    try{detail=await Task.Run(()=>Uninstall(path,i==0));}
                    catch(Exception ex){detail=ex.Message;}
                    path=Find(i==0);
                    next=path==null?"Absent":"Still present";
                    prefs.SetValue(key,next);status[i].Text=next;
                    Log(name+" - "+next+". "+detail,path!=null);
                }
            }catch(Exception ex){
                if(status[i].Text!="Check failed")Log(name+" - "+ex.Message,true);
                status[i].Text="Check failed";
            }
        }
        for(int i=0;i<2;i++){auto[i].Enabled=true;retry[i].Enabled=status[i].Text!="Absent" && status[i].Text!="Check failed";}
        footer.Text="Last check  "+DateTime.Now.ToLongTimeString();busy=false;
    }
    static string Uninstall(string path,bool edge){
        bool machine=!path.StartsWith(local+"\\",StringComparison.OrdinalIgnoreCase);
        string dir=Path.GetDirectoryName(path);
        string version=FileVersionInfo.GetVersionInfo(path).ProductVersion;
        Version parsed;
        if(!Version.TryParse(version,out parsed))throw new Exception("Unknown application version.");
        string setup=Path.Combine(dir,version,edge?@"Installer\setup.exe":"OneDriveSetup.exe");
        if(!edge && !File.Exists(setup))setup=Path.Combine(dir,"OneDriveSetup.exe");
        if(!File.Exists(setup))throw new Exception("Matching uninstaller unavailable.");
        string script="$s=Get-AuthenticodeSignature -LiteralPath '"+setup.Replace("'","''")+"'; if($s.Status -eq 'Valid' -and $s.SignerCertificate.Subject -match '(^|, )O=Microsoft Corporation(,|$)'){exit 0}; exit 1";
        var verify=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script))){UseShellExecute=false,CreateNoWindow=true};
        using(var p=Process.Start(verify)){
            if(!p.WaitForExit(45000)||p.ExitCode!=0)throw new Exception("Could not confirm Microsoft signature.");
        }
        var info=new ProcessStartInfo(setup,Rules.Arguments(edge,machine)){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(setup)};
        if(machine)info.Verb="runas";
        using(var p=Process.Start(info)){
            if(p==null||!p.WaitForExit(180000))return "Setup may still be running.";
            for(int n=0;n<10 && File.Exists(path);n++)System.Threading.Thread.Sleep(1000);
            return "Setup exit code "+p.ExitCode+".";
        }
    }
}
