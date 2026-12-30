using System;
using System.IO;
static class Rules {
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
