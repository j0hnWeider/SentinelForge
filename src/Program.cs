using System.Text;
using System.Text.Json;
using SentinelForge;

Console.OutputEncoding = new UTF8Encoding(false);
const string usage = """
    SentinelForge
      manifest DIR              Write SHA-256 checksums to stdout
      verify DIR SHA256SUMS     Compare the entire directory and emit JSON
    Exit codes: 0 success, 1 mismatch, 2 usage or input error
    """;

try
{
    switch (args)
    {
        case ["--help"]:
            Console.WriteLine(usage);
            return 0;
        case ["manifest", var directory]:
            Console.Write(ArtifactSet.Capture(directory).Manifest());
            return 0;
        case ["verify", var folder, var manifest]:
            var expected = ArtifactSet.ReadManifest(manifest);
            var result = expected.Compare(ArtifactSet.Capture(folder));
            Console.WriteLine(JsonSerializer.Serialize(result, JsonSerializerOptions.Web));
            return result.Passed ? 0 : 1;
        default:
            Console.Error.WriteLine(usage);
            return 2;
    }
}
catch (Exception error) when (error is IOException or InvalidDataException or
                              UnauthorizedAccessException or ArgumentException or NotSupportedException)
{
    Console.Error.WriteLine("Invalid or unreadable input. Check the folder, file names and SHA256SUMS format.");
    return 2;
}
