using System;
using System.IO;
static class Rules {
    public static string[] ProbeFields(string line){
        return line.Split(new char[]{'|'},StringSplitOptions.None);
    }
    public static bool EdgeTarget(string path,string[] roots,int processSession,int currentSession){
        if(processSession!=currentSession || currentSession<=0)return false;
        foreach(string root in roots){
            if(!String.IsNullOrEmpty(root)&&String.Equals(path,root.TrimEnd(new char[]{'\\'})+"\\"+Target(true),StringComparison.OrdinalIgnoreCase))return true;
        }
        return false;
    }
    public static bool UpdateRisk(string first,string second){
        return String.Equals(first,"Disabled",StringComparison.OrdinalIgnoreCase)&&String.Equals(second,"Disabled",StringComparison.OrdinalIgnoreCase);
    }
    public static string PolicyAction(bool ours,object current,int expected,bool enable){
        if(current==null)return enable?"set":"keep";
        if(!ours)return enable?"conflict":"keep";
        if(!object.Equals(current,expected))return "conflict";
        return enable?"keep":"delete";
    }
    public static bool SafeRestore(string current,string original,string applied){
        return !String.IsNullOrEmpty(original) && (current==original || (applied!=null && current==applied));
    }
    public static bool MayRemove(bool requested,bool protectedApp){
        return requested && !protectedApp;
    }
    public static string Target(bool edge) {
        return edge ? @"Microsoft\Edge\Application\msedge.exe" : @"Microsoft\OneDrive\OneDrive.exe";
    }
    public static string Next(string previous, bool present, bool auto) {
        if (!present) return "Absent";
        if (previous=="Absent") return auto ? "Removing" : "Returned";
        return previous=="Unknown" ? "Present" : previous;
    }
    public static string Arguments(bool edge, bool machine) {
        if (!edge) return "/uninstall" + (machine ? " /allusers" : "");
        return "--uninstall --msedge --channel=stable --verbose-logging --force-uninstall" + (machine ? " --system-level" : "");
    }
}
