using System;
using System.Collections.Generic;

namespace MarketplaceRequestsGreenScreen;

/// <summary>
/// 只调用游戏官方的“这条委托能否交付”判断，不自己检查库存、不重写交付规则。
/// </summary>
internal static class DeliverableRequestQuery
{
    internal static bool HasDeliverableRequest(out string summary)
    {
        summary = "没有玩家商店";

        try
        {
            PlayerStore? store = PlayerStore.Instance;
            if (store == null)
            {
                return false;
            }

            List<StoreRequest>? requests = store.storeRequests;
            if (requests == null || requests.Count == 0)
            {
                summary = "没有进行中的市场委托";
                return false;
            }

            for (int i = 0; i < requests.Count; i++)
            {
                StoreRequest? request = requests[i];
                if (request == null)
                {
                    continue;
                }

                if (request.CanFillRequest())
                {
                    summary = $"{requests.Count} 条委托中「{GetRequestLabel(request)}」可交付";
                    return true;
                }
            }

            summary = $"{requests.Count} 条委托都不可交付";
            return false;
        }
        catch (Exception ex)
        {
            summary = "检查可交付委托时异常";
            ModLog.Warn("检查可交付委托时异常（按不可交付处理）：" + ex);
            return false;
        }
    }

    private static string GetRequestLabel(StoreRequest request)
    {
        if (!string.IsNullOrEmpty(request.title))
        {
            return request.title;
        }

        return string.IsNullOrEmpty(request.id) ? "<无标题>" : request.id;
    }
}
