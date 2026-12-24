#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

/// <summary>iOS asks the player before an app may reach other devices on the network; this is the reason shown.</summary>
public static class MobileNetworkSettings
{
    [PostProcessBuild]
    public static void AddReason(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string file = Path.Combine(path, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(file);
        plist.root.SetString("NSLocalNetworkUsageDescription", "Used to host or join a poker table on your network.");
        plist.WriteToFile(file);
    }
}
#endif
