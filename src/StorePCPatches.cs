using HarmonyLib;

namespace MarketplaceRequestsGreenScreen;

/// <summary>
/// 在游戏自己刷新市场委托的时机立即检查一次；0.5 秒轮询只作兜底。
/// </summary>
[HarmonyPatch(typeof(PCUIManager), "Start")]
internal static class PcUiStartPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        GreenScreenWatcher.RequestRefresh();
    }
}

[HarmonyPatch(typeof(StorePC), "RefreshState")]
internal static class StorePcRefreshStatePatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        GreenScreenWatcher.RequestRefresh();
    }
}

[HarmonyPatch(typeof(StorePC), "SetState")]
internal static class StorePcSetStatePatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        GreenScreenWatcher.RequestRefresh();
    }
}

[HarmonyPatch(typeof(StoreRequestElement), "Init")]
internal static class StoreRequestElementInitPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        GreenScreenWatcher.RequestRefresh();
    }
}
