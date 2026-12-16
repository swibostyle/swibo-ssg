using System.Text.Json;

namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// Writes answers that are not pages in the form the host reads.
/// </summary>
internal static class ResultJson
{
    public static byte[] Write(ResponseResult response)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("status", response.Status);
            if (response.ContentType is not null)
            {
                writer.WriteString("contentType", response.ContentType);
            }

            if (response.Location is not null)
            {
                writer.WriteString("location", response.Location);
            }

            if (response.Body is not null)
            {
                writer.WriteString("body", response.Body);
            }

            writer.WriteEndObject();
        }

        return stream.ToArray();
    }
}
