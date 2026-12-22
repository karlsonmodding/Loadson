using UnityEditor;
using System.IO;
using System.Diagnostics;

public class bundleExporter
{
    [MenuItem("Assets/Build AssetBundles")]
    static void BuildAllAssetBundles()
    {
        string assetBundleDirectory = "Assets/AssetBundles";
        if (!Directory.Exists(assetBundleDirectory))
            Directory.CreateDirectory(assetBundleDirectory);
        BuildPipeline.BuildAssetBundles(assetBundleDirectory,
                                        BuildAssetBundleOptions.None,
                                        BuildTarget.StandaloneWindows);
        string wpath = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "AssetBundles");
        foreach (var f in Directory.GetFiles(wpath))
            if(new FileInfo(f).Length <= 1005) File.Delete(f);
        Process.Start("explorer.exe", wpath);
    }
}