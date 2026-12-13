using GoldEx.Sdk.Common;
using GoldEx.Sdk.Server.Api;
using GoldEx.Shared.Routings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoldEx.Server.Controllers;

// Legacy clients must never receive a shared-database backup or trigger a SQL restore.
[Route(ApiRoutes.Backups.Base)]
[Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}")]
public class BackupsController : ApiControllerBase
{
    [HttpGet(ApiRoutes.Backups.GetFile)]
    public IActionResult DownloadAsync() => StatusCode(410);

    // Do not bind or persist an uploaded file for the retired endpoint.
    [HttpPost(ApiRoutes.Backups.Restore)]
    public IActionResult RestoreAsync() => StatusCode(410);
}
