using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Runtime.InteropServices;

partial class MonitorWindow {
    readonly Button killEdge=ActionButton("Kill Edge");
    readonly Label running=Caption("Checking Edge...");
    readonly Label hosts=Caption("Checking hosts...");
    readonly Label warning=Caption("Checking updater configuration...");
    readonly ListView inventory=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,GridLines=false};
    readonly Timer processClock=new Timer{Interval=2000};
    bool reading,ending;
    int session;
    string lastCounts;
    void AddInfrastructure(TabControl tabs){
        using(var self=Process.GetCurrentProcess())session=self.SessionId;
        var page=new TabPage("Edge Infrastructure"){BackColor=Color.White};
        tabs.TabPages.Add(page);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(8)};
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.Controls.Add(hosts,0,0);
        layout.Controls.Add(warning,0,1);
        layout.Controls.Add(inventory,0,2);
        page.Controls.Add(layout);
        inventory.Columns.Add("Component",230);
        inventory.Columns.Add("Last observation",530);
        inventory.Resize+=delegate{inventory.Columns[1].Width=Math.Max(380,inventory.ClientSize.Width-255);};
        tabs.SelectedTab=page;
        killEdge.Enabled=false;
        killEdge.ForeColor=Color.Firebrick;
        killEdge.Click+=delegate{EndEdge();};
        processClock.Tick+=delegate{RefreshProcesses();};
        Shown+=delegate{RefreshProcesses();processClock.Start();};
        FormClosed+=delegate{processClock.Dispose();};
    }
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern IntPtr OpenProcess(int access,bool inherit,int id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool QueryFullProcessImageName(IntPtr handle,int flags,StringBuilder path,ref int length);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool ProcessIdToSessionId(int id,out int sessionId);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool TerminateProcess(IntPtr handle,uint code);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    int CountSession(string name,bool terminate,out int eligible){
        eligible=0;
        int count=0;
        foreach(var p in Process.GetProcessesByName(name))using(p){
            try{
                if(p.SessionId!=session)continue;
                count++;
                if(name!="msedge")continue;
                IntPtr h=OpenProcess(0x1000 | (terminate?1:0),false,p.Id);
                if(h==IntPtr.Zero){
                    if(terminate)TraceLine("Cannot open Edge PID "+p.Id+" error "+Marshal.GetLastWin32Error());
                    continue;
                }
                try{
                    var path=new StringBuilder(32768);
                    int size=path.Capacity;
                    int confirmedSession;
                    if(!ProcessIdToSessionId(p.Id,out confirmedSession)||!QueryFullProcessImageName(h,0,path,ref size) ||
                       !Rules.EdgeTarget(path.ToString(),roots,confirmedSession,session))continue;
                    if(terminate && !TerminateProcess(h,1)){
                        TraceLine("Cannot stop PID "+p.Id+" error "+Marshal.GetLastWin32Error());continue;
                    }
                    if(terminate)TraceLine("Requested stop for msedge.exe PID "+p.Id);
                    eligible++;
                }finally{CloseHandle(h);}
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
        return count;
    }
    int CountSession(string name){int ignored;return CountSession(name,false,out ignored);}
    void RefreshProcesses(){
        try{
            int eligible;
            int count=CountSession("msedge",false,out eligible);
            running.Text=count==0?"Edge closed":"Edge running  /  "+count+" processes"+(eligible==0?" (unverified path)":"");
            running.ForeColor=count==0?Color.DimGray:Color.Teal;
            killEdge.Enabled=eligible>0&&!ending&&!busy;
            hosts.Text="This session     WebView2   "+CountSession("msedgewebview2")+"     SearchHost   "+CountSession("SearchHost")+"     WidgetService   "+CountSession("WidgetService");
            string counts=running.Text+" | "+hosts.Text;
            if(counts!=lastCounts){TraceLine(counts);lastCounts=counts;}
        }catch(Exception e){killEdge.Enabled=false;running.Text="Edge status unknown";hosts.Text=e.Message;}
    }
    async void EndEdge(){
        if(ending||busy)return;
        ending=true;killEdge.Enabled=false;
        try{
            if(MessageBox.Show("Force-close all verified Microsoft Edge browser processes in your Windows session? Unsaved tabs, form entries and downloads may be lost. WebView2 is excluded.",
                "Kill Edge",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            if(busy)return;
            int stopped;
            CountSession("msedge",true,out stopped);
            await Task.Delay(1200);
            if(IsDisposed)return;
            int left=CountSession("msedge");
            Log("Edge stop requests accepted: "+stopped+". Running after check: "+left+".",left>0);
        }catch(Exception e){if(!IsDisposed)Log("Edge stop failed: "+e.Message,true);}
        finally{ending=false;if(!IsDisposed)RefreshProcesses();}
    }
    // Keep service queries and task enumeration off the UI thread.
    const string Probe=@"
$ErrorActionPreference='Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
foreach($name in 'edgeupdate','edgeupdatem','MicrosoftEdgeElevationService'){
  try {
    $s=Get-CimInstance Win32_Service -Filter ('Name=''{0}''' -f $name)
    if($s){Write-Output ('S|'+$name+'|'+$s.State+'|'+$s.StartMode)}
    else{Write-Output ('S|'+$name+'|Missing|Missing')}
  }catch{Write-Output ('E|'+$name+'|Service query failed')}
}
try {
  $tasks=@(Get-ScheduledTask | Where-Object { $_.TaskName -match 'EdgeUpdate' -or $_.TaskPath -match 'EdgeUpdate' } | Sort-Object TaskPath,TaskName)
  if(!$tasks.Count){Write-Output 'T|Update tasks|None visible|None'}
  foreach($t in $tasks){
    Write-Output ('T|'+$t.TaskPath+$t.TaskName+'|'+$t.State+'|'+$t.Settings.Enabled)
  }
}catch{Write-Output 'E|Update tasks|Task query failed'}
";
    static string ReadServices(){
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(Probe))){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8};
        using(var p=Process.Start(start)){
            var output=p.StandardOutput.ReadToEndAsync();
            if(!p.WaitForExit(25000)){p.Kill();throw new TimeoutException("Service and task query timed out.");}
            if(p.ExitCode!=0||!output.Wait(2000))throw new IOException("PowerShell probe failed.");
            return output.Result;
        }
    }
    static string RuntimeVersion(){
        Version latest=null;
        foreach(string root in roots){
            string dir=Path.Combine(root,@"Microsoft\EdgeWebView\Application");
            if(!Directory.Exists(dir))continue;
            foreach(string folder in Directory.GetDirectories(dir)){
                Version version;
                if(Version.TryParse(Path.GetFileName(folder),out version)&&File.Exists(Path.Combine(folder,"msedgewebview2.exe")) &&
                   (latest==null||version>latest))latest=version;
            }
        }
        return latest==null?"Not found in standard folders":latest.ToString();
    }
    void Row(string key,string value){
        inventory.Items.Add(new ListViewItem(new[]{key,value}));
        TraceLine(key+" | "+value);
    }
    void CompareSetting(string key,string label,string value){
        string previous=prefs.GetValue(key) as string;
        if(previous==value)return;
        if(previous!=null)Log(label+" changed from "+previous+" to "+value,true);
        prefs.SetValue(key,value,RegistryValueKind.String);
    }
    async void RefreshInfrastructure(){
        if(reading)return;
        reading=true;
        try{
            string output;
            try{output=await Task.Run(()=>ReadServices());}
            catch(Exception error){output="E|Service and task scan|"+error.Message;}
            if(IsDisposed||Disposing)return;
            inventory.BeginUpdate();
            inventory.Items.Clear();
            var config=new Dictionary<string,string>();
            var tasks=new List<string>();
            bool taskError=false;
            foreach(string line in output.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                var pieces=Rules.ProbeFields(line);
                if(pieces.Length==4 && pieces[0]=="S"){
                    config[pieces[1]]=pieces[3];
                    Row(pieces[1],pieces[2]+"   /   "+pieces[3]);
                    CompareSetting("Service."+pieces[1],pieces[1]+" startup",pieces[3]);
                }else if(pieces.Length==4 && pieces[0]=="T"){
                    tasks.Add(pieces[1]+"="+pieces[3]);
                    Row("Scheduled task",pieces[2]+"   /   "+pieces[1]);
                }else if(pieces.Length>=3 && pieces[0]=="E"){
                    Row(pieces[1],pieces[2]);if(pieces[1]=="Update tasks")taskError=true;
                }
            }
            if(!taskError&&tasks.Count>0)CompareSetting("EdgeTasks","Edge update tasks",String.Join(", ",tasks));
            bool known=config.ContainsKey("edgeupdate")&&config.ContainsKey("edgeupdatem");
            bool risk=known&&Rules.UpdateRisk(config["edgeupdate"],config["edgeupdatem"]);
            warning.ForeColor=risk?Color.Firebrick:Color.DimGray;
            warning.Text=risk?"Both update services are disabled. WebView2 may miss security updates.":
                (!known?"Updater status incomplete. ":"")+"Checked "+DateTime.Now.ToLongTimeString()+"   /   Security update availability is unverified.";
            if(risk&&(int)prefs.GetValue("SharedRisk",0)==0)Log(warning.Text,true);
            if(known)prefs.SetValue("SharedRisk",risk?1:0);
            string version=RuntimeVersion();
            Row("WebView2 on disk",version);
            CompareSetting("WebViewVersion","WebView2 version",version);
            string browser=roots.Select(root=>Path.Combine(root,Rules.Target(true))).FirstOrDefault(File.Exists);
            Row("Edge browser",browser==null?"Not found in standard folders":browser);
            Row("Edge protection",policyStatus[0].Text);
            if(browser!=null){
                try{Row("Interactive execute deny",HasDeny(File.GetAccessControl(browser,System.Security.AccessControl.AccessControlSections.Access))?"Explicit deny found":"No matching explicit deny");}
                catch(Exception e){Row("Interactive execute deny",e.Message);}
            }
            using(var hive=Machine())
            using(var key=hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\msedge.exe"))
                Row("Edge debugger setting",key!=null&&key.GetValue("Debugger")!=null?"Configured":"Absent");
            Row("Browser launch","Not tested. Configuration alone cannot confirm enforcement.");
        }catch(Exception e){
            if(!IsDisposed){
                inventory.Items.Clear();
                warning.Text="Infrastructure scan incomplete. See Live debug.";
                TraceLine(e.ToString());
            }
        }finally{if(!IsDisposed)inventory.EndUpdate();reading=false;}
    }
}
