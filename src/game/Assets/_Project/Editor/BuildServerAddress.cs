using System;
using System.IO;
using System.Linq;
using MusicTycoon.Core.Net;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace MusicTycoon.Editor
{
    /// <summary>
    /// Puts the API address of <c>-apiServer https://...</c> into the build (Resources/ServerAddress.txt, git-ignored)
    /// and removes it afterwards. Without the argument the build keeps the default address of GameSession.
    /// </summary>
    internal sealed class BuildServerAddress : IDisposable
    {
        private const string Folder = "Assets/_Project/Core/Net/Resources";
        private static readonly string AssetPath = $"{Folder}/{GameSession.ServerAddressResource}.txt";

        public string Address { get; private set; }

        public static BuildServerAddress FromCommandLine()
        {
            AssetDatabase.DeleteAsset(AssetPath); // Left over when an earlier build was killed.
            var result = new BuildServerAddress();
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-apiServer");
            if (index < 0) return result;
            string address = args.ElementAtOrDefault(index + 1);
            if (!GameSession.IsAllowedServer(address))
                throw new BuildFailedException("Expected -apiServer https://host/ (no query or login).");
            Directory.CreateDirectory(Folder);
            File.WriteAllText(AssetPath, address.TrimEnd('/') + "/");
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport);
            result.Address = address;
            Debug.Log("Build server address: " + address);
            return result;
        }

        public void Dispose()
        {
            if (Address == null) return;
            AssetDatabase.DeleteAsset(AssetPath);
            AssetDatabase.DeleteAsset(Folder);
        }
    }
}
