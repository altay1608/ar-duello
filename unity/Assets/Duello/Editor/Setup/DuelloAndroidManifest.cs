// Android manifestinde derinlik sensörü zorunluluğunu kaldırır (oyun derinliksiz telefonlarda da çalışır; varsa kullanır).
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Android;
using UnityEngine;

namespace Duello.EditorTools
{
    public class DuelloAndroidManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 10000;   // ARCore'un kendi adımından sonra

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var f = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(f)) return;
            var s = File.ReadAllText(f);
            var n = Regex.Replace(s, @"\s*<uses-feature[^>]*com\.google\.ar\.core\.depth[^>]*/>", "");
            if (n != s) { File.WriteAllText(f, n); Debug.Log("[Duello] manifest: derinlik zorunluluğu kaldırıldı"); }
        }
    }
}
