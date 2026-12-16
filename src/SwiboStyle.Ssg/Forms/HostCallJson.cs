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
                    WriteFields(writer, "fields", post.Fields);
                    break;
                case PostJsonCall post:
                    writer.WriteString("call", "postJson");
                    WriteText(writer, "url", post.Url);
                    writer.WriteString("json", post.Json);
                    break;
                case GetCall get:
                    writer.WriteString("call", "get");
                    WriteText(writer, "url", get.Url);
                    WriteFields(writer, "query", get.Query);
                    if (get.Accept is not null)
                    {
                        writer.WriteString("accept", get.Accept);
                    }

                    break;
                case DatabaseCall database:
                    writer.WriteString("call", "database");
                    writer.WriteString("database", database.Name);
                    writer.WriteStartArray("statements");
                    foreach (var statement in database.Statements)
                    {
                        writer.WriteStartObject();
                        writer.WriteString("sql", statement.Sql);
                        writer.WriteStartArray("parameters");
                        foreach (var parameter in statement.Parameters)
                        {
                            parameter.WriteTo(writer);
                        }

                        writer.WriteEndArray();
                        writer.WriteEndObject();
                    }

                    writer.WriteEndArray();
                    break;
                case MatchCall match:
                    writer.WriteString("call", "match");
                    WriteText(writer, "text", match.Text);
                    WriteText(writer, "expected", match.Expected);
                    break;
                case RunModelCall run:
                    writer.WriteString("call", "runModel");
                    writer.WriteString("service", run.Service);
                    writer.WriteString("model", run.Model);
                    writer.WriteString("input", run.InputJson);
                    break;
                case PutObjectCall put:
                    writer.WriteString("call", "putObject");
                    writer.WriteString("bucket", put.Bucket);
                    writer.WriteString("key", put.Key);
                    writer.WriteString("contentType", put.ContentType);
                    writer.WriteBase64String("content", put.Content.Span);
                    break;
                case StartTaskCall task:
                    writer.WriteString("call", "startTask");
                    writer.WriteString("path", task.Path);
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

    private static void WriteFields(Utf8JsonWriter writer, string name, IReadOnlyList<KeyValuePair<string, HostText>> fields)
    {
        writer.WriteStartArray(name);
        foreach (var (fieldName, value) in fields)
        {
            writer.WriteStartObject();
            writer.WriteString("name", fieldName);
            WriteText(writer, "value", value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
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
            case HostTextKind.BearerToken:
                writer.WriteBoolean("bearerToken", true);
                break;
            default:
                writer.WriteBoolean("clientAddress", true);
                break;
        }

        writer.WriteEndObject();
    }
}
