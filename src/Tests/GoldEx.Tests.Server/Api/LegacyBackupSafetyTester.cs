using GoldEx.Server.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace GoldEx.Tests.Server.Api;

public sealed class LegacyBackupSafetyTester
{
    [Test]
    public void LegacyDownload_ReturnsGoneWithoutService()
    {
        var result = new BackupsController().DownloadAsync();
        Assert.That(result, Is.TypeOf<StatusCodeResult>());
        Assert.That(((StatusCodeResult)result).StatusCode, Is.EqualTo(410));
    }

    [Test]
    public void LegacyRestore_ReturnsGoneWithoutReadingUpload()
    {
        var result = new BackupsController().RestoreAsync();
        Assert.That(result, Is.TypeOf<StatusCodeResult>());
        Assert.That(((StatusCodeResult)result).StatusCode, Is.EqualTo(410));
    }
}
