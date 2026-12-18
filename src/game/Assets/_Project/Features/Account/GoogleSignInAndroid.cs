using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace MusicTycoon.Features.Account
{
    /// <summary>
    /// Plugs the Android Credential Manager bridge (Android/GoogleSignIn.androidlib) into <see cref="GoogleSignIn"/>.
    /// Active only on Android devices and only when Resources/GoogleWebClientId.txt holds the web OAuth client id;
    /// otherwise the Google buttons keep saying "준비 중". The server must accept the same id
    /// (MUSIC_TYCOON_GOOGLE_CLIENT_IDS).
    /// </summary>
    public sealed class GoogleSignInAndroid : MonoBehaviour
    {
#if UNITY_ANDROID // The Java bridge classes stay out of iOS and desktop builds.
        private static readonly ConcurrentQueue<Action> mainThread = new();

#if !ARTIST_ON_LOCAL
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
#endif
        private static void Install()
        {
#if !UNITY_EDITOR
            var config = Resources.Load<TextAsset>("GoogleWebClientId");
            string clientId = config == null ? "" : config.text.Trim();
            if (string.IsNullOrEmpty(clientId)) return;
            var go = new GameObject("Google sign-in");
            DontDestroyOnLoad(go);
            go.AddComponent<GoogleSignInAndroid>();
            GoogleSignIn.Provider = (ok, fail) => Call("request", clientId, ok, fail);
            GoogleSignIn.SilentProvider = (ok, fail) => Call("requestSilent", clientId, ok, fail);
#endif
        }

        private static void Call(string method, string clientId, Action<string> ok, Action<string> fail)
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass("com.musictycoon.google.GoogleIdTokenBridge");
                bridge.CallStatic(method, activity, clientId, new Callback(ok, fail));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Google sign-in failed to start: " + e.Message);
                fail?.Invoke("Google 로그인을 시작하지 못했어요.");
            }
        }

        // The Java callbacks arrive on a background thread; Unity objects are touched only here.
        private void Update()
        {
            while (mainThread.TryDequeue(out var action)) action();
        }

        private sealed class Callback : AndroidJavaProxy
        {
            private readonly Action<string> ok, fail;

            public Callback(Action<string> ok, Action<string> fail)
                : base("com.musictycoon.google.GoogleIdTokenBridge$Callback")
            {
                this.ok = ok;
                this.fail = fail;
            }

            // Names match the Java interface methods.
            public void onToken(string idToken) => mainThread.Enqueue(() => ok?.Invoke(idToken));
            public void onError(string message) => mainThread.Enqueue(() => fail?.Invoke(message));
        }
#endif
    }
}
