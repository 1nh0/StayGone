using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;

// Window layout and presentation. Scanning, policy and removal logic live in the other files.
partial class MonitorWindow {
    static readonly string[] modeNames={"Monitor only","Protect","Strict"};
    static readonly string[,] modeNotes={
        {"Alerts you if Edge returns. Nothing is blocked.",
         "Asks Edge Update not to reinstall it. Unmanaged PCs may ignore this.",
         "Asks Edge Update not to reinstall it and denies launching its program file. Experimental."},
        {"Alerts you if OneDrive returns. Nothing is blocked.",
         "Disables sync for all users. It can still be reinstalled.",
         "Disables sync and removes OneDrive setup from new user profiles. Experimental."}};
    readonly Panel content=new Panel{Dock=DockStyle.Fill,BackColor=Ui.Canvas};
    readonly Panel side=new Panel{Dock=DockStyle.Left,BackColor=Ui.Canvas};
    readonly FlatButton[] nav=new FlatButton[5];
    readonly Panel[] pages=new Panel[5];
    readonly Panel sheet=new Panel{BackColor=Ui.Canvas};
    readonly ShieldMark shield=new ShieldMark();
    readonly Label headline=Ui.Text("Checking this PC",26,true,Ui.Ink);
    readonly Label subtitle=Ui.Text("",14,false,Ui.Muted);
    readonly FlatButton scanNow=new FlatButton("Scan now",Look.Primary);
    readonly Card banner=new Card(Ui.AmberFill,Color.FromArgb(246,222,184)){Visible=false};
    readonly Label bannerText=Ui.Text("Both Edge update services are disabled, so WebView2 may miss security updates.",14,false,Ui.AmberInk);
    readonly FlatButton bannerLink=new FlatButton("See details",Look.Link){ForeColor=Ui.AmberInk};
    readonly Card[] cards=new Card[2];
    readonly Card[] tracks=new Card[2];
    readonly Label[] appName=new Label[2];
    readonly Label[] appState=new Label[2];
    readonly Label[] appInfo=new Label[2];
    readonly Label[] modeInfo=new Label[2];
    readonly Label[] autoInfo=new Label[2];
    readonly Panel[] rule=new Panel[2];
    readonly FlatButton[,] modes=new FlatButton[2,3];
    readonly FlatButton verify=new FlatButton("Verify startup",Look.Link){ForeColor=Ui.Accent};
    readonly FlatButton restoreAll=new FlatButton("Restore all",Look.Nav);
    readonly FlatButton exit=new FlatButton("Exit StayGone",Look.Nav);
    readonly Label recentTitle=Ui.Text("Recent activity",15,true,Ui.Ink);
    readonly FlatButton recentAll=new FlatButton("Show all",Look.Link){ForeColor=Ui.Accent};
    readonly RecentList recent=new RecentList();
    readonly TextBox reports=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,BorderStyle=BorderStyle.None,BackColor=Color.White};
    string footer="",runningText="";
    bool updateRisk,placing;

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    static void PrepareDisplay(){
        SetProcessDPIAware();
        using(var g=Graphics.FromHwnd(IntPtr.Zero))Ui.Scale=g.DpiX/96f;
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        // Matches the title bar to the window on Windows 11. Earlier versions ignore it.
        int color=ColorTranslator.ToWin32(Ui.Canvas);
        try{DwmSetWindowAttribute(Handle,35,ref color,4);}
        catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
    }
    static int S(int value){return Ui.S(value);}

    MonitorWindow(bool hidden) {
        Text="StayGone";Font=Ui.Font(14,false);BackColor=Ui.Canvas;ForeColor=Ui.Ink;
        AutoScaleMode=AutoScaleMode.None;
        Icon=tray.Icon;
        var screen=Screen.PrimaryScreen.WorkingArea;
        MinimumSize=new Size(Math.Min(S(960),screen.Width),Math.Min(S(520),screen.Height));
        ClientSize=new Size(S(960),S(650));
        if(Height>screen.Height)Height=screen.Height;
        StartPosition=FormStartPosition.CenterScreen;
        Controls.Add(content);Controls.Add(side);
        side.Width=S(198);
        string[] titles={"Overview","Activity","Edge parts","Debug log","Settings"};
        for(int k=0;k<5;k++){
            int i=k;
            nav[i]=new FlatButton(titles[i],Look.Nav){Bounds=new Rectangle(S(10),S(8)+i*S(42),S(178),S(38))};
            nav[i].Click+=delegate{ShowPage(i);};
            side.Controls.Add(nav[i]);
            pages[i]=i==0?new ScrollPage():new Panel();
            pages[i].Dock=DockStyle.Fill;pages[i].BackColor=Ui.Canvas;pages[i].Visible=false;
            content.Controls.Add(pages[i]);
        }
        restoreAll.Click+=delegate{ApplyPolicy(2,0);};
        exit.Click+=delegate{Quit();};
        side.Controls.Add(restoreAll);side.Controls.Add(exit);
        LayoutEventHandler placeFoot=delegate{
            restoreAll.Bounds=new Rectangle(S(10),side.Height-S(92),S(178),S(38));
            exit.Bounds=new Rectangle(S(10),side.Height-S(50),S(178),S(38));
        };
        side.Layout+=placeFoot;placeFoot(null,null);
        BuildOverview();
        BuildActivity();
        AddInfrastructure(pages[2]);
        BuildDebug();
        BuildSettings();
        history.Items.AddRange((string[])prefs.GetValue("History",new string[0]));
        ShowRecent();
        ShowPage(0);
        RefreshOverview();
        watch.Tick+=delegate{Watch();};
        watch.Start();
        tray.ContextMenuStrip=new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Open StayGone",null,delegate{Reveal();});
        tray.ContextMenuStrip.Items.Add("Exit",null,delegate{Quit();});
        tray.DoubleClick+=delegate{Reveal();};tray.BalloonTipClicked+=delegate{Reveal();};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(!quit && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}else tray.Dispose();
        };
        clock.Tick+=delegate{Scan(-1,"timer");};
        Shown+=delegate{Subscribe();if(hidden)Hide();Scan(-1,"startup");clock.Start();};
    }
    void ShowPage(int index){
        if(index==1)reports.Text=string.Join(Environment.NewLine+Environment.NewLine,
            Enumerable.Range(0,2).Select(i=>names[i]+Environment.NewLine+(string)prefs.GetValue("Report"+i,"No return recorded.")));
        for(int i=0;i<5;i++){pages[i].Visible=i==index;nav[i].Chosen=i==index;}
    }
    void BuildOverview(){
        pages[0].Controls.Add(sheet);
        sheet.Controls.AddRange(new Control[]{shield,headline,subtitle,killEdge,scanNow,banner,recentTitle,recentAll,recent});
        banner.Controls.Add(bannerText);banner.Controls.Add(bannerLink);
        bannerLink.Click+=delegate{ShowPage(2);};
        recentAll.Click+=delegate{ShowPage(1);};
        scanNow.Click+=delegate{Scan(-1);};
        for(int k=0;k<2;k++){
            int i=k;
            var card=cards[i]=new Card(Color.White,Ui.Line);
            appName[i]=Ui.Text(names[i],18,true,Ui.Ink);
            appState[i]=Ui.Text("",13,true,Ui.Muted);appState[i].TextAlign=ContentAlignment.MiddleRight;
            appInfo[i]=Ui.Text("",14,false,Ui.Muted);
            modeInfo[i]=Ui.Text("",13,false,Ui.Muted);
            autoInfo[i]=Ui.Text("",13,false,Ui.Muted);autoInfo[i].TextAlign=ContentAlignment.MiddleLeft;
            rule[i]=new Panel{BackColor=Color.FromArgb(232,235,234)};
            tracks[i]=new Card(Color.FromArgb(236,238,237),Color.FromArgb(236,238,237));
            for(int m=0;m<3;m++){
                int mode=m;
                modes[i,m]=new FlatButton(modeNames[m],Look.Segment);
                modes[i,m].Click+=delegate{ApplyPolicy(i,mode);};
                tracks[i].Controls.Add(modes[i,m]);
            }
            repair[i]=new CheckBox{Text="Repair if changed (asks admin)",Font=Ui.Font(13,false),AutoSize=true,Checked=(int)prefs.GetValue("Repair"+i,0)==1};
            repair[i].CheckedChanged+=delegate{prefs.SetValue("Repair"+i,repair[i].Checked?1:0);};
            auto[i]=new CheckBox{Text="Auto-remove if it returns",Font=Ui.Font(13,false),AutoSize=true,Checked=(int)prefs.GetValue("Auto"+i,0)==1};
            auto[i].Click+=delegate{
                if(auto[i].Checked && MessageBox.Show("After an observed absence, automatically uninstall "+names[i]+" if it returns? This may affect other users. "+
                (i==0?"Edge apps may stop working. WebView2 is excluded.":"OneDrive syncing will stop. Check your files first."),
                "Enable automatic removal",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) auto[i].Checked=false;
                prefs.SetValue("Auto"+i,auto[i].Checked?1:0);TraceLine(names[i]+" auto-remove="+auto[i].Checked);
            };
            retry[i]=new FlatButton("Remove now",Look.Secondary){Enabled=false};
            retry[i].Click+=delegate{if(MessageBox.Show("Uninstall "+names[i]+" now? This can affect other users and dependent apps or file syncing.","Confirm removal",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Scan(i);};
            card.Controls.AddRange(new Control[]{appName[i],appState[i],appInfo[i],tracks[i],modeInfo[i],repair[i],rule[i],auto[i],autoInfo[i],retry[i]});
            if(i==1){card.Controls.Add(verify);verify.Font=Ui.Font(13,false);verify.Click+=delegate{ApplyPolicy(1,3);};}
            sheet.Controls.Add(card);
        }
        ((ScrollPage)pages[0]).Arrange=PlaceOverview;
    }
    void PlaceOverview(){
        if(placing||pages[0].ClientSize.Width<S(200))return;
        placing=true;
        try{
            ArrangeOverview();
        }finally{placing=false;}
    }
    void ArrangeOverview(){
        // Use the full width, not ClientSize: the right margin leaves room for the scrollbar.
        int left=S(4),right=pages[0].Width-S(24),wide=right-left,y=S(8);
        int scanWide=scanNow.Fit(),killWide=killEdge.Fit();
        shield.Bounds=new Rectangle(left,y,S(52),S(52));
        scanNow.Bounds=new Rectangle(right-scanWide,y+S(8),scanWide,S(36));
        killEdge.Bounds=new Rectangle(scanNow.Left-S(12)-killWide,y+S(8),killWide,S(36));
        int textLeft=shield.Right+S(12),textWide=killEdge.Left-S(12)-textLeft;
        int headHigh=Ui.Height(headline,textWide);
        headline.Bounds=new Rectangle(textLeft,y-S(4),textWide,headHigh);
        subtitle.Bounds=new Rectangle(textLeft+S(2),headline.Bottom,textWide,Ui.Height(subtitle,textWide));
        y=Math.Max(shield.Bottom,subtitle.Bottom)+S(14);
        if(updateRisk){
            int linkWide=bannerLink.Fit(),messageWide=wide-linkWide-S(42);
            int messageHigh=Ui.Height(bannerText,messageWide);
            banner.Bounds=new Rectangle(left,y,wide,messageHigh+S(22));
            bannerText.Bounds=new Rectangle(S(14),S(11),messageWide,messageHigh);
            bannerLink.Bounds=new Rectangle(wide-linkWide-S(12),(banner.Height-S(30))/2,linkWide,S(30));
            y=banner.Bottom+S(14);
        }
        banner.Visible=updateRisk;
        int gap=S(16),cardWide=(wide-gap)/2,pad=S(18),inner=cardWide-pad*2;
        int infoHigh=Math.Max(Ui.Height(appInfo[0],inner),Ui.Height(appInfo[1],inner));
        int noteHigh=Math.Max(Ui.Height(modeInfo[0],inner),Ui.Height(modeInfo[1],inner));
        int high=0;
        for(int i=0;i<2;i++){
            int nameWide=Ui.Width(names[i],appName[i].Font)+S(4),at=S(14);
            appName[i].Bounds=new Rectangle(pad-S(3),at,nameWide,S(28));
            appState[i].Bounds=new Rectangle(pad+nameWide,at,inner-nameWide+S(3),S(28));
            at+=S(34);
            appInfo[i].Bounds=new Rectangle(pad-S(3),at,inner+S(6),infoHigh);at+=infoHigh+S(10);
            tracks[i].Bounds=new Rectangle(pad,at,inner,S(40));at+=S(50);
            int part=(inner-S(6))/3;
            for(int m=0;m<3;m++)modes[i,m].Bounds=new Rectangle(S(3)+m*part,S(3),part,S(34));
            modeInfo[i].Bounds=new Rectangle(pad-S(3),at,inner+S(6),noteHigh);at+=noteHigh+S(8);
            repair[i].Location=new Point(pad,at);
            if(i==1){int w=verify.Fit();verify.Bounds=new Rectangle(pad+inner-w,at-S(3),w,S(26));}
            at+=S(32);
            rule[i].Bounds=new Rectangle(pad,at,inner,1);at+=S(12);
            int removeWide=retry[i].Fit();
            retry[i].Bounds=new Rectangle(pad+inner-removeWide,at,removeWide,S(36));
            auto[i].Location=new Point(pad,at+(S(36)-auto[i].Height)/2);
            autoInfo[i].Bounds=new Rectangle(pad-S(3),at,inner-removeWide-S(6),S(36));
            high=at+S(50);
        }
        for(int i=0;i<2;i++)cards[i].Bounds=new Rectangle(left+i*(cardWide+gap),y,cardWide,high);
        y+=high+S(14);
        int allWide=recentAll.Fit();
        recentTitle.Bounds=new Rectangle(left-S(3),y,S(240),S(24));
        recentAll.Bounds=new Rectangle(right-allWide,y-S(2),allWide,S(28));
        y+=S(28);
        int room=pages[0].ClientSize.Height-y-S(12);
        int rows=Math.Max(3,Math.Min(10,room/RecentList.RowHeight));
        recent.Bounds=new Rectangle(left,y,wide,rows*RecentList.RowHeight);
        sheet.Size=new Size(right+S(4),recent.Bottom+S(4));
    }
    void ShowRecent(){recent.Lines=history.Items.Cast<string>().Take(10).ToArray();}
    void ShowSubtitle(){
        subtitle.Text=(footer.Length>0?footer+" ":"")+runningText;
        if(pages[0].Visible)PlaceOverview();
    }
    // Explains state the other files have already decided. Never changes it.
    void RefreshOverview(){
        bool checking=false,failed=false,review=false,returned=false;
        int restricted=0,which=0;
        for(int i=0;i<2;i++){
            string state=found[i];
            bool absent=state=="Absent",limited=protectedApp[i]&&state!="Checking";
            string label=state;
            Color color=Ui.Muted;
            if(state=="Checking"){checking=true;label="Checking...";}
            else if(state=="Check failed"){failed=true;color=Ui.Danger;}
            else if(absent){label="Not installed";color=Ui.Accent;}
            else if(state=="Removing")label="Removing...";
            else if(state=="Present"){label="Installed"+(limited?", restricted":"");if(limited)color=Ui.Accent;}
            else{
                label=(state=="Returned"?"Came back":state=="Still present"?"Still installed":state)+(limited?", restricted":"");
                color=Ui.Amber;
                if(!limited){returned=true;which=i;}
            }
            if(lostApp[i]){review=true;if(state!="Check failed"){color=Ui.Amber;label=absent?"Not installed":"Installed";}}
            if(limited)restricted++;
            appState[i].Text=label;appState[i].ForeColor=color;
            if(state=="Checking")appInfo[i].Text="Looking in the usual folders.";
            else if(state=="Check failed")appInfo[i].Text="This check did not finish. See Debug log.";
            else if(i==0)appInfo[i].Text=absent?"Not found in the usual folders.":
                modeOf[i]==2&&!lostApp[i]?"Still on this PC. A rule denies launching it for people signed in.":"On this PC. It can still be opened.";
            else appInfo[i].Text=(absent?"Not found in the usual folders.":"On this PC.")+
                (policyActive[i]?" Sync is disabled for all users.":"");
            bool outside=modeOf[i]<0;
            for(int m=0;m<3;m++)modes[i,m].Chosen=modeOf[i]==m;
            modeInfo[i].Text=lostApp[i]?"Needs review: "+policyDetail[i]+".":
                outside?"A matching policy was set outside StayGone. It is left as it is.":modeNotes[i,modeOf[i]];
            modeInfo[i].ForeColor=lostApp[i]?Ui.Danger:Ui.Muted;
            auto[i].Visible=!protectedApp[i];
            autoInfo[i].Visible=protectedApp[i];
            autoInfo[i].Text=modeOf[i]>0?"Auto-remove is off in "+modeNames[modeOf[i]]:"Auto-remove is paused";
        }
        int mark=0;
        string title="Watching both apps";
        if(failed){title="A check did not finish";mark=2;}
        else if(review){title="Protection needs review";mark=2;}
        else if(returned){title=names[which]+(found[which]=="Returned"?" came back":" is still here");mark=2;}
        else if(checking)title="Checking this PC";
        else if(restricted==2){title="Both apps are restricted";mark=1;}
        else if(restricted==1)title=(protectedApp[0]?"Edge":"OneDrive")+" is restricted";
        headline.Text=title;shield.Mark=mark;shield.AccessibleName=mark==2?"Needs attention":mark==1?"Restricted":"Watching";
        nav[2].Badge=updateRisk?"1 alert":"";
        ShowSubtitle();
    }
    void SetActions(bool enabled){
        for(int i=0;i<2;i++){
            for(int m=0;m<3;m++)modes[i,m].Enabled=enabled;
            repair[i].Enabled=enabled;
        }
        verify.Enabled=restoreAll.Enabled=enabled;
    }
    static Label Heading(Panel page,string text){
        var label=Ui.Text(text,26,true,Ui.Ink);
        label.Bounds=new Rectangle(0,S(4),S(500),S(40));
        page.Controls.Add(label);
        return label;
    }
    static Card Holder(Panel page,Control inside){
        var card=new Card(Color.White,Ui.Line){Padding=new Padding(S(10))};
        inside.Dock=DockStyle.Fill;
        card.Controls.Add(inside);page.Controls.Add(card);
        return card;
    }
    void BuildActivity(){
        var page=pages[1];
        Heading(page,"Activity");
        var list=Holder(page,history);
        var title=Ui.Text("Latest returns",15,true,Ui.Ink);
        var note=Ui.Text("What StayGone recorded the last time each app came back. Includes local paths.",13,false,Ui.Muted);
        page.Controls.Add(title);page.Controls.Add(note);
        reports.Font=history.Font=Ui.Font(13,false);
        var detail=Holder(page,reports);
        page.Resize+=delegate{
            int left=S(4),wide=page.ClientSize.Width-S(28),room=page.ClientSize.Height-S(132);
            list.Bounds=new Rectangle(left,S(52),wide,Math.Max(S(80),room*6/10));
            title.Bounds=new Rectangle(left-S(3),list.Bottom+S(14),wide,S(24));
            note.Bounds=new Rectangle(left-S(3),title.Bottom,wide,S(22));
            detail.Bounds=new Rectangle(left,note.Bottom+S(6),wide,Math.Max(S(60),page.ClientSize.Height-note.Bottom-S(22)));
        };
    }
    void BuildDebug(){
        var page=pages[3];
        Heading(page,"Debug log");
        var note=Ui.Text("Keeps 2,000 lines from this session. Saved files can include your username.",13,false,Ui.Muted);
        page.Controls.Add(note);
        var save=new FlatButton("Save debug",Look.Secondary);
        save.Click+=delegate{
            using(var d=new SaveFileDialog{FileName="StayGone-debug.txt",Filter="Text files|*.txt"}){
                if(d.ShowDialog(this)==DialogResult.OK){
                    try{File.WriteAllLines(d.FileName,debug.Items.Cast<string>().ToArray());}
                    catch(Exception e){MessageBox.Show(e.Message);}
                }
            }
        };
        page.Controls.Add(save);
        debug.Font=new Font("Consolas",13*Ui.Scale,FontStyle.Regular,GraphicsUnit.Pixel);
        var list=Holder(page,debug);
        page.Resize+=delegate{
            int left=S(4),wide=page.ClientSize.Width-S(28),button=save.Fit();
            note.Bounds=new Rectangle(0,S(46),wide-button-S(12),S(22));
            save.Bounds=new Rectangle(left+wide-button,S(16),button,S(36));
            list.Bounds=new Rectangle(left,S(78),wide,Math.Max(S(80),page.ClientSize.Height-S(94)));
        };
    }
    void BuildSettings(){
        var page=pages[4];
        Heading(page,"Settings");
        var card=new Card(Color.White,Ui.Line);
        page.Controls.Add(card);
        var start=new CheckBox{AutoSize=true,Text="Run at sign-in",Location=new Point(S(18),S(16))};
        using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))start.Checked=key.GetValue("StayGone")!=null;
        start.Click+=delegate{
            try{using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
                if(start.Checked)key.SetValue("StayGone","\""+Application.ExecutablePath+"\" /tray");else key.DeleteValue("StayGone",false);
                TraceLine("Run at sign-in="+start.Checked);
            }}catch(Exception ex){TraceLine(ex.Message);start.Checked=!start.Checked;MessageBox.Show(ex.Message);}
        };
        var startNote=Ui.Text("Starts StayGone in the notification area so it keeps watching after a restart.",13,false,Ui.Muted);
        var closeNote=Ui.Text("Closing the window leaves StayGone running there. Choose Exit StayGone to stop it. Protection settings stay in place after exit.",13,false,Ui.Muted);
        var version=Ui.Text("StayGone 4.0, experimental preview",13,false,Ui.Muted);
        card.Controls.AddRange(new Control[]{start,startNote,closeNote});
        page.Controls.Add(version);
        page.Resize+=delegate{
            int wide=page.ClientSize.Width-S(28),inner=wide-S(36);
            startNote.Bounds=new Rectangle(S(33),S(42),inner-S(18),Ui.Height(startNote,inner-S(18)));
            closeNote.Bounds=new Rectangle(S(15),startNote.Bottom+S(14),inner,Ui.Height(closeNote,inner));
            card.Bounds=new Rectangle(S(4),S(52),wide,closeNote.Bottom+S(16));
            version.Bounds=new Rectangle(S(1),card.Bottom+S(12),wide,S(22));
        };
    }
}
