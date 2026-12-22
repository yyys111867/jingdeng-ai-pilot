// 场景入口：运行时确保 GameController 存在，不需要在编辑器里搭场景。
// 表现层的各个 MonoBehaviour 由 GameController 在 Awake 里挂上（见 GameController.EnsureViews）。

using UnityEngine;

namespace JingDeng.Game
{
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Ensure()
        {
            if (GameController.Instance != null) return;
            var go = new GameObject("JingDeng");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<GameController>();
        }
    }
}
