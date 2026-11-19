using System;
using System.Collections;
using System.Text;
using UnityEngine;

namespace MarketplaceRequestsGreenScreen;

/// <summary>
/// 常驻监视器：每 0.5 秒定位市场委托入口，调用游戏官方判断，
/// 有可交付委托时把入口屏幕的暖色色相映射成绿色（保留明暗/两色层次），否则恢复原样。
/// </summary>
internal sealed class GreenScreenWatcher : MonoBehaviour
{
    private const float CheckIntervalSeconds = 0.5f;

    private static GreenScreenWatcher? _current;

    private SpriteRenderer? _renderer;
    private SpriteRenderer? _notifRenderer;
    private Sprite? _originalSprite;
    private Sprite? _originalNotifSprite;
    private Sprite? _greenSprite;
    private Sprite? _greenNotifSprite;
    private Color _originalColor = Color.white;
    private Color _originalNotifColor = Color.white;
    private bool _hasOriginal;
    private bool _applied;
    private bool _greenBuildFailed;
    private bool _missingLogged;
    private Coroutine? _loop;

    internal static void RequestRefresh()
    {
        _current?.Evaluate();
    }

    internal static void RestoreCurrent()
    {
        _current?.ReleaseAll();
    }

    internal void Initialize()
    {
        if (_loop == null)
        {
            _loop = StartCoroutine(Loop());
        }
    }

    private void Awake()
    {
        _current = this;
    }

    private void OnDestroy()
    {
        ReleaseAll();
        if (ReferenceEquals(_current, this))
        {
            _current = null;
        }
    }

    private IEnumerator Loop()
    {
        var wait = new WaitForSeconds(CheckIntervalSeconds);
        while (true)
        {
            Evaluate();
            yield return wait;
        }
    }

    private void Evaluate()
    {
        try
        {
            if (!TryResolveRenderer())
            {
                return;
            }

            bool deliverable = DeliverableRequestQuery.HasDeliverableRequest(out string summary);
            if (deliverable == _applied)
            {
                return;
            }

            if (deliverable)
            {
                ApplyGreen();
                ModLog.Info($"市场委托可交付（{summary}），入口屏幕已变绿");
            }
            else
            {
                Restore();
                ModLog.Info($"市场委托不可交付（{summary}），入口屏幕已恢复原色");
            }
        }
        catch (Exception ex)
        {
            ModLog.Warn("更新入口绿屏状态时异常（本帧跳过）：" + ex);
        }
    }

    private bool TryResolveRenderer()
    {
        StorePC? storePc = null;
        PCUIManager? pcUi = PCUIManager.Instance;
        if (pcUi != null)
        {
            storePc = pcUi.storePC;
        }

        if (storePc == null)
        {
            StorePC[] candidates = Resources.FindObjectsOfTypeAll<StorePC>();
            for (int i = 0; i < candidates.Length; i++)
            {
                StorePC? candidate = candidates[i];
                if (candidate == null || candidate.gameObject == null)
                {
                    continue;
                }

                if (!candidate.gameObject.scene.IsValid())
                {
                    continue;
                }

                storePc = candidate;
                break;
            }
        }

        if (storePc == null)
        {
            ClearRenderer();
            return false;
        }

        SpriteRenderer? renderer = storePc.GetComponent<SpriteRenderer>();
        if (renderer == null)
        {
            if (!_missingLogged)
            {
                _missingLogged = true;
                ModLog.Warn("已找到市场委托入口，但它身上没有 SpriteRenderer；绿屏不生效");
            }

            ClearRenderer();
            return false;
        }

        SpriteRenderer? notifRenderer = null;
        GameObject? letter = storePc.letter;
        if (letter != null)
        {
            notifRenderer = letter.GetComponent<SpriteRenderer>();
        }

        if (!ReferenceEquals(_renderer, renderer))
        {
            ReleaseAll();

            _renderer = renderer;
            _notifRenderer = notifRenderer;
            _originalSprite = renderer.sprite;
            _originalColor = renderer.color;
            _originalNotifSprite = notifRenderer != null ? notifRenderer.sprite : null;
            _originalNotifColor = notifRenderer != null ? notifRenderer.color : Color.white;
            _hasOriginal = true;
            _applied = false;
            _greenBuildFailed = false;
            _missingLogged = false;

            string spriteName = renderer.sprite != null ? renderer.sprite.name : "<null>";
            string notifName = _originalNotifSprite != null ? _originalNotifSprite.name : "<null>";
            ModLog.Info(
                $"入口已定位：{GetPath(renderer.transform)} | sprite={spriteName} "
                + $"| 通知层={notifName} "
                + $"| 原色=({renderer.color.r:0.###},{renderer.color.g:0.###},{renderer.color.b:0.###},{renderer.color.a:0.###})");

            return true;
        }

        if (_originalSprite == null)
        {
            _originalSprite = renderer.sprite;
            _originalColor = renderer.color;
        }

        if (!ReferenceEquals(_notifRenderer, notifRenderer))
        {
            RestoreNotif();
            _notifRenderer = notifRenderer;
            _originalNotifSprite = notifRenderer != null ? notifRenderer.sprite : null;
            _originalNotifColor = notifRenderer != null ? notifRenderer.color : Color.white;
            DestroySprite(ref _greenNotifSprite);
        }

        return true;
    }

    private void ApplyGreen()
    {
        if (_renderer == null)
        {
            return;
        }

        if (!_greenBuildFailed && _greenSprite == null && _originalSprite != null)
        {
            if (GreenSpriteFactory.TryCreate(_originalSprite, out Sprite? sprite, out string error))
            {
                _greenSprite = sprite;
            }
            else
            {
                _greenBuildFailed = true;
                ModLog.Warn("入口绿色贴图生成失败，回退为整体染色：" + error);
            }
        }

        if (_notifRenderer != null && _originalNotifSprite != null && _greenNotifSprite == null)
        {
            if (GreenSpriteFactory.TryCreate(_originalNotifSprite, out Sprite? sprite, out string error))
            {
                _greenNotifSprite = sprite;
            }
            else
            {
                ModLog.Warn("通知层绿色贴图生成失败，通知层保持原样：" + error);
            }
        }

        if (_greenSprite != null)
        {
            _renderer.sprite = _greenSprite;
            _renderer.color = _originalColor;
        }
        else
        {
            _renderer.color = Color.green;
        }

        if (_notifRenderer != null)
        {
            if (_greenNotifSprite != null)
            {
                _notifRenderer.sprite = _greenNotifSprite;
                _notifRenderer.color = _originalNotifColor;
            }
            else if (_greenSprite == null)
            {
                _notifRenderer.color = Color.green;
            }
        }

        _applied = true;
    }

    private void Restore()
    {
        if (_renderer != null && _hasOriginal)
        {
            try
            {
                _renderer.sprite = _originalSprite;
                _renderer.color = _originalColor;
            }
            catch (Exception ex)
            {
                ModLog.Warn("恢复入口原样时异常： " + ex);
            }
        }

        RestoreNotif();
        _applied = false;
    }

    private void RestoreNotif()
    {
        if (_notifRenderer == null)
        {
            return;
        }

        try
        {
            _notifRenderer.sprite = _originalNotifSprite;
            _notifRenderer.color = _originalNotifColor;
        }
        catch (Exception ex)
        {
            ModLog.Warn("恢复通知层原样时异常： " + ex);
        }
    }

    private void ClearRenderer()
    {
        if (_renderer == null && _notifRenderer == null)
        {
            return;
        }

        ReleaseAll();
    }

    private void ReleaseAll()
    {
        Restore();
        DestroyGreenSprites();

        _renderer = null;
        _notifRenderer = null;
        _originalSprite = null;
        _originalNotifSprite = null;
        _hasOriginal = false;
        _applied = false;
        _greenBuildFailed = false;
    }

    private void DestroyGreenSprites()
    {
        DestroySprite(ref _greenSprite);
        DestroySprite(ref _greenNotifSprite);
    }

    private static void DestroySprite(ref Sprite? sprite)
    {
        if (sprite == null)
        {
            return;
        }

        Texture2D? texture = sprite.texture;
        UnityEngine.Object.Destroy(sprite);

        if (texture != null)
        {
            UnityEngine.Object.Destroy(texture);
        }

        sprite = null;
    }

    private static string GetPath(Transform transform)
    {
        if (transform == null)
        {
            return "<null>";
        }

        var builder = new StringBuilder(transform.name);
        for (Transform? parent = transform.parent; parent != null; parent = parent.parent)
        {
            builder.Insert(0, '/');
            builder.Insert(0, parent.name);
        }

        return builder.ToString();
    }
}
