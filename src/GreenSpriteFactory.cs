using System;
using UnityEngine;

namespace MarketplaceRequestsGreenScreen;

/// <summary>
/// 把入口贴图的暖色色相映射成绿色，保留原图的明暗与饱和度层次。
/// 入口贴图在游戏里是只读的，所以先用显卡复制到临时画布，再读回内存处理。
/// </summary>
internal static class GreenSpriteFactory
{
    private const float MinSaturation = 0.2f;
    private const float GreenHue = 0.33f;

    internal static bool TryCreate(Sprite? source, out Sprite? greenSprite, out string error)
    {
        greenSprite = null;
        error = string.Empty;

        if (source == null)
        {
            error = "sprite 为空";
            return false;
        }

        Texture2D? sourceTexture = source.texture;
        if (sourceTexture == null)
        {
            error = "sprite 没有纹理";
            return false;
        }

        int width = sourceTexture.width;
        int height = sourceTexture.height;
        if (width <= 0 || height <= 0)
        {
            error = "纹理尺寸无效";
            return false;
        }

        Rect textureRect = source.textureRect;
        if (Mathf.Abs(textureRect.x) > 0.01f
            || Mathf.Abs(textureRect.y) > 0.01f
            || Mathf.Abs(textureRect.width - width) > 0.01f
            || Mathf.Abs(textureRect.height - height) > 0.01f)
        {
            error = "sprite 使用图集子区域，暂不支持";
            return false;
        }

        Texture2D? readable = null;
        Texture2D? output = null;
        RenderTexture? temporary = null;
        RenderTexture? previous = RenderTexture.active;

        try
        {
            temporary = RenderTexture.GetTemporary(
                width,
                height,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Default);
            Graphics.Blit(sourceTexture, temporary);
            RenderTexture.active = temporary;

            readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            readable.Apply(false, false);

            Color32[] pixels = readable.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 pixel = pixels[i];
                if (pixel.a == 0)
                {
                    continue;
                }

                Color.RGBToHSV(pixel, out float hue, out float saturation, out float value);
                if (saturation < MinSaturation)
                {
                    continue;
                }

                Color mapped = Color.HSVToRGB(GreenHue, saturation, value);
                pixels[i] = new Color32(
                    ToByte(mapped.r),
                    ToByte(mapped.g),
                    ToByte(mapped.b),
                    pixel.a);
            }

            output = new Texture2D(width, height, TextureFormat.RGBA32, false);
            output.SetPixels32(pixels);
            output.Apply(false, false);
            output.filterMode = sourceTexture.filterMode;
            output.wrapMode = sourceTexture.wrapMode;

            Vector2 pivot = new Vector2(
                source.pivot.x / source.rect.width,
                source.pivot.y / source.rect.height);

            greenSprite = Sprite.Create(
                output,
                source.rect,
                pivot,
                source.pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);

            if (greenSprite == null)
            {
                error = "Sprite.Create 返回空";
                UnityEngine.Object.Destroy(output);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.GetType().Name + ": " + ex.Message;

            if (greenSprite != null)
            {
                UnityEngine.Object.Destroy(greenSprite);
                greenSprite = null;
            }

            if (output != null)
            {
                UnityEngine.Object.Destroy(output);
            }

            return false;
        }
        finally
        {
            RenderTexture.active = previous;

            if (temporary != null)
            {
                RenderTexture.ReleaseTemporary(temporary);
            }

            if (readable != null)
            {
                UnityEngine.Object.Destroy(readable);
            }
        }
    }

    private static byte ToByte(float value)
    {
        return (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
    }
}
