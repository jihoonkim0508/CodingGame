using System;
using System.IO;
using UnityEditor;

namespace CodingGame.Art.EnemyRobots
{
    internal static class EnemyArtAssetUtility
    {
        public static void EnsureFolder(string path)
        {
            path=path.Replace('\\','/');
            if(AssetDatabase.IsValidFolder(path))return;
            if(!path.StartsWith("Assets/",StringComparison.Ordinal))throw new ArgumentException("Art asset folders must be below Assets.",nameof(path));
            var parent=Path.GetDirectoryName(path).Replace('\\','/');EnsureFolder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        }
    }
}
