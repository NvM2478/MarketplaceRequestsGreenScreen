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
    private Sprite? _sourceSprite;
    private Sprite? _sourceNotifSprite;
    private Sprite? _lastExternalSprite;
    private Sprite? _lastExternalNotifSprite;
    private Color _originalColor = Color.white;
    private Color _originalNotifColor = Color.white;
    private bool _hasOriginal;
    private bool _applied;
    private bool _greenBuildFailed;
    private bool _missingLogged;
    private bool _lostLogged;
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
                if (_applied)
                {
                    // 绿屏已应用：持续校验视觉是否被外部代码（皮肤 Mod、游戏本体高亮）覆盖，被覆盖则重新应用。
                    EnsureApplied();
                }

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
            if (_hasOriginal && !_lostLogged)
            {
                _lostLogged = true;
                ModLog.Info("入口对象丢失，持续查找中");
            }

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
            _lastExternalSprite = renderer.sprite;
            _lastExternalNotifSprite = notifRenderer != null ? notifRenderer.sprite : null;
            _hasOriginal = true;
            _applied = false;
            _greenBuildFailed = false;
            _missingLogged = false;
            _lostLogged = false;

            string spriteName = renderer.sprite != null ? renderer.sprite.name : "<null>";
            string notifName = _originalNotifSprite != null ? _originalNotifSprite.name : "<null>";
            ModLog.Info(
                $"入口已定位：{GetPath(renderer.transform)} | sprite={spriteName} "
                + $"| 通知层={notifName} "
                + $"| 原色=({renderer.color.r:0.###},{renderer.color.g:0.###},{renderer.color.b:0.###},{renderer.color.a:0.###})");

            return true;
        }

        // 原贴图资源被卸载时 _originalSprite 变为假 null；但若当前 sprite 是我们生成的绿 sprite，
        // 不能把它重拍成"原色"（否则恢复时永远恢复成绿色）。
        if (_originalSprite == null && renderer.sprite != _greenSprite)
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

        EnsureGreenSprite();
        EnsureNotifGreenSprite();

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

    /// <summary>
    /// 绿屏已应用期间的持续校验：发现 sprite/color 被外部代码（皮肤 Mod、游戏本体高亮等）改动时重新应用。
    /// 外部接管 sprite 时基于新外观重新生成绿版（跟随叠加），而不是对抗性写回旧绿。
    /// </summary>
    private void EnsureApplied()
    {
        if (_renderer == null)
        {
            return;
        }

        if (_greenSprite != null)
        {
            if (_renderer.sprite != _greenSprite)
            {
                if (_renderer.sprite != null)
                {
                    _lastExternalSprite = _renderer.sprite;
                    ModLog.Info("检测到入口视觉被外部接管，已基于新外观重新生成绿屏");
                    EnsureGreenSprite();
                }

                if (_greenSprite != null)
                {
                    _renderer.sprite = _greenSprite;
                    _renderer.color = _originalColor;
                }
                else
                {
                    // 基于新外观重新生成失败：保持外部 sprite，退回整体染色，不把入口置空。
                    _renderer.color = Color.green;
                }
            }
            else if (_renderer.color != _originalColor)
            {
                _renderer.color = _originalColor;
                ModLog.Info("检测到入口颜色被外部修改，已重新应用绿屏配色");
            }
        }
        else if (_greenBuildFailed && _renderer.color != Color.green)
        {
            // 无绿贴图时走整体染色回退；外部改色后重新染绿。
            _renderer.color = Color.green;
            ModLog.Info("检测到入口颜色被外部修改，已重新应用绿屏染色");
        }

        EnsureNotifApplied();
    }

    private void EnsureNotifApplied()
    {
        if (_notifRenderer == null)
        {
            return;
        }

        if (_greenNotifSprite != null)
        {
            if (_notifRenderer.sprite != _greenNotifSprite)
            {
                if (_notifRenderer.sprite != null)
                {
                    _lastExternalNotifSprite = _notifRenderer.sprite;
                    ModLog.Info("检测到通知层视觉被外部接管，已基于新外观重新生成绿屏");
                    EnsureNotifGreenSprite();
                }

                if (_greenNotifSprite != null)
                {
                    _notifRenderer.sprite = _greenNotifSprite;
                    _notifRenderer.color = _originalNotifColor;
                }
                // 重新生成失败时保持外部外观原样（与首次生成的"通知层保持原样"语义一致）。
            }
            else if (_notifRenderer.color != _originalNotifColor)
            {
                _notifRenderer.color = _originalNotifColor;
            }
        }
        else if (_greenSprite == null && _greenBuildFailed && _notifRenderer.color != Color.green)
        {
            // 主层和通知层都无绿贴图时通知层随主层一起染色。
            _notifRenderer.color = Color.green;
        }
    }

    /// <summary>
    /// 确保主层绿 sprite 有效：无缓存或外部外观已变化时，以最新外观为来源重新生成。
    /// </summary>
    private void EnsureGreenSprite()
    {
        Sprite? source = _lastExternalSprite != null ? _lastExternalSprite : _originalSprite;
        if (source == null || _greenBuildFailed)
        {
            return;
        }

        if (_greenSprite != null && _sourceSprite == source)
        {
            return;
        }

        DestroySprite(ref _greenSprite);
        if (GreenSpriteFactory.TryCreate(source, out Sprite? sprite, out string error))
        {
            _greenSprite = sprite;
            _sourceSprite = source;
        }
        else
        {
            _greenBuildFailed = true;
            ModLog.Warn("入口绿色贴图生成失败，回退为整体染色：" + error);
        }
    }

    /// <summary>
    /// 确保通知层绿 sprite 有效：无缓存或外部外观已变化时，以最新外观为来源重新生成。
    /// </summary>
    private void EnsureNotifGreenSprite()
    {
        Sprite? source = _lastExternalNotifSprite != null ? _lastExternalNotifSprite : _originalNotifSprite;
        if (_notifRenderer == null || source == null)
        {
            return;
        }

        if (_greenNotifSprite != null && _sourceNotifSprite == source)
        {
            return;
        }

        DestroySprite(ref _greenNotifSprite);
        if (GreenSpriteFactory.TryCreate(source, out Sprite? sprite, out string error))
        {
            _greenNotifSprite = sprite;
            _sourceNotifSprite = source;
        }
        else
        {
            ModLog.Warn("通知层绿色贴图生成失败，通知层保持原样：" + error);
        }
    }

    private void Restore()
    {
        if (_renderer != null && _hasOriginal)
        {
            try
            {
                // 写回最后观察到的外部外观（如皮肤 Mod 的皮肤），避免覆盖其他 Mod 的改动；
                // 该记录若已被外部销毁（假 null，例如装修 Mod 回退流程中的短命 sprite），退回快照兜底，防止入口消失。
                Sprite? restoreSprite = _lastExternalSprite != null ? _lastExternalSprite : _originalSprite;
                _renderer.sprite = restoreSprite;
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
            Sprite? restoreNotifSprite = _lastExternalNotifSprite != null ? _lastExternalNotifSprite : _originalNotifSprite;
            _notifRenderer.sprite = restoreNotifSprite;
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
        _sourceSprite = null;
        _sourceNotifSprite = null;
        _lastExternalSprite = null;
        _lastExternalNotifSprite = null;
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
