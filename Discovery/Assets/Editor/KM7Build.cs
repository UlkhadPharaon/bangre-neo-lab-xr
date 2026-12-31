using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System;
using System.IO;

public static class KM7Build
{
    public static void Android()=>Build(false);
    public static void Bundle()=>Build(true);
    static string Required(string key)
    {
        var value=Environment.GetEnvironmentVariable(key);
        if(string.IsNullOrEmpty(value))throw new BuildFailedException("Missing "+key);
        return value;
    }

    public static void Brand()
    {
        var platform=NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(platform,"com.bangreneolab.discovery");
        PlayerSettings.productName="Bangre Néo Lab Discovery";
        PlayerSettings.bundleVersion="1.5.1";
        PlayerSettings.Android.bundleVersionCode=7;
        PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
        PlayerSettings.SplashScreen.showUnityLogo=false;
        PlayerSettings.SplashScreen.show=false;
        Texture2D Logo(string id)=>AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Brand/"+id+".png") ?? throw new BuildFailedException(id);
        void Set(PlatformIconKind kind,params Texture2D[] layers)
        {
            var slots=PlayerSettings.GetPlatformIcons(platform,kind);
            foreach(var icon in slots)icon.SetTextures(layers);
            PlayerSettings.SetPlatformIcons(platform,kind,slots);
        }
        Set(AndroidPlatformIconKind.Adaptive,Logo("Paper"),Logo("Adaptive"));
        AssetDatabase.SaveAssets();
    }
    static void Build(bool bundle)
    {
        Brand();
        bool publish=Environment.GetEnvironmentVariable("BNL_SIGN")=="production";
        if(publish)
        {
            string file=Path.GetFullPath(Required("BNL_KEYSTORE"));
            if(!File.Exists(file) || file.StartsWith(Directory.GetCurrentDirectory()+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Use a private keystore outside the project");
            PlayerSettings.Android.useCustomKeystore=true;
            PlayerSettings.Android.keystoreName=file;
            PlayerSettings.Android.keyaliasName=Required("BNL_ALIAS");
            PlayerSettings.Android.keystorePass=Required("BNL_STORE_PASS");
            PlayerSettings.Android.keyaliasPass=Required("BNL_KEY_PASS");
        }
        else PlayerSettings.Android.useCustomKeystore=false;
        EditorUserBuildSettings.buildAppBundle=bundle;
        EditorUserBuildSettings.development=false;
        string output="Builds/BangreNeoLab-Discovery-"+(publish?"Release":"QA")+(bundle?".aab":".apk");
        Debug.Log("BNL output="+output+" customSigning="+publish);
        try
        {
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[] {"Assets/NeoXR/Scenes/StereoBench.unity"},
                locationPathName=output,target=BuildTarget.Android,options=BuildOptions.None
            }).summary;
            Debug.Log($"KM7 result={result.result} errors={result.totalErrors} warnings={result.totalWarnings} bytes={result.totalSize}");
            if(result.result!=BuildResult.Succeeded)throw new BuildFailedException("KM7 build failed");
        }
        finally
        {
            if(publish){
                PlayerSettings.Android.keystorePass=PlayerSettings.Android.keyaliasPass="";
                PlayerSettings.Android.keyaliasName=PlayerSettings.Android.keystoreName="";
                PlayerSettings.Android.useCustomKeystore=false;
            }
        }
    }
}


