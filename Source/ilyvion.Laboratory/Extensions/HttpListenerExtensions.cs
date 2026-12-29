// HttpListenerExtensions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Net;

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 27, 0)]
public static class HttpListenerExtensions
{
    [SinceVersion(0, 27, 0)]
    public static void WriteBytes(this HttpListenerResponse response, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(data);

        response.ContentLength64 = data.LongLength;
        response.OutputStream.Write(data, 0, data.Length);
    }

    /// <summary>
    /// Writes <paramref name="data"/> as the response body, with a content type picked from the
    /// extension of <paramref name="path"/>. HTML, CSS, JavaScript, CSV and plain text are declared
    /// as UTF-8.
    /// </summary>
    [SinceVersion(0, 27, 0)]
    public static void WriteFile(this HttpListenerResponse response, string path, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(path);

        response.ContentType = ContentTypeForPath(path);
        response.WriteBytes(data);
    }

    /// <summary>
    /// The URL's path split into its non-empty segments, e.g. <c>["api", "items"]</c> for
    /// <c>/api/items/</c>.
    /// </summary>
    [SinceVersion(0, 27, 0)]
    public static string[] PathParts(this Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);

        return url.AbsolutePath.Split(['/'], StringSplitOptions.RemoveEmptyEntries);
    }

    internal static string ContentTypeForPath(string path) =>
        Path.GetExtension(path).ToUpperInvariant() switch
        {
            ".HTML" => "text/html; charset=utf-8",
            ".CSS" => "text/css; charset=utf-8",
            ".JS" or ".MJS" => "application/javascript; charset=utf-8",
            ".CSV" => "text/csv; charset=utf-8",
            ".TXT" => "text/plain; charset=utf-8",
            // JSON is always UTF-8, and XML and SVG files declare their own encoding.
            ".JSON" or ".MAP" => "application/json",
            ".XML" => "application/xml",
            ".SVG" => "image/svg+xml",
            ".PNG" => "image/png",
            ".JPG" or ".JPEG" => "image/jpeg",
            ".GIF" => "image/gif",
            ".WEBP" => "image/webp",
            ".ICO" => "image/x-icon",
            ".WOFF" => "font/woff",
            ".WOFF2" => "font/woff2",
            _ => "application/octet-stream",
        };
}
