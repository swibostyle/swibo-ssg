using System.Text.Json;

namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// Writes host calls in the form the host reads.
/// </summary>
internal static class HostCallJson
{
    public static byte[] Write(HostCall call)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            switch (call)
            {
                case PostFormCall post:
                    writer.WriteString("call", "postForm");
                    WriteText(writer, "url", post.Url);
                    writer.WriteStartArray("fields");
                    foreach (var (name, value) in post.Fields)
                    {
                        writer.WriteStartObject();
                        writer.WriteString("name", name);
                        WriteText(writer, "value", value);
                        writer.WriteEndObject();
                    }

                    writer.WriteEndArray();
                    break;
                case PostJsonCall post:
                    writer.WriteString("call", "postJson");
                    WriteText(writer, "url", post.Url);
                    writer.WriteString("json", post.Json);
                    break;
                case RecallCall recall:
                    writer.WriteString("call", "recall");
                    writer.WriteString("key", recall.Key);
                    break;
                case RememberCall remember:
                    writer.WriteString("call", "remember");
                    writer.WriteString("key", remember.Key);
                    writer.WriteString("note", remember.Note);
                    writer.WriteNumber("seconds", remember.Seconds);
                    break;
                default:
                    throw new ArgumentException($"Unknown kind of host call: {call.GetType()}.", nameof(call));
            }

            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static void WriteText(Utf8JsonWriter writer, string name, HostText text)
    {
        writer.WriteStartObject(name);
        switch (text.Kind)
        {
            case HostTextKind.Literal:
                writer.WriteString("literal", text.Value);
                break;
            case HostTextKind.Variable:
                writer.WriteString("variable", text.Value);
                break;
            default:
                writer.WriteBoolean("clientAddress", true);
                break;
        }

        writer.WriteEndObject();
    }
}
