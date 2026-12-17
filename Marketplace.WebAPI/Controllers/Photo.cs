namespace Marketplace.WebAPI.Controllers;

internal static class Photo
{
    public static bool Valid(string image)
    {
        if (string.IsNullOrWhiteSpace(image) || image.Length>2800000) return false;
        var comma=image.IndexOf(',');
        if (comma<0 || image[..comma] is not ("data:image/jpeg;base64" or "data:image/png;base64")) return false;
        try
        {
            var bytes=Convert.FromBase64String(image[(comma+1)..]);
            if(bytes.Length>2097152) return false;
            using var stream=new MemoryStream(bytes);
            VisualFeatures.Extract(stream);
            return true;
        }
        catch(Exception ex) when(ex is FormatException or InvalidDataException) { return false; }
    }
}
