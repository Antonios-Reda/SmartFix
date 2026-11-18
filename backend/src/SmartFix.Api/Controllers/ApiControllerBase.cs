using Microsoft.AspNetCore.Mvc;
using SmartFix.Application.DTOs;

namespace SmartFix.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected static UploadedFile ToUpload(IFormFile file) => new(file.OpenReadStream(), file.FileName, file.Length);

    protected static IReadOnlyList<UploadedFile> ToUploads(IEnumerable<IFormFile>? files) =>
        files?.Select(ToUpload).ToList() ?? new List<UploadedFile>();

    protected static int ClampPage(int page) => page < 1 ? 1 : page;
    protected static int ClampPageSize(int pageSize, int max = 50) => pageSize < 1 ? 20 : Math.Min(pageSize, max);
}
