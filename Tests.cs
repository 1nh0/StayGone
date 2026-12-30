using System;
class Tests {
    static void Check(bool ok){if(!ok)throw new Exception("Test failed");}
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
        Console.WriteLine("14 checks passed");
    }
}
