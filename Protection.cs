using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using System.Windows.Forms;

partial class MonitorWindow {
    const string Store=@"SOFTWARE\StayGone\Policies";
    const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string OD="OneDriveSetup";
    static string EdgeFile(){
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Rules.Target(true));
        if(!File.Exists(path))path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Rules.Target(true));
        return path;
    }
    static readonly SecurityIdentifier Interactive=new SecurityIdentifier(WellKnownSidType.InteractiveSid,null);
    static bool HasDeny(FileSecurity security){
        return security.GetAccessRules(true,false,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
            .Any(r=>r.IdentityReference.Equals(Interactive) && r.AccessControlType==AccessControlType.Deny &&
                (r.FileSystemRights & FileSystemRights.ExecuteFile)!=0);
    }
    static string Dacl(FileSecurity s){return s.GetSecurityDescriptorSddlForm(AccessControlSections.Access);}
    static void EdgeStrict(RegistryKey backup,bool enable){
        string path=EdgeFile();
        string old=backup.GetValue("EdgeBefore") as string;
        if(!enable && old==null)return;
        if(old!=null && path!=(string)backup.GetValue("EdgePath"))
            throw new IOException("Edge path changed. Review the saved path before restoring.");
        var file=new FileInfo(path);
        if(!file.Exists)throw new IOException("Machine Edge browser not found. Keep the backup for review.");
        for(var dir=file.Directory;dir!=null;dir=dir.Parent)
            if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected directory link.");
        if((file.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected file link.");
        var security=file.GetAccessControl(AccessControlSections.Access);
        string now=Dacl(security);
        string after=(string)backup.GetValue("EdgeAfter");
        if(enable){
            if(old!=null && now==after)return;
            if(HasDeny(security) || (old!=null && old!=now))
                throw new IOException("External Edge permissions preserved.");
            security.AddAccessRule(new FileSystemAccessRule(Interactive,FileSystemRights.ExecuteFile,AccessControlType.Deny));
            backup.SetValue("EdgePath",path);
            backup.SetValue("EdgeAfter",Dacl(security));
            backup.SetValue("EdgeBefore",now);
            backup.Flush();
            file.SetAccessControl(security);
            if(!HasDeny(file.GetAccessControl(AccessControlSections.Access)))throw new IOException("Execute restriction unverified.");
        }else{
            if(now!=old){
                if(!Rules.SafeRestore(now,old,after))throw new IOException("Edge permissions changed externally. Backup retained.");
                security.SetSecurityDescriptorSddlForm(old,AccessControlSections.Access);
                file.SetAccessControl(security);
                if(Dacl(file.GetAccessControl(AccessControlSections.Access))!=old)throw new IOException("Restore unverified.");
            }
            foreach(string key in new[]{"EdgeBefore","EdgeAfter","EdgePath"})backup.DeleteValue(key,false);
        }
    }
    static void Reg(string args){
        using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"reg.exe"),args){
            CreateNoWindow=true,UseShellExecute=false})){
            p.WaitForExit();
            if(p.ExitCode!=0)throw new IOException("Default profile operation failed: "+args+" (exit "+p.ExitCode+")");
        }
    }
    static string DefaultFile(){
        string path;
        using(var machine=Machine())
        using(var profile=machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList"))
            path=(string)profile.GetValue("Default");
        if(String.IsNullOrEmpty(path)||!Path.IsPathRooted(path)||path.StartsWith(@"\\")||path.Contains("\""))
            throw new IOException("Default profile location unavailable.");
        return Path.Combine(path,"NTUSER.DAT");
    }
    static void DefaultRun(Action<RegistryKey> action,bool write){
        string mount="StayGone_"+Guid.NewGuid().ToString("N");
        string file=DefaultFile();
        Reg("load HKU\\"+mount+" \""+file+"\"");
        try{
            using(var users=RegistryKey.OpenBaseKey(RegistryHive.Users,Environment.Is64BitOperatingSystem?RegistryView.Registry64:RegistryView.Registry32))
            using(var run=users.OpenSubKey(mount+"\\"+RunPath,write)){
                if(run==null)throw new IOException("Default profile Run key missing.");
                action(run);
            }
        }finally{Reg("unload HKU\\"+mount);}
    }
    static object Raw(RegistryKey run){return run.GetValue(OD,null,RegistryValueOptions.DoNotExpandEnvironmentNames);}
    static void ProfileStrict(RegistryKey backup,bool enable){
        string saved=backup.GetValue("RunData") as string;
        if(!enable && saved==null)return;
        DefaultRun(delegate(RegistryKey run){
            object current=Raw(run);
            if(current!=null){
                var kind=run.GetValueKind(OD);
                if(!(current is string) || (kind!=RegistryValueKind.String && kind!=RegistryValueKind.ExpandString)
                   || (saved!=null && (saved!=(string)current || (int)kind!=(int)backup.GetValue("RunType"))))
                    throw new IOException("External OneDrive startup entry preserved.");
                if(enable){
                    backup.SetValue("RunType",(int)kind);
                    backup.SetValue("RunData",(string)current,RegistryValueKind.String);
                    backup.Flush();
                    run.DeleteValue(OD);
                }
            }else if(enable && saved==null)throw new IOException("No OneDriveSetup entry to manage.");
            else if(!enable)run.SetValue(OD,saved,(RegistryValueKind)(int)backup.GetValue("RunType"));
            run.Flush();
            if(enable?Raw(run)!=null:(!object.Equals(Raw(run),saved)||(int)run.GetValueKind(OD)!=(int)backup.GetValue("RunType")))
                throw new IOException("Startup entry verification failed.");
            if(!enable){backup.DeleteValue("RunData");backup.DeleteValue("RunType",false);}
        },true);
        if(enable)backup.SetValue("RunStamp",File.GetLastWriteTimeUtc(DefaultFile()).Ticks,RegistryValueKind.QWord);
        else backup.DeleteValue("RunStamp",false);
    }
    static void Change(int i,int mode){
        using(var hive=Machine())
        using(var owner=hive.CreateSubKey(Store))
        using(var key=hive.CreateSubKey(PolicyPath(i))){
            string name=PolicyName(i);
            bool ours=object.Equals(owner.GetValue(name),1);
            object current=key.GetValue(name);
            var action=Rules.PolicyAction(ours,current,i,mode>0);
            if(action=="conflict" && mode>0)throw new IOException("External policy preserved.");
            Exception recoveryError=null;
            try{
                if(i==0)EdgeStrict(owner,mode==2);
                else ProfileStrict(owner,mode==2);
            }catch(Exception ex){
                if(mode!=0)throw;
                recoveryError=ex;
            }
            if(action=="conflict")throw new IOException("External policy preserved. Review policy ownership.");
            if(action=="set"){
                owner.SetValue(name,1); // V2 marker records an originally absent value
                owner.Flush();
                key.SetValue(name,i);
                if(!object.Equals(key.GetValue(name),i))throw new IOException("Policy verification failed.");
            }
            if(mode==0 && ours){
                if(action=="delete")key.DeleteValue(name,false);
                if(key.GetValue(name)!=null)throw new IOException("Policy restore failed.");
                owner.DeleteValue(name,false);
            }
            if(recoveryError!=null)throw recoveryError;
        }
    }
    static int Helper(string arg){
        using(var gate=new System.Threading.Mutex(false,@"Global\StayGone.PolicyWriter")){
            if(!gate.WaitOne(0))return 5;
            try{
                int result=0;
                if(arg=="/verify1"){
                    try{DefaultRun(delegate(RegistryKey run){if(Raw(run)!=null)throw new IOException("OneDriveSetup is present. Review the startup entry.");},false);
                        using(var hive=Machine())
                        using(var backup=hive.OpenSubKey(Store,true)){
                            if(backup!=null && backup.GetValue("RunData")!=null)
                                backup.SetValue("RunStamp",File.GetLastWriteTimeUtc(DefaultFile()).Ticks,RegistryValueKind.QWord);
                        }
                        return 0;}
                    catch(Exception ex){MessageBox.Show(ex.Message);return 4;}
                }
                for(int i=0;i<2;i++){
                    if(arg!="/restore" && !arg.EndsWith(i.ToString()))continue;
                    try{Change(i,arg.StartsWith("/strict")?2:arg.StartsWith("/protect")?1:0);}
                    catch(Exception ex){result=4;MessageBox.Show(ex.Message+" Review Overview. Partial changes may remain. Use Monitor only to retry recovery.","StayGone");}
                }
                return result;
            }finally{gate.ReleaseMutex();}
        }
    }
}
