using System;
class Tests {
    static int count;
    static void Check(bool ok){count++;if(!ok)throw new Exception("Test failed");}
    static void Main(){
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
        Console.WriteLine(count+" checks passed");
    }
}
