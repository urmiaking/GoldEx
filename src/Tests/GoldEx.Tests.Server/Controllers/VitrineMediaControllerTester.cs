using GoldEx.Server.Controllers;
using SkiaSharp;

namespace GoldEx.Tests.Server.Controllers;

public class VitrineMediaControllerTester
{
    [Test]
    public void BackgroundIsResizedAndEncodedAsJpeg()
    {
        using var bitmap = new SKBitmap(2400, 1200);
        bitmap.Erase(SKColors.DarkGreen);
        using var source = SKImage.FromBitmap(bitmap);
        using var png = source.Encode(SKEncodedImageFormat.Png, 100);
        using var input = new MemoryStream(png.ToArray());

        var result = VitrineMediaController.CreateBackground(input);

        Assert.That(result, Is.Not.Null);
        using var output = new MemoryStream(result!);
        using var codec = SKCodec.Create(output);
        Assert.That(codec, Is.Not.Null);
        Assert.That(codec!.EncodedFormat, Is.EqualTo(SKEncodedImageFormat.Jpeg));
        Assert.That(codec.Info.Width, Is.EqualTo(1600));
        Assert.That(codec.Info.Height, Is.EqualTo(800));
    }

    [Test]
    public void InvalidImageIsRejected()
    {
        using var input = new MemoryStream([1, 2, 3]);
        Assert.That(VitrineMediaController.CreateBackground(input), Is.Null);
    }
}
