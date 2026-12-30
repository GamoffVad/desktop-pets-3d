using System.IO;
using System.Net;
namespace Dvadtsatka;

internal enum TextFormattingMode { Ideal, Display }

internal static class LegacySite
{
    // Only the optional user-added bookmark icon needs an HTTP client.
    public static byte[] Read(Uri address, int limit)
    {
        if (address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp) throw new WebException();
        var request = (HttpWebRequest)WebRequest.Create(address);
        request.UserAgent = "Mozilla/5.0";
        request.Timeout = 5000; request.ReadWriteTimeout = 8000;
        request.MaximumAutomaticRedirections = 4;
        using var response = request.GetResponse();
        if (response.ContentLength > limit) throw new WebException();
        using var stream = response.GetResponseStream();
        using var output = new MemoryStream();
        var bytes = new byte[8192];
        int n;
        while ((n = stream.Read(bytes, 0, bytes.Length)) > 0)
        {
            if (n + output.Length > limit) throw new WebException();
            output.Write(bytes, 0, n);
        }
        return output.ToArray();
    }
}
