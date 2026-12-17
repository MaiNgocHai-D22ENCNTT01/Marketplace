namespace Marketplace.WebClient.Controllers;

internal static class Uploads
{
    public static async Task<string?> Photo(IFormFile? file,CancellationToken ct)
    {
        if (file==null || file.Length>2097152 || file.ContentType is not ("image/png" or "image/jpeg")) return null;
        using var data=new MemoryStream();
        await file.CopyToAsync(data,ct);
        return $"data:{file.ContentType};base64,{Convert.ToBase64String(data.ToArray())}";
    }
}
