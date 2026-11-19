using HarmonyLib;
using UnityEngine;

namespace MarketplaceRequestsGreenScreen;

/// <summary>
/// 游戏原生 ModLoader 入口。
/// 只做三件事：挂 Harmony 补丁、创建常驻监视器、禁用时恢复并撤销。
/// </summary>
public sealed class MarketplaceRequestsGreenScreenMod : IMod
{
    internal const string HarmonyId = "com.brownsword.marketplacerequestsgreenscreen";

    private Harmony? _harmony;
    private GameObject? _watcherObject;

    public void Init(ModManifest manifest)
    {
        ModLog.Info($"初始化：清单 {manifest.ID} v{manifest.ModVersion}，目标游戏 0.46D");
    }

    public void OnEnable()
    {
        if (_harmony != null)
        {
            return;
        }

        _harmony = new Harmony(HarmonyId);
        _harmony.PatchAll(typeof(MarketplaceRequestsGreenScreenMod).Assembly);

        _watcherObject = new GameObject("MarketplaceRequestsGreenScreen.Watcher");
        Object.DontDestroyOnLoad(_watcherObject);
        GreenScreenWatcher watcher = _watcherObject.AddComponent<GreenScreenWatcher>();
        watcher.Initialize();

        ModLog.Info("已启用：有可交付市场委托时，入口屏幕整体变绿");
    }

    public void OnDisable()
    {
        GreenScreenWatcher.RestoreCurrent();

        if (_watcherObject != null)
        {
            Object.Destroy(_watcherObject);
            _watcherObject = null;
        }

        _harmony?.UnpatchAll(HarmonyId);
        _harmony = null;

        ModLog.Info("已禁用：入口屏幕恢复原色");
    }
}
