using Taskus.Config;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace TaskusStudio.Model;

/// <summary>YAML helpers: the editor writes its own text, only the settings that are set, in a fixed key order.</summary>
public static class TaskYaml
{
    public static readonly string SchemaHeader = $"# yaml-language-server: $schema={TaskSchema.Url}";

    /// <summary>A scalar; multi-line text (SQL, bodies) as a literal block, the emitter quotes the rest when needed.</summary>
    public static YamlScalarNode Scalar(string text) =>
        new(text) { Style = StartsWithBlankLine(text) ? ScalarStyle.DoubleQuoted : text.Contains('\n') ? ScalarStyle.Literal : IsNull(text) ? ScalarStyle.SingleQuoted : ScalarStyle.Any };

    // A literal block takes its indentation from the first line with text: spaces on a line before it do not read back.
    private static bool StartsWithBlankLine(string text) =>
        text.Contains('\n') && (string.IsNullOrWhiteSpace(text) || text[..^text.TrimStart().Length].LastIndexOf('\n') is > 0 and var end && text[..end].Trim('\r', '\n').Length > 0);

    // Unquoted, these texts read back as null, which is no value for a template or a setting.
    private static bool IsNull(string? text) => text is null or "" or "~" or "null" or "Null" or "NULL";

    /// <summary>The text of a setting or template; an unquoted null is an empty text.</summary>
    public static string ValueText(YamlNode node) =>
        node is YamlScalarNode { Style: ScalarStyle.Plain } scalar && IsNull(scalar.Value) ? "" : Text(node);

    public static string Text(YamlNode node) => node is YamlScalarNode scalar ? scalar.Value ?? "" : node.ToString();

    public static string Write(YamlMappingNode root, bool header = true)
    {
        var writer = new StringWriter { NewLine = "\n" };
        new YamlStream(new YamlDocument(root)).Save(writer, assignAnchors: false);
        var body = writer.ToString().Replace("\r\n", "\n");
        // YamlStream ends a document with "...": not wanted in a task file.
        if (body.EndsWith("...\n", StringComparison.Ordinal))
            body = body[..^4];
        return header ? $"{SchemaHeader}\n{body}" : body;
    }

    public static Result<YamlMappingNode> Read(string text)
    {
        try
        {
            // Nested aliases expand exponentially when loaded into fields (billion laughs); task files have no use for them.
            var scanner = new Scanner(new StringReader(text));
            while (scanner.MoveNext())
            {
                if (scanner.Current is YamlDotNet.Core.Tokens.AnchorAlias alias)
                    return Result.Failure<YamlMappingNode>($"line {alias.Start.Line}: aliases (*{alias.Value}) are not supported in task files");
            }

            var stream = new YamlStream();
            stream.Load(new StringReader(text));
            if (stream.Documents.Count > 1)
                return Result.Failure<YamlMappingNode>("a file holds one YAML document; move what follows the '---' line to its own file");
            return stream.Documents.Count == 0
                ? new YamlMappingNode()
                : stream.Documents[0].RootNode is YamlMappingNode map ? map : Result.Failure<YamlMappingNode>("a task file must be a mapping");
        }
        catch (YamlException ex)
        {
            return Result.Failure<YamlMappingNode>($"line {ex.Start.Line}: {ex.Message}");
        }
    }

    /// <summary>Comments other than the schema line; they are lost when the editor saves the file.</summary>
    public static bool HasComments(string text)
    {
        var reader = new Scanner(new StringReader(text), skipComments: false);
        try
        {
            while (reader.MoveNext())
            {
                if (reader.Current is YamlDotNet.Core.Tokens.Comment comment && !comment.Value.TrimStart().StartsWith("yaml-language-server:", StringComparison.Ordinal))
                    return true;
            }
        }
        catch (YamlException)
        {
            // A broken file shows its parse error elsewhere.
        }

        return false;
    }
}
