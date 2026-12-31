using System;
class Tests {
    static int count;
    static void Check(bool ok){count++;if(!ok)throw new Exception("Test failed");}
    static void CheckFrameworkCalls(){
        var module=System.Reflection.Assembly.LoadFrom("StayGone.exe").ManifestModule;
        bool checkedSplit=false,checkedTrim=false;
        // MemberRef tokens are contiguous. Framework 4.8 requires char arrays here.
        for(int i=1;;i++){
            System.Reflection.MemberInfo member;
            try{member=module.ResolveMember(0x0a000000+i);}
            catch(ArgumentOutOfRangeException){break;}
            if(member.DeclaringType!=typeof(string))continue;
            if(member.Name!="Split" && member.Name!="TrimEnd")continue;
            var parameters=((System.Reflection.MethodBase)member).GetParameters();
            Check(parameters.Length>0 && parameters[0].ParameterType==typeof(char[]));
            checkedSplit |= member.Name=="Split";
            checkedTrim |= member.Name=="TrimEnd";
        }
        Check(checkedSplit && checkedTrim);
    }
    static void Main(){
        CheckFrameworkCalls();
        var service=Rules.ProbeFields("S|edgeupdate|Stopped|Disabled");
        Check(service.Length==4 && service[3]=="Disabled");
        var task=Rules.ProbeFields("T|EdgeUpdate|Ready|");
        Check(task.Length==4 && task[3]=="");
        Check(Rules.ProbeFields("E|Update tasks|Task query failed").Length==3);
        Check(Rules.Next("Unknown",true,true)=="Present");
        Check(Rules.Next("Unknown",false,false)=="Absent");
        Check(Rules.Next("Present",false,true)=="Absent");
        Check(Rules.Next("Absent",true,false)=="Returned");
        Check(Rules.Next("Returned",true,true)=="Returned");
        Check(Rules.Next("Absent",true,true)=="Removing");
        Check(Rules.Next("Still present",true,true)=="Still present");
        Check(Rules.Next("Removing",false,true)=="Absent");
        Check(Rules.Target(true)==@"Microsoft\Edge\Application\msedge.exe");
        Check(Rules.Arguments(true,true)=="--uninstall --msedge --channel=stable --verbose-logging --force-uninstall --system-level");
        Check(Rules.Arguments(false,false)=="/uninstall");
        Check(Rules.Arguments(true,false)=="--uninstall --msedge --channel=stable --verbose-logging --force-uninstall");
        Check(Rules.Arguments(false,true)=="/uninstall /allusers");
        Check(Rules.Target(false)==@"Microsoft\OneDrive\OneDrive.exe");
        foreach(int value in new[]{0,1}){
            Check(Rules.PolicyAction(false,null,value,true)=="set");
            Check(Rules.PolicyAction(true,null,value,true)=="set");
            Check(Rules.PolicyAction(false,value,value,true)=="conflict");
            Check(Rules.PolicyAction(false,value,value,false)=="keep");
            Check(Rules.PolicyAction(true,value,value,false)=="delete");
            Check(Rules.PolicyAction(true,value,value,true)=="keep");
            Check(Rules.PolicyAction(true,1-value,value,false)=="conflict");
            Check(Rules.PolicyAction(true,value.ToString(),value,false)=="conflict");
            Check(Rules.PolicyAction(true,null,value,false)=="keep");
        }
        Check(Rules.SafeRestore("old","old","new"));
        Check(Rules.SafeRestore("new","old","new"));
        Check(!Rules.SafeRestore("other","old","new"));
        Check(!Rules.SafeRestore(null,"old",null));
        Check(!Rules.SafeRestore("new",null,"new"));
        Check(!Rules.MayRemove(true,true));
        Check(!Rules.MayRemove(false,false));
        Check(Rules.MayRemove(true,false));
        string[] roots={@"C:\Program Files (x86)",@"C:\Users\Example\AppData\Local\"};
        string edge=roots[0]+@"\Microsoft\Edge\Application\msedge.exe";
        Check(Rules.EdgeTarget(edge,roots,1,1));
        Check(Rules.EdgeTarget(edge.ToUpperInvariant(),roots,2,2));
        Check(Rules.EdgeTarget(roots[1]+Rules.Target(true),roots,1,1));
        Check(!Rules.EdgeTarget(edge,roots,2,1));
        Check(!Rules.EdgeTarget(edge,roots,0,0));
        Check(!Rules.EdgeTarget(edge.Replace("msedge.exe","msedgewebview2.exe"),roots,1,1));
        Check(!Rules.EdgeTarget(@"C:\Temp\msedge.exe",roots,1,1));
        Check(!Rules.EdgeTarget(edge+".bak",roots,1,1));
        Check(!Rules.EdgeTarget(null,roots,1,1));
        Check(Rules.UpdateRisk("Disabled","disabled"));
        Check(!Rules.UpdateRisk("Stopped","Stopped"));
        Check(!Rules.UpdateRisk("Manual","Disabled"));
        Check(!Rules.UpdateRisk("Disabled",null));
        Console.WriteLine(count+" checks passed");
    }
}
