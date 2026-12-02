using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Doorstop
{
    public static class Entrypoint
    {
        public static void Start()
        {
            try
            {
                MaydayBroadcast.BroadcastLog.Info("BOOT: Doorstop entry reached.");
                MaydayBroadcast.BroadcastBootstrap.Subscribe();
            }
            catch (Exception ex)
            {
                MaydayBroadcast.BroadcastLog.Error(ex);
            }
        }
    }
}

namespace MaydayBroadcast
{
    internal static class BroadcastBootstrap
    {
        public static void Subscribe()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        private static void Attach(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= Attach;
            try
            {
                // Client -> server relay over a raw Mirror message. Purely additive: if the host
                // handler cannot be registered we lose the non-host path instead of failing to load.
                try
                {
                    ChatRelay.Install();
                }
                catch (Exception ex)
                {
                    BroadcastLog.Warn("broadcast relay failed: " + ex.Message);
                }

                var host = new GameObject("Mayday Broadcast");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<ChatBox>();
                BroadcastLog.Info("READY 1.0.0");

                RunSelfTestIfRequested();
            }
            catch (Exception ex)
            {
                BroadcastLog.Error(ex);
            }
        }

        private static void RunSelfTestIfRequested()
        {
            foreach (var arg in Environment.GetCommandLineArgs())
            {
                if (!string.Equals(arg, "-mdep-broadcast-selftest", StringComparison.OrdinalIgnoreCase))
                    continue;

                BroadcastLog.Info("BROADCAST RELAY SELFTEST " + ChatRelay.SelfTest());
                Application.Quit();
                return;
            }
        }
    }

    internal static class BroadcastLog
    {
        private static readonly string LogPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "MaydayBroadcast.log");

        public static void Info(string text) => Write("INFO", text);
        public static void Warn(string text) => Write("WARN", text);
        public static void Error(object value) => Write("ERROR", value.ToString());

        private static void Write(string level, string text)
        {
            string message = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {text}";
            try
            {
                File.AppendAllText(LogPath, message + Environment.NewLine);
            }
            catch (IOException)
            {
                Debug.LogWarning(message);
            }
            catch (UnauthorizedAccessException)
            {
                Debug.LogWarning(message);
            }
        }
    }
}
