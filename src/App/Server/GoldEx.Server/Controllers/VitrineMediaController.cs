using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using SkiaSharp;
using GoldEx.Shared.Constants;

namespace GoldEx.Server.Controllers;

[ApiController]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Vitrine)]
[Route("api/vitrine/media")]
public sealed class VitrineMediaController(IWebHostEnvironment environment, IMemoryCache cache) : ControllerBase
{
    private static readonly SemaphoreSlim DecodeSlots = new(2);

    [HttpGet("stores/{storeId:guid}/background/{extension}")]
    public async Task<IActionResult> GetBackgroundAsync(Guid storeId, string extension, CancellationToken cancellationToken)
    {
        if (extension.ToLowerInvariant() is not ("jpg" or "jpeg" or "png" or "webp"))
            return NotFound();

        var relativePath = $"uploads/stores/{storeId}/background.{extension}";
        var file = new FileInfo(Path.Combine(environment.ContentRootPath, relativePath));
        if (!file.Exists)
            return NotFound();

        var key = $"vitrine-background-v1:{file.FullName}:{file.Length}:{file.LastWriteTimeUtc.Ticks}";
        Response.Headers.CacheControl = "public, max-age=60, must-revalidate";
        if (cache.TryGetValue<byte[]>(key, out var cached) && cached is not null)
            return File(cached, "image/jpeg");

        await DecodeSlots.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue<byte[]>(key, out cached) && cached is not null)
                return File(cached, "image/jpeg");

            using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var image = CreateBackground(stream);
            if (image is null)
            {
                Response.Headers.CacheControl = "no-store";
                return Redirect("/" + relativePath);
            }

            cache.Set(key, image, TimeSpan.FromMinutes(30));
            return File(image, "image/jpeg");
        }
        catch (IOException)
        {
            return NotFound();
        }
        finally
        {
            DecodeSlots.Release();
        }
    }

    internal static byte[]? CreateBackground(Stream stream)
    {
        using var codec = SKCodec.Create(stream);
        if (codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0 ||
            (long)codec.Info.Width * codec.Info.Height > 40_000_000)
            return null;

        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
            return null;

        var origin = codec.EncodedOrigin;
        var swapped = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or
            SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var width = swapped ? info.Height : info.Width;
        var height = swapped ? info.Width : info.Height;
        var scale = Math.Min(1d, 1600d / Math.Max(width, height));
        var targetWidth = Math.Max(1, (int)Math.Round(width * scale));
        var targetHeight = Math.Max(1, (int)Math.Round(height * scale));
        using var surface = SKSurface.Create(new SKImageInfo(targetWidth, targetHeight));
        if (surface is null)
            return null;

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        canvas.Scale((float)targetWidth / width, (float)targetHeight / height);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Translate(info.Width, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.Translate(info.Width, info.Height);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Translate(0, info.Height);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(info.Height, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(info.Height, info.Width);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, info.Width);
                canvas.RotateDegrees(-90);
                break;
        }

        using var paint = new SKPaint { IsAntialias = true };
        using var source = SKImage.FromBitmap(bitmap);
        canvas.DrawImage(source, new SKRect(0, 0, info.Width, info.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 82);
        return data?.ToArray();
    }
}
