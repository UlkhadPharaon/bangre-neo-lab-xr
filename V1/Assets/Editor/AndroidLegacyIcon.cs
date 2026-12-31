#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEngine;

// Android 8+ resolves the adaptive resources. Replace Unity's legacy mdpi
// fallback too, for desktop file viewers and package inspection utilities.
public sealed class AndroidLegacyIcon : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 990;
    public void OnPostGenerateGradleAndroidProject(string unityLibrary)
    {
        var resources=Path.GetFullPath(Path.Combine(unityLibrary,"..","launcher","src","main","res"));
        if(!Directory.Exists(resources))return;
        foreach(var folder in Directory.GetDirectories(resources,"mipmap-*")){
            var path=Path.Combine(folder,"app_icon.png");
            if(File.Exists(path))File.Copy(Path.Combine(Application.dataPath,"Brand","Launcher.png"),path,true);
        }
    }
}
#endif
